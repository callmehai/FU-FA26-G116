"""Decode audio, find speech, split it by speaker, transcribe it, and embed voices.

Everything runs on CPU through sherpa-onnx. The models are loaded once per process; one lock
serialises inference, because each job already uses every core it is given and two at once would
only make both slower.

Diarization ("who spoke when") is done here rather than with sherpa-onnx's own pipeline, which
embeds a 10-second window every half second and cost 0.3–1.3× real time — an hour of meeting would
take up to an hour and a half. Instead each stretch of speech the VAD finds is cut into short
overlapping windows, every window is embedded once, the windows are clustered, and runs of the same
cluster become turns. That costs a few hundredths of real time.
"""

from __future__ import annotations

import logging
import math
import os
import subprocess
import threading
import time
from collections import defaultdict
from dataclasses import dataclass
from pathlib import Path
from typing import Callable

import numpy as np

from . import hotwords, manifest, numbers, progress, punctuation, text

log = logging.getLogger(__name__)

SAMPLE_RATE = 16000

# --- Transcription ----------------------------------------------------------------------------
# The recogniser's files (models.manifest): Gipformer as published, in fp32, not its int8 copy (ADR-0086). The int8
# copy loses words where the speech is far and noisy: on synthetic far-field meetings WER 11.8% → 11.1% and 8.2% → 7.6%,
# on spontaneous speech played through a far room (VietMed) 23.0% → 22.1%, on read speech 4.9% → 4.7%. It costs about
# 45% more time in the recogniser (a whole run on a Mac M1: RTF 0.133 → 0.137 on 50 minutes, 0.139 → 0.153 on 8), a
# 190 MB larger file and about 150 MB more memory per process (peak 1.49 → 1.63 GB).
ASR_FILES = {part: f"gipformer/{part}.onnx" for part in ("encoder", "decoder", "joiner")}
# pyannote segmentation-3.0 (ADR-0096): who of up to three local speakers is active, frame by frame, in 10 s of audio.
SEGMENTATION_FILE = "pyannote/segmentation-3.0.onnx"
# Longest piece handed to the recogniser at once; the VAD cuts speech at this length, and a
# longer turn is split again. The transducer degrades and memory grows on very long inputs.
MAX_CHUNK_S = 25.0
# Turns shorter than this are dropped: too short to hold a word, mostly breaths and clicks.
MIN_TURN_S = 0.3
# Audio per speaker used for that speaker's voice embedding, taken from its longest turns first.
SPEAKER_EMBED_MAX_S = 30.0
# Upper bound for ffmpeg to decode one upload.
DECODE_TIMEOUT_S = 1800
# Silero VAD speech probability cut. Lenient on purpose: at the usual 0.5 it started a sentence
# 0.5 s late and cut off its first words ("Ý kiến…"), and on a real meeting 0.3 still missed most
# of what two quieter participants said; 0.2 (after levelling) caught it, and silence or white noise
# still gave no segment. Missing words is worse than letting in some noise: the recogniser returns
# nothing for noise, and noise windows fold into real speakers.
VAD_THRESHOLD = 0.2
# Speech regions are widened by this much on each side (never into a neighbour) so the VAD's
# late onsets and early offsets do not clip the edges of words.
VAD_PAD_S = 0.1

# Pieces handed to the recogniser at once. It was 8: a batch is padded to its longest piece, and onnxruntime keeps the
# memory of the largest batch it has seen, so a fresh worker grew from 1.05 GB to 4.7 GB in the recognition stage of an
# 83-minute recording (Docker, 2 CPUs, 24/11/2026) — past the 2.5 GB the container may hold. One at a time the
# recogniser's memory stays flat and it ran 1.6–1.8 times faster on 2 threads (560 s of random pieces: 24.5 s → 15 s);
# WER on the real 300 s meeting of the README stayed within two words (13.90% → 14.06% of 1216 words). A sentence of
# the "clip" profile is mostly one piece, so it was decoded on its own already.
RECOGNISE_BATCH = 1

# --- Punctuation ------------------------------------------------------------------------------
# A speaker's consecutive segments are punctuated as one passage (speech/punctuation.py), so a
# breath in the middle of a sentence does not end it. A longer pause than this starts a new one.
PASSAGE_MAX_GAP_S = 5.0
# The words said just before a per-mic sentence (`context`), read ahead of it so a sentence cut at a breath is
# punctuated as one. Longer than this, it is not used: the caller corrects that sentence whole, and a long one would
# only slow the tagger down.
MAX_CONTEXT_WORDS = 60

# --- Levelling --------------------------------------------------------------------------------
# A sliding gain lifts quiet stretches before the VAD. In a real meeting the people far from the
# recorder (or heard through a speakerphone) were 15–20 dB below the chair; the VAD never marked
# their speech, so it was never transcribed, although the recogniser read it fine. The gain at
# each moment brings the level of the surrounding LEVEL_WINDOW_S toward LEVEL_TARGET_DBFS.
# Measured on that meeting (README, "Hiệu chỉnh"): WER 34.9% → 16.1%, and the share of the two
# quiet speakers' turns transcribed rose from 10–12% to 84–91%. A 1.5 s window follows a short
# interjection better than 3 s.
LEVEL_WINDOW_S = 1.5
LEVEL_TARGET_DBFS = -20.0
LEVEL_MAX_GAIN_DB = 30.0
LEVEL_MAX_CUT_DB = 12.0
# Windows this quiet are silence, not a quiet speaker: they get no lift, so room hiss is not
# raised into something the VAD mistakes for speech. The lift fades in over the next 6 dB.
LEVEL_FLOOR_DBFS = -60.0
LEVEL_FADE_DB = 6.0
# A sentence from one person's own mic (profile "clip", SCRUM-109) is lifted at most this much. Its
# owner sits right at the mic; what is quiet there is mostly a neighbour overheard, and +30 dB would
# lift it into a second copy of the neighbour's words (AI-eCabinet measured the same: its clip
# profile allows 6 dB). See README, "Hiệu chỉnh".
CLIP_MAX_GAIN_DB = 6.0
# The VAD of the "clip" profile. The sentence was already cut by loudness in the browser, so the VAD
# only has to keep the overheard stretches out. On synthetic per-mic meetings (eval/bleed.py, tuning
# seeds) 0.2 / 0.35 / 0.5 / 0.65 left 38 / 36 / 35 / 33 % duplicated words after marking, with the
# owner's own words recalled alike (0.96) and no loss for a quiet owner at -38 dBFS. 0.5 is
# AI-eCabinet's choice; stricter gains little and risks the first syllable. SPEECH_CLIP_VAD_THRESHOLD.
CLIP_VAD_THRESHOLD = 0.5
PROFILES = ("room", "clip")
# On a room recording the levelling lifts a near-silent pause (a breath between two lines, the click
# where one take joins the next) by up to 30 dB, the VAD at 0.2 takes it for speech, and the recogniser
# guesses a word for it: a test-server meeting had two "Đây." at -50 and -54 dBFS, with a speaker of
# their own, between lines at -19 to -32. A piece of the "room" profile is dropped when it reached the
# mic both this quiet and this far below the recording's median piece. The quiet participants of the
# calibration meeting were 15–20 dB below the chair, so they stay, and a recording quiet throughout
# keeps everything.
SILENT_SEGMENT_DBFS = -45.0
SILENT_SEGMENT_BELOW_MEDIAN_DB = 25.0

# --- Diarization -------------------------------------------------------------------------------
# Window and hop over each stretch of speech. On a real room recording 1.5 s windows were too
# noisy: two windows of one person were hardly closer than two different people, and a five-minute
# meeting of 4 people came out as 22 speakers. 3 s windows place a speaker change within ~0.75 s.
WINDOW_S = 3.0
HOP_S = 1.5
# Speech stretches shorter than this are not clustered; they take the nearest speaker afterwards.
MIN_REGION_S = 0.5
# A cluster with less speech than this is not a person but noise, laughter or a cough; its windows
# join the nearest real speaker. Skipped when the caller states the number of speakers.
MIN_SPEAKER_S = 2.0
# ...nor is a cluster with less than this share of the recording's speech (ADR-0086). On a long room recording the
# clustering leaves a tail of small clusters beside the real people: windows where two people talk at once (half one
# person, half the other), a laugh, the far end of a laptop speaker. A real meeting of 24/11/2026 (62 minutes, 6–7
# people) came out as 20–25 voices, only about 7 with more than a minute. On synthetic far-field meetings with exact
# truth (eval/far_meeting.py: 30–52 minutes, 6–7 people) those clusters held 3–124 s each, mostly half one person and
# half another (two people at once), and 2% of the speech (about a minute in an hour) folded them: 42 voices for 21
# people → 18, and 26 for 12 → 10, DER 16.2% → 13.3% and 18.1% → 16.5% (README, "Hiệu chỉnh"). A short meeting is
# untouched: 2% of three minutes is under MIN_SPEAKER_S. The price is that a person who says less than that share is
# written under the nearest voice, as one who said a single word already was.
# The fold runs after the second pass (MERGE_THRESHOLD), turn by turn: each turn of a small voice goes to the closest
# voice judged on the whole turn (Engine._fold_small_voices). Folding 3-second windows before the second pass, as it
# first did, moved 15% of the windows of that 24/11 meeting into the large clusters; the mixed clusters then missed
# the 0.8 of the second pass, and one person 17 minutes long came out as three voices (11, 4 and 2 minutes). Turn by
# turn after the merge it stays one voice of 17 minutes; on the synthetic meetings DER 16.5% → 16.0% (far-hard) and
# 20.4% → 20.2% (far-test), the same elsewhere, with the same number of voices.
MIN_SPEAKER_SHARE = 0.02
# Cut for sherpa-onnx FastClustering over the window embeddings (README, "Hiệu chỉnh"; ADR-0074). 0.5
# was tuned on synthetic clips (17 of 20 right) and on real rooms split 4 people into 41 voices (team
# test 21/11/2026, 15 minutes) and 3 people plus a laptop speaker into 15. On those two recordings 0.72
# gave 12 and 5 voices, each one person; 0.75 gave 10 and 4; from 0.78 two people of the second room
# (0.73 alike in that room) became one voice. 0.72 keeps a margin below that. SPEECH_CLUSTER_THRESHOLD
# overrides it.
DEFAULT_CLUSTER_THRESHOLD = 0.72
# Second pass: two clusters whose whole-voice embeddings (up to SPEAKER_EMBED_MAX_S each) are at
# least this close are one person the window clustering split. On a real meeting one voice came
# out as two large clusters at 0.94. Short clusters are unreliable (one person 0.36–0.81, two
# people up to 0.73, and 0.745 on the test server 31/10), so this merges only when nearly certain:
# a person split in two is cheaper than two people merged, as the Secretary can name both labels.
# 0.9 (ADR-0108; 0.85, then 0.8 from ADR-0074): at 0.8 the defence of 03/12/2026 merged two pairs of people
# (Hải and Khánh at 0.84, an unenrolled teacher and another at 0.81), and Voice ID then named both halves of each pair
# after one of them. Over 16 real room recordings of 20/11–03/12, two different people's voices were up to 0.844
# alike and one person's halves 0.80–0.93; Voice ID names the halves of an enrolled person anyway, so the pass now
# merges only what is nearly certain (2 of the 101 same-person pairs) and leaves the rest to it. Skipped when the
# caller states the number of speakers.
MERGE_THRESHOLD = 0.9

# --- Speakers word by word (ADR-0095) ------------------------------------------------------------
# The clustering above hears voices in 3-second windows, so people taking turns within those seconds (one says a
# sentence, another answers "có", the first goes on) come out as one turn of whoever filled most of the windows
# (bug report 25/11/2026: "Khánh, Hải, Khánh" in three seconds written as one person). Once the recogniser has timed
# the words of a turn, shorter windows judge who said each word: they are too noisy to cluster (WINDOW_S), but here
# each one is only compared with voices already found, embedded from up to SPEAKER_EMBED_MAX_S of their speech, and
# only with the turn's own voice and those heard around it. A word goes to another voice when that one is closer than
# the turn's own by REFINE_MARGIN; a run of words too short to be a turn of its own goes back to its neighbours; the
# turn is then cut where the voice changes, its text and word times with it. 0 turns it off (eval/meeting_bench.py).
REFINE_WORDS = 1
REFINE_WINDOW_S = 1.5
REFINE_HOP_S = 0.5
REFINE_MARGIN = 0.08
# A run shorter than both of these is not a turn: one word, or a breath the windows scored oddly.
REFINE_MIN_RUN_WORDS = 2
REFINE_MIN_RUN_S = 0.8
# Turns shorter than this, or with fewer words than two runs need, are left whole.
REFINE_MIN_PIECE_S = 1.5
# The voices a turn's words may go to: its own, and up to REFINE_MAX_OTHERS heard within REFINE_NEIGHBOUR_S of it.
REFINE_NEIGHBOUR_S = 5.0
REFINE_MAX_OTHERS = 3
# ADR-0096. The windows above still missed a person's answer of 1–1.5 s between two parts of another's turn (the
# "pyraminx" exchange of 24/11/2026): no 1.5 s window holds only that answer. pyannote segmentation-3.0 instead says,
# every 17 ms of a 10-second chunk, which of up to three local speakers is talking, and marks two at once. The words of
# one local speaker of a chunk are judged together, on all their audio (the two parts of the first person's turn as one
# piece of speech), against the same voices as above; a group under REFINE_MIN_GROUP_S keeps the turn's voice. 0 goes
# back to the windows.
REFINE_SEGMENTS = 1
REFINE_MIN_GROUP_S = 0.5
# The words the model cannot judge (silence, two at once, a group too short) take the windows' answer; 0 keeps the
# turn's voice for them.
REFINE_SEGMENT_FALLBACK = 1
# The model's frames (its config): 10 s windows, a frame every 270 samples, each heard over 991 samples.
SEGMENT_WINDOW = 160_000
SEGMENT_FRAME_SHIFT = 270
SEGMENT_FRAME_SIZE = 991

# --- Progress (speech/progress.py) --------------------------------------------------------------
# The VAD reports how far it got once every this many windows (32 ms each): every half minute of audio.
PROGRESS_EVERY_WINDOWS = 1000
# Of the diarization stage, the share the window embeddings take; clustering and the second pass take the rest
# (measured: 36 s and 5 s of 41 s on 12 minutes of speech).
DIARIZE_EMBED_SHARE = 0.88

# --- Enrolment sample quality gates (POST /v1/embed) ------------------------------------------
# A voice sample becomes someone's reference voice, so a bad one causes wrong suggestions in
# every later meeting. Each gate below rejects one way a sample goes bad.
MAX_ENROL_AUDIO_S = 60.0  # a reading passage takes ~25 s; anything far longer is not a sample
MIN_ENROL_SPEECH_S = 6.0  # less speech than this gives an unstable embedding
MIN_ENROL_RMS_DBFS = -40.0  # quieter speech is mostly room noise to the embedding model
CLIP_LEVEL = 0.99  # |sample| at or above this counts as clipped
MAX_CLIPPED_RATIO = 0.01  # more than 1% clipped speech distorts the voice
# Consistency: cut the speech into non-overlapping ~2 s windows (at most 6, spread evenly), embed
# each, and take the lowest cosine between any two. One voice stays similar to itself; a sample
# where a second person speaks has a window pair that does not match.
CONSISTENCY_WINDOW_S = 2.0
CONSISTENCY_MAX_WINDOWS = 6
# Calibrated on real voices (README, "Hiệu chỉnh"): 94 single-speaker samples from the VIVOS corpus
# scored 0.462–0.741, and 50 samples mixing two speakers half and half at most 0.468 (one of 50
# above 0.40). The first cut, 0.60, was tuned on TTS voices and turned away 38% of real people.
# SPEECH_MIN_CONSISTENCY overrides it without a code change.
MIN_CONSISTENCY = 0.40


class UnreadableAudio(Exception):
    """ffmpeg could not decode the upload as audio."""


class Cancelled(Exception):
    """The caller went away (a newer version of the recording is waiting): the run stopped part-way."""


def _never() -> bool:
    return False


def decode(path: str | os.PathLike[str]) -> np.ndarray:
    """Decode any container ffmpeg reads into 16 kHz mono float32 samples.

    Reads from a file rather than stdin: MP4/M4A put their index at the end of the file and
    cannot be decoded from a pipe.
    """
    try:
        proc = subprocess.run(
            ["ffmpeg", "-nostdin", "-loglevel", "error", "-i", os.fspath(path),
             "-vn", "-ac", "1", "-ar", str(SAMPLE_RATE), "-f", "f32le", "pipe:1"],
            capture_output=True,
            timeout=DECODE_TIMEOUT_S,
            check=False,
        )
    except subprocess.TimeoutExpired as error:
        raise UnreadableAudio("decoding timed out") from error
    if proc.returncode != 0:
        raise UnreadableAudio(proc.stderr.decode("utf-8", "replace").strip()[:500])
    return np.frombuffer(proc.stdout, dtype="<f4").astype(np.float32, copy=True)


def rms_dbfs(samples: np.ndarray) -> float | None:
    if samples.size == 0:
        return None
    rms = float(np.sqrt(np.mean(np.square(samples, dtype=np.float64))))
    return 20.0 * math.log10(rms) if rms > 0 else -120.0


def clipped_ratio(samples: np.ndarray) -> float:
    if samples.size == 0:
        return 0.0
    return float(np.mean(np.abs(samples) >= CLIP_LEVEL))


def windows(speech: np.ndarray, size: int, max_count: int) -> list[np.ndarray]:
    """Non-overlapping windows of `size` samples, at most `max_count`, spread over the speech."""
    available = speech.size // size
    if available == 0:
        return []
    picks = np.linspace(0, available - 1, num=min(available, max_count)).round().astype(int)
    return [speech[i * size : (i + 1) * size] for i in sorted(set(picks.tolist()))]


def min_pairwise_cosine(vectors: list[np.ndarray]) -> float:
    if len(vectors) < 2:
        return 1.0
    matrix = np.stack([v / (np.linalg.norm(v) or 1.0) for v in vectors])
    similarity = matrix @ matrix.T
    upper = similarity[np.triu_indices(len(vectors), k=1)]
    return float(upper.min())


@dataclass(frozen=True)
class Verdict:
    error: str | None
    speech_ms: int
    rms_dbfs: float | None
    clipped_ratio: float | None
    consistency: float | None

    def metrics(self) -> dict:
        return {
            "speechMs": self.speech_ms,
            "rmsDbfs": None if self.rms_dbfs is None else round(self.rms_dbfs, 1),
            "clippedRatio": None if self.clipped_ratio is None else round(self.clipped_ratio, 4),
            "consistency": None if self.consistency is None else round(self.consistency, 3),
        }


def assess_enrolment(
    samples: np.ndarray,
    speech: np.ndarray,
    consistency_of: Callable[[np.ndarray], float],
    min_consistency: float = MIN_CONSISTENCY,
) -> Verdict:
    """Apply the enrolment gates in order, cheapest first; consistency runs the model, so last.

    `speech` is the voiced part of `samples` as found by the VAD.
    """
    speech_ms = round(speech.size * 1000 / SAMPLE_RATE)
    if samples.size > MAX_ENROL_AUDIO_S * SAMPLE_RATE:
        return Verdict("too_long", speech_ms, None, None, None)
    if speech.size < MIN_ENROL_SPEECH_S * SAMPLE_RATE:
        return Verdict("too_short", speech_ms, rms_dbfs(speech), None, None)
    loudness = rms_dbfs(speech)
    if loudness is None or loudness < MIN_ENROL_RMS_DBFS:
        return Verdict("too_quiet", speech_ms, loudness, None, None)
    clipped = clipped_ratio(speech)
    if clipped > MAX_CLIPPED_RATIO:
        return Verdict("clipped", speech_ms, loudness, clipped, None)
    consistency = consistency_of(speech)
    if consistency < min_consistency:
        return Verdict("multiple_speakers", speech_ms, loudness, clipped, consistency)
    return Verdict(None, speech_ms, loudness, clipped, consistency)


def model_ids(hashes: dict[str, str]) -> dict[str, str]:
    """`<model>@<first 12 hex of its sha256>`, reported by /health and stored with each result."""

    def short(path: str) -> str:
        return hashes[path][:12]

    return {
        "asr": f"gipformer-1.5-68m-fp32@{short(ASR_FILES['encoder'])}",
        "embedding": f"eres2net-base-200k@{short('eres2net_base.onnx')}",
        "vad": f"silero-vad@{short('silero_vad.onnx')}",
        "punctuation": f"vibert-capu-int8@{short(punctuation.MODEL_FILE)}",
        "segmentation": f"pyannote-segmentation-3.0@{short(SEGMENTATION_FILE)}",
    }


def passages(pieces: list[tuple[float, float, str | None, np.ndarray]], raws: list[str]) -> list[list[int]]:
    """Indices of the pieces, in time order, grouped into runs of one speaker without a long pause.

    Pieces the recogniser found no words in are left out; they neither join nor split a passage.
    """
    groups: list[list[int]] = []
    last_end = -math.inf
    last_label: str | None = None
    for index in sorted(range(len(pieces)), key=lambda i: (pieces[i][0], pieces[i][1])):
        if not raws[index].split():
            continue
        start, end, label, _ = pieces[index]
        if groups and label == last_label and start - last_end <= PASSAGE_MAX_GAP_S:
            groups[-1].append(index)
        else:
            groups.append([index])
        last_end, last_label = end, label
    return groups


# The SentencePiece word mark; sherpa-onnx shows it as a leading space in a result's tokens.
WORD_MARKS = (" ", "▁")


def word_starts(tokens: list[str], timestamps: list[float], words: int) -> list[float] | None:
    """When each word of the recogniser's text begins, in seconds into the piece, or None when unknown.

    sherpa-onnx gives the time of every BPE token the transducer emitted; a token that starts a word
    carries the SentencePiece word mark. The result holds one time per word of the text, so the
    transcript can follow the voice word by word. Should the count not match the words (no
    timestamps, an odd token), there is no timing rather than a wrong one.
    """
    if not words or len(timestamps) != len(tokens):
        return None
    starts: list[float] = []
    pending: float | None = None
    for token, at in zip(tokens, timestamps):
        if token[:1] in WORD_MARKS:
            pending = float(at)
        if not token.lstrip("".join(WORD_MARKS)):
            continue
        if pending is not None or not starts:
            starts.append(pending if pending is not None else float(at))
            pending = None
    return starts if len(starts) == words else None


def word_confidence(tokens: list[str], log_probs: list[float], words: int) -> list[float] | None:
    """How sure the recogniser was of each word of its text, in per cent (0–100), or None when unknown.

    Gipformer's transducer scores every token it emits (`result.ys_log_probs`, natural log); a word is as sure as its
    least sure token, so a word with one doubtful syllable reads as doubtful. Should the
    count not match the words (no scores, an odd token), there are no scores rather than wrong ones.
    """
    if not words or len(log_probs) != len(tokens):
        return None
    scores: list[float] = []
    new_word = False
    for token, log_prob in zip(tokens, log_probs):
        if token[:1] in WORD_MARKS:
            new_word = True
        if not token.lstrip("".join(WORD_MARKS)):
            continue
        probability = math.exp(min(0.0, float(log_prob)))
        if new_word or not scores:
            scores.append(probability)
            new_word = False
        else:
            scores[-1] = min(scores[-1], probability)
    return [round(score * 100) for score in scores] if len(scores) == words else None


def word_times_ms(start_s: float, end_s: float, starts: list[float] | None) -> list[int] | None:
    """A piece's word starts on the recording's clock, in ms, kept inside the piece and in order."""
    if starts is None:
        return None
    low, high = round(start_s * 1000), round(end_s * 1000)
    out: list[int] = []
    for offset in starts:
        at = min(max(round((start_s + offset) * 1000), low), high)
        out.append(max(at, out[-1]) if out else at)
    return out


def context_words(context: str | None) -> str | None:
    """The words said just before, as the tagger reads them (lower case, no marks), or None when unusable.

    Its marks are taken off so the tagger decides them again knowing what followed: a sentence the browser cut at a
    breath had been closed with a full stop it never had.
    """
    if not context:
        return None
    words = [word.strip(punctuation.MARKS + punctuation.SENTENCE_END).lower() for word in context.split()]
    words = [word for word in words if word]
    return " ".join(words) if 0 < len(words) <= MAX_CONTEXT_WORDS else None


def aligned_words(sentence: str, times: list | None) -> list | None:
    """The word times (or scores) of a readable line, only while they still match its words one for one.

    Punctuation edits words in place and never adds or drops one, so the recogniser's word times
    belong to the words of the punctuated text as well; anything else sends no times at all.
    """
    return times if times is not None and len(times) == len(sentence.split()) else None


def line_words(sentence: str, times: list | None, scores: list | None, digits: bool = True
               ) -> tuple[str, list | None, list | None]:
    """A readable line as sent: its numbers in digits, and its word times and scores still one per word.

    Punctuation edits words in place, so the recogniser's times and scores are kept while they match the punctuated
    words. Writing numbers in digits then merges words ("hai mươi ba" → "23"): the merged word starts when its first
    word starts and is as sure as its least sure word, so the click-to-play and the highlight stay on the right word.
    """
    times, scores = aligned_words(sentence, times), aligned_words(sentence, scores)
    return numbers.normalise_line(sentence, times, scores) if digits else (sentence, times, scores)


def level(samples: np.ndarray, window_s: float = LEVEL_WINDOW_S, target_db: float = LEVEL_TARGET_DBFS,
          max_gain_db: float = LEVEL_MAX_GAIN_DB) -> np.ndarray:
    """The recording with a slowly varying gain applied, computed per 10 ms frame (see LEVEL_*)."""
    frame = SAMPLE_RATE // 100
    count = -(-samples.size // frame)
    if count == 0:
        return samples
    power = np.empty(count)
    block = 1 << 16  # frames at a time: an hour of audio is never copied whole
    for first in range(0, count, block):
        chunk = samples[first * frame : (first + block) * frame]
        chunk = np.pad(chunk, (0, -chunk.size % frame)).reshape(-1, frame)
        power[first : first + chunk.shape[0]] = np.square(chunk, dtype=np.float64).mean(axis=1)
    width = max(1, round(window_s * 100))
    total = np.concatenate([[0.0], np.cumsum(power)])
    index = np.arange(count)
    low, high = np.clip(index - width // 2, 0, count), np.clip(index + width - width // 2, 0, count)
    level_db = 10 * np.log10((total[high] - total[low]) / (high - low) + 1e-12)
    gain_db = np.clip(target_db - level_db, -LEVEL_MAX_CUT_DB, max_gain_db)
    gain_db *= np.clip((level_db - LEVEL_FLOOR_DBFS) / LEVEL_FADE_DB, 0.0, 1.0)
    gain = (10 ** (gain_db / 20)).astype(np.float32)
    out = np.empty_like(samples)
    for first in range(0, count, block):
        part = samples[first * frame : (first + block) * frame]
        out[first * frame : first * frame + part.size] = part * np.repeat(gain[first : first + block], frame)[: part.size]
    return np.clip(out, -1.0, 1.0, out=out)


def audible(levels: list[float | None]) -> list[bool]:
    """Which pieces to keep, by their loudness before levelling (SILENT_SEGMENT_DBFS)."""
    known = [value for value in levels if value is not None]
    if not known:
        return [True] * len(levels)
    cut = min(SILENT_SEGMENT_DBFS, float(np.median(known)) - SILENT_SEGMENT_BELOW_MEDIAN_DB)
    return [value is None or value >= cut for value in levels]


def hard_split(samples: np.ndarray, max_s: float = MAX_CHUNK_S) -> list[tuple[int, np.ndarray]]:
    """Equal pieces of at most `max_s`: 25.4 s becomes two 12.7 s pieces, not 25 s plus a 0.4 s
    sliver the recogniser turns into a stray word."""
    count = math.ceil(samples.size / (max_s * SAMPLE_RATE)) or 1
    size = math.ceil(samples.size / count)
    return [(start, samples[start : start + size]) for start in range(0, samples.size, size)]


def pad_regions(regions: list[tuple[int, int]], total: int, pad: int = int(VAD_PAD_S * SAMPLE_RATE)
                ) -> list[tuple[int, int]]:
    """Widen sorted (start, end) regions by `pad` each side without overlapping a neighbour."""
    padded = []
    for i, (start, end) in enumerate(regions):
        low = regions[i - 1][1] if i > 0 else 0
        high = regions[i + 1][0] if i + 1 < len(regions) else total
        padded.append((max(low, start - pad, 0), min(high, end + pad, total)))
    return padded


# --- Diarization helpers (pure, unit-tested) ---------------------------------------------------

def window_starts(length: int, window: int, hop: int) -> list[int]:
    """Starts of `window`-long windows every `hop` samples; the last one is aligned to the end."""
    if length <= window:
        return [0]
    starts = list(range(0, length - window + 1, hop))
    if starts[-1] + window < length:
        starts.append(length - window)
    return starts


def centroids(vectors: np.ndarray, labels: np.ndarray) -> dict[int, np.ndarray]:
    result = {}
    for label in np.unique(labels):
        mean = vectors[labels == label].mean(axis=0)
        result[int(label)] = mean / (np.linalg.norm(mean) or 1.0)
    return result


def nearest(vector: np.ndarray, by_label: dict[int, np.ndarray]) -> int:
    return max(by_label, key=lambda label: float(vector @ by_label[label]))


def fold_small_clusters(vectors: np.ndarray, labels: np.ndarray, min_count: int) -> np.ndarray:
    """Move the windows of every cluster smaller than `min_count` to the nearest large cluster."""
    counts = {int(label): int(count) for label, count in zip(*np.unique(labels, return_counts=True))}
    large = {label for label, count in counts.items() if count >= min_count}
    if not large or len(large) == len(counts):
        return labels
    anchors = {label: c for label, c in centroids(vectors, labels).items() if label in large}
    folded = labels.copy()
    for index, label in enumerate(labels):
        if int(label) not in large:
            folded[index] = nearest(vectors[index], anchors)
    return folded


def smooth(labels: np.ndarray, groups: list[int]) -> np.ndarray:
    """Within one stretch of speech, a single window that disagrees with both neighbours —
    which agree with each other — takes their label. One window is too short to be a turn."""
    smoothed = labels.copy()
    for i in range(1, len(labels) - 1):
        if groups[i - 1] == groups[i] == groups[i + 1] and labels[i - 1] == labels[i + 1] != labels[i]:
            smoothed[i] = labels[i - 1]
    return smoothed


def spans_to_turns(spans: list[tuple[int, int, int]], labels: np.ndarray) -> list[tuple[int, int, int]]:
    """Overlapping (group, start, end) windows plus one label each → (start, end, label) turns.

    Within a group, two neighbouring windows split their overlap at its middle; runs of one label
    merge into one turn. Groups never merge with each other: a pause the VAD found stays a cut.
    """
    turns: list[tuple[int, int, int]] = []
    for i, (group, start, end) in enumerate(spans):
        same_before = i > 0 and spans[i - 1][0] == group
        same_after = i + 1 < len(spans) and spans[i + 1][0] == group
        begin = (spans[i - 1][2] + start) // 2 if same_before else start
        finish = (end + spans[i + 1][1]) // 2 if same_after else end
        label = int(labels[i])
        if same_before and turns and turns[-1][2] == label:
            turns[-1] = (turns[-1][0], finish, label)
        else:
            turns.append((begin, finish, label))
    return turns


def word_scores(starts: list[float], begins: list[float], window_s: float, scores: np.ndarray) -> np.ndarray:
    """(words × voices): for each word, by when it begins, the mean of the scores of the windows that cover it.

    `begins` are the windows' starts and `scores` (windows × voices) their likeness to each voice, all in seconds into
    one turn. A word no window covers (past the last one) takes the window whose middle is nearest.
    """
    at = np.asarray(begins, dtype=np.float64)
    out = np.empty((len(starts), scores.shape[1]), dtype=np.float64)
    for index, start in enumerate(starts):
        covering = (at <= start) & (start < at + window_s)
        if not covering.any():
            covering = np.zeros(at.size, dtype=bool)
            covering[int(np.argmin(np.abs(at + window_s / 2 - start)))] = True
        out[index] = scores[covering].mean(axis=0)
    return out


def word_voices(scores: np.ndarray, own: int, margin: float) -> list[int]:
    """Each word's voice (a column of `scores`): another than `own` only when it is closer than `own` by `margin`."""
    voices = []
    for row in scores:
        best = int(np.argmax(row))
        voices.append(best if best != own and row[best] - row[own] >= margin else own)
    return voices


def word_runs(voices: list[int]) -> list[tuple[int, int]]:
    """(first, stop) word indices of each run of one voice, in order."""
    runs: list[tuple[int, int]] = []
    for index, voice in enumerate(voices):
        if runs and voices[runs[-1][0]] == voice:
            runs[-1] = (runs[-1][0], index + 1)
        else:
            runs.append((index, index + 1))
    return runs


def settle_runs(voices: list[int], starts: list[float], end: float, min_words: int, min_s: float) -> list[int]:
    """The words' voices once every run is long enough to be a turn: the shortest run under `min_words` words or
    `min_s` seconds (from its first word to the next run's, or to `end`) takes the voice of its longer neighbour, again
    until none is left. One word heard as someone else is a window scored oddly far more often than a turn."""
    voices = list(voices)

    def length(run: tuple[int, int]) -> float:
        first, stop = run
        return (starts[stop] if stop < len(starts) else end) - starts[first]

    while len(runs := word_runs(voices)) > 1:
        short = [run for run in runs if run[1] - run[0] < min_words or length(run) < min_s]
        if not short:
            break
        run = min(short, key=length)
        index = runs.index(run)
        neighbour = max((runs[i] for i in (index - 1, index + 1) if 0 <= i < len(runs)), key=length)
        for i in range(*run):
            voices[i] = voices[neighbour[0]]
    return voices


def local_speakers(classes: np.ndarray) -> np.ndarray:
    """Each frame's local speaker (0–2) from pyannote's powerset class: -1 for silence, -2 for two speakers at once.

    segmentation-3.0 scores seven classes per frame: nobody, speaker 1, 2 or 3 alone, or a pair of them."""
    out = np.full(classes.shape, -2, dtype=np.int64)
    out[classes == 0] = -1
    for speaker in range(3):
        out[classes == speaker + 1] = speaker
    return out


def frame_centres(frames: int) -> np.ndarray:
    """The middle of each of a chunk's frames, in samples from the chunk's start."""
    return np.arange(frames) * SEGMENT_FRAME_SHIFT + SEGMENT_FRAME_SIZE // 2


def word_groups(starts: list[float], duration: float, chunks: list[np.ndarray], longest_s: float = 1.0
                ) -> list[tuple[int, int] | None]:
    """Each word's (chunk, local speaker): the one heard alone most often from the word's start to the next word's (or
    the turn's end, at most `longest_s` later); None when only silence or two at once is heard there.

    `chunks[c]` holds the local speaker of every frame of the c-th SEGMENT_WINDOW of the turn."""
    window_s = SEGMENT_WINDOW / SAMPLE_RATE
    out: list[tuple[int, int] | None] = []
    for index, start in enumerate(starts):
        end = min(starts[index + 1] if index + 1 < len(starts) else duration, start + longest_s)
        end = max(end, start + SEGMENT_FRAME_SHIFT / SAMPLE_RATE)
        heard: dict[tuple[int, int], int] = defaultdict(int)
        for chunk, speakers in enumerate(chunks):
            centres = chunk * window_s + frame_centres(speakers.size) / SAMPLE_RATE
            inside = (centres >= start) & (centres < end) & (speakers >= 0)
            for speaker in speakers[inside]:
                heard[(chunk, int(speaker))] += 1
        out.append(max(heard, key=heard.get) if heard else None)
    return out


def group_spans(chunks: list[np.ndarray], group: tuple[int, int], length: int) -> list[tuple[int, int]]:
    """The sample spans of a turn (`length` samples) where one local speaker of one chunk talks alone, each frame
    standing for the SEGMENT_FRAME_SHIFT samples around its middle, neighbouring frames joined."""
    chunk, speaker = group
    centres = chunk * SEGMENT_WINDOW + frame_centres(chunks[chunk].size)
    spans: list[tuple[int, int]] = []
    half = SEGMENT_FRAME_SHIFT // 2
    for centre in centres[chunks[chunk] == speaker]:
        begin, end = max(0, int(centre) - half), min(length, int(centre) + half)
        if begin >= end:
            continue
        if spans and begin <= spans[-1][1]:
            spans[-1] = (spans[-1][0], max(spans[-1][1], end))
        else:
            spans.append((begin, end))
    return spans


def split_turn(words: list[str], starts: list[float], sure: list[float] | None, duration: float,
               voices: list[int]) -> list[tuple[float, float, int, str, list[float], list[float] | None]]:
    """A turn cut where its words' voice changes: (from, to, voice, raw text, word starts, word scores) per part, the
    times in seconds into the turn and each part's word starts from its own beginning. A part begins when its first
    word does (the first part at 0) and ends where the next one begins (the last at `duration`)."""
    runs = word_runs(voices)
    parts = []
    for number, (first, stop) in enumerate(runs):
        begin = 0.0 if number == 0 else starts[first]
        finish = starts[stop] if stop < len(starts) else duration
        parts.append((begin, finish, voices[first], " ".join(words[first:stop]),
                      [start - begin for start in starts[first:stop]],
                      None if sure is None else list(sure[first:stop])))
    return parts


def merge_turns(turns: list[tuple[int, int, int]]) -> list[tuple[int, int, int]]:
    """Join back-to-back turns of one speaker, so a relabelled turn is not cut mid-sentence."""
    merged: list[tuple[int, int, int]] = []
    for start, end, label in sorted(turns):
        if merged and merged[-1][2] == label and merged[-1][1] == start:
            merged[-1] = (merged[-1][0], end, label)
        else:
            merged.append((start, end, label))
    return merged


def closest_pair(voices: dict[int, np.ndarray]) -> tuple[float, int, int] | None:
    """The most similar two voices as (cosine, kept label, dropped label); the lower label is kept."""
    labels = sorted(voices)
    pairs = [(float(voices[a] @ voices[b]), a, b) for i, a in enumerate(labels) for b in labels[i + 1 :]]
    return max(pairs) if pairs else None


class Engine:
    """The loaded models plus the operations the HTTP server exposes."""

    # Asked between steps of a run (transcribe_file's `cancelled`), so a run nobody waits for stops within a second.
    _cancelled: Callable[[], bool] = staticmethod(_never)
    # Told how far each stage of a run has got (transcribe_file's `progress`, through progress.Tracker).
    _track: Callable[[str, float], None] = staticmethod(progress.ignore)
    # Numbers written in digits (speech/numbers.py); SPEECH_NUMBERS=0 keeps them in words, to compare with and without.
    _numbers: bool = True

    def __init__(
        self,
        root: Path | None = None,
        threads: int | None = None,
        cluster_threshold: float | None = None,
    ) -> None:
        import sherpa_onnx  # imported here so the unit tests run without the native library

        self._onnx = sherpa_onnx
        root = root or manifest.models_dir()
        hashes = manifest.verify(root)
        threads = threads or int(os.environ.get("SPEECH_THREADS") or min(4, os.cpu_count() or 1))
        self._cluster_threshold = (
            cluster_threshold
            if cluster_threshold is not None
            else float(os.environ.get("SPEECH_CLUSTER_THRESHOLD") or DEFAULT_CLUSTER_THRESHOLD)
        )
        self._min_consistency = float(os.environ.get("SPEECH_MIN_CONSISTENCY") or MIN_CONSISTENCY)
        self._lock = threading.Lock()
        self.model_ids = model_ids(hashes)

        started = time.monotonic()
        # Meeting and project words the model mishears get a boost while it decodes (speech/hotwords.py);
        # SPEECH_HOTWORDS_FILE=0 turns it off, to compare with and without.
        self._hotwords = hotwords.prepare(root, hotwords.settings())
        self._recognizer = sherpa_onnx.OfflineRecognizer.from_transducer(
            encoder=str(root / ASR_FILES["encoder"]),
            decoder=str(root / ASR_FILES["decoder"]),
            joiner=str(root / ASR_FILES["joiner"]),
            tokens=str(root / "gipformer/tokens.txt"),
            num_threads=threads,
            sample_rate=SAMPLE_RATE,
            feature_dim=80,
            decoding_method="modified_beam_search",
            **hotwords.recognizer_options(self._hotwords),
        )
        self._extractor = sherpa_onnx.SpeakerEmbeddingExtractor(
            sherpa_onnx.SpeakerEmbeddingExtractorConfig(
                model=str(root / "eres2net_base.onnx"), num_threads=threads
            )
        )

        self._vad_config = sherpa_onnx.VadModelConfig()
        self._vad_config.silero_vad.model = str(root / "silero_vad.onnx")
        self._vad_config.silero_vad.threshold = VAD_THRESHOLD
        self._vad_config.silero_vad.min_silence_duration = 0.5
        self._vad_config.silero_vad.min_speech_duration = 0.25
        # Leaves room for the padding below while staying under MAX_CHUNK_S.
        self._vad_config.silero_vad.max_speech_duration = MAX_CHUNK_S - 2 * VAD_PAD_S - 0.5
        self._vad_config.sample_rate = SAMPLE_RATE
        self._vad_config.num_threads = 1
        self._clip_vad_config = sherpa_onnx.VadModelConfig()
        self._clip_vad_config.silero_vad.model = self._vad_config.silero_vad.model
        self._clip_vad_config.silero_vad.threshold = float(
            os.environ.get("SPEECH_CLIP_VAD_THRESHOLD") or CLIP_VAD_THRESHOLD)
        self._clip_vad_config.silero_vad.min_silence_duration = 0.5
        self._clip_vad_config.silero_vad.min_speech_duration = 0.25
        self._clip_vad_config.silero_vad.max_speech_duration = self._vad_config.silero_vad.max_speech_duration
        self._clip_vad_config.sample_rate = SAMPLE_RATE
        self._clip_vad_config.num_threads = 1
        self._clip_max_gain_db = float(os.environ.get("SPEECH_CLIP_MAX_GAIN_DB") or CLIP_MAX_GAIN_DB)
        # SPEECH_PUNCTUATION=0 turns it off, to compare with and without; the model is still pinned.
        self._segmenter = self._load_segmenter(root, threads)
        self._punctuator = (
            punctuation.Punctuator.load(root)
            if os.environ.get("SPEECH_PUNCTUATION", "1").lower() not in ("0", "false", "off")
            else None
        )
        self._numbers = os.environ.get("SPEECH_NUMBERS", "1").lower() not in ("0", "false", "off")
        log.info(
            "models loaded in %.1fs, %d threads, embedding dim %d, cluster threshold %.2f, "
            "min enrolment consistency %.2f, punctuation %s, numbers in digits %s, hotwords %s",
            time.monotonic() - started, threads, self._extractor.dim, self._cluster_threshold,
            self._min_consistency, "on" if self._punctuator else "off", "on" if self._numbers else "off",
            f"{self._hotwords.count} at {self._hotwords.score:g} from {self._hotwords.source.name}"
            if self._hotwords else "off",
        )

    # --- building blocks (call with the lock held) ---------------------------------------------

    def _check(self) -> None:
        if self._cancelled():
            raise Cancelled()

    def _speech_segments(self, samples: np.ndarray, config=None) -> list[tuple[int, np.ndarray]]:
        """Voiced stretches as (start sample, samples), padded, each at most MAX_CHUNK_S long."""
        config = config or self._vad_config
        vad = self._onnx.VoiceActivityDetector(config, buffer_size_in_seconds=MAX_CHUNK_S * 3)
        window = config.silero_vad.window_size
        found: list[tuple[int, int]] = []

        def drain() -> None:
            while not vad.empty():
                found.append((vad.front.start, vad.front.start + len(vad.front.samples)))
                vad.pop()

        for number, start in enumerate(range(0, samples.size, window)):
            vad.accept_waveform(samples[start : start + window])
            drain()
            if number % PROGRESS_EVERY_WINDOWS == 0:
                self._track("detect", start / samples.size)
        vad.flush()
        drain()
        return [(start, samples[start:end]) for start, end in pad_regions(found, samples.size)]

    def _transcribe_pieces(self, pieces: list[np.ndarray]
                           ) -> tuple[list[str], list[list[float] | None], list[list[float] | None]]:
        """The raw text of each piece, when each of its words begins (seconds into the piece), and how sure the
        recogniser was of each word."""
        texts: list[str] = []
        timings: list[list[float] | None] = []
        sureness: list[list[float] | None] = []
        # Done by audio rather than by pieces: a piece is anything from a word to 25 seconds.
        total = sum(piece.size for piece in pieces) or 1
        done = 0
        batch = RECOGNISE_BATCH
        for first in range(0, len(pieces), batch):
            self._track("recognise", done / total)
            done += sum(piece.size for piece in pieces[first : first + batch])
            self._check()
            streams = []
            for piece in pieces[first : first + batch]:
                stream = self._recognizer.create_stream()
                stream.accept_waveform(SAMPLE_RATE, piece)
                streams.append(stream)
            self._recognizer.decode_streams(streams)
            for stream in streams:
                result = stream.result
                texts.append(result.text)
                timings.append(word_starts(list(result.tokens), list(result.timestamps), len(result.text.split())))
                sureness.append(word_confidence(list(result.tokens), list(getattr(result, "ys_log_probs", []) or []),
                                                len(result.text.split())))
        return texts, timings, sureness

    def _readable(self, pieces: list[tuple[float, float, str | None, np.ndarray]], raws: list[str],
                  context: str | None = None) -> tuple[list[str], str | None]:
        """The recogniser's raw text of each piece, punctuated and capitalised.

        `context` is what the same speaker said just before, in an earlier request (the previous sentence from their
        own mic): it is read ahead of the first passage, so a sentence the browser cut at a pause goes on as one, and
        comes back punctuated again for the caller to correct its end.
        """
        if self._punctuator is None:
            return [text.normalise(raw) for raw in raws], None
        out = [""] * len(pieces)
        before = context_words(context)
        restored_context = None
        groups = passages(pieces, raws)
        for number, indices in enumerate(groups):
            self._track("punctuate", number / len(groups))
            self._check()
            lines = [" ".join(raws[i].split()).lower() for i in indices]
            ahead = number == 0 and before is not None
            if ahead:
                lines = [before, *lines]
            restored = punctuation.passage(lines, self._punctuator)
            if restored == lines:  # the tagger changed the word count, or nothing at all
                restored = [text.normalise(line) for line in lines]
            elif ahead:
                # Its first word keeps its case: it may itself go on from the sentence before it, which the passage's
                # capital at its start knows nothing of.
                first = context.split()[0][:1] if context and context.split() else ""
                restored_context = (first + restored[0][1:]) if first and restored[0][:1].lower() == first.lower() \
                    else restored[0]
            if ahead:
                restored = restored[1:]
            for index, sentence in zip(indices, restored):
                out[index] = sentence
        return out, restored_context

    def _embed(self, samples: np.ndarray) -> np.ndarray:
        stream = self._extractor.create_stream()
        stream.accept_waveform(SAMPLE_RATE, samples)
        stream.input_finished()
        vector = np.asarray(self._extractor.compute(stream), dtype=np.float32)
        return vector / (np.linalg.norm(vector) or 1.0)

    def _consistency(self, speech: np.ndarray) -> float:
        parts = windows(speech, int(CONSISTENCY_WINDOW_S * SAMPLE_RATE), CONSISTENCY_MAX_WINDOWS)
        return min_pairwise_cosine([self._embed(part) for part in parts])

    def _voice(self, turns: list[np.ndarray]) -> np.ndarray:
        """One embedding for a speaker, from its longest turns, at most SPEAKER_EMBED_MAX_S."""
        budget = int(SPEAKER_EMBED_MAX_S * SAMPLE_RATE)
        taken = []
        for audio in sorted(turns, key=lambda audio: audio.size, reverse=True):
            if budget <= 0:
                break
            taken.append(audio[:budget])
            budget -= taken[-1].size
        return self._embed(np.concatenate(taken))

    def _merge_same_voices(self, regions: list[tuple[int, np.ndarray]],
                           turns: list[tuple[int, int, int]]) -> list[tuple[int, int, int]]:
        """Merge clusters whose whole-voice embeddings say they are one person (MERGE_THRESHOLD)."""
        parts: dict[int, list[np.ndarray]] = defaultdict(list)
        for start, end, label in turns:
            parts[label].append(self._slice(regions, start, end))
        voices = {label: self._voice(audio) for label, audio in parts.items()}
        while (pair := closest_pair(voices)) is not None and pair[0] >= MERGE_THRESHOLD:
            self._check()
            _, keep, drop = pair
            parts[keep].extend(parts.pop(drop))
            del voices[drop]
            voices[keep] = self._voice(parts[keep])
            turns = [(start, end, keep if label == drop else label) for start, end, label in turns]
        return merge_turns(turns)

    def _fold_small_voices(self, regions: list[tuple[int, np.ndarray]],
                           turns: list[tuple[int, int, int]]) -> list[tuple[int, int, int]]:
        """Give each turn of a voice under MIN_SPEAKER_SHARE of the speech to the closest of the other voices, judged on
        the whole turn against each voice's own embedding, after _merge_same_voices has joined one person's parts."""
        held: dict[int, int] = defaultdict(int)
        for start, end, label in turns:
            held[label] += end - start
        least = MIN_SPEAKER_SHARE * sum(held.values())
        large = {label for label, length in held.items() if length >= least}
        if not large or len(large) == len(held):
            return turns
        parts: dict[int, list[np.ndarray]] = defaultdict(list)
        for start, end, label in turns:
            if label in large:
                parts[label].append(self._slice(regions, start, end))
        voices = {label: self._voice(audio) for label, audio in parts.items()}
        folded = []
        for start, end, label in turns:
            if label not in large:
                self._check()
                label = nearest(self._embed(self._slice(regions, start, end)), voices)
            folded.append((start, end, label))
        return merge_turns(folded)

    def _refine_speakers(self, pieces: list[tuple[float, float, str | None, np.ndarray]], raws: list[str],
                         timings: list[list[float] | None], sureness: list[list[float] | None],
                         voices: dict[str, np.ndarray]):
        """The pieces (with their raw text, word starts and scores) cut where the voice changes word by word
        (REFINE_WORDS): a turn left whole by the 3-second windows may hold someone else's quick answer."""
        out_pieces, out_raws, out_timings, out_sure = [], [], [], []
        split = 0
        for index, piece in enumerate(pieces):
            start, end, label, audio = piece
            words, starts = raws[index].split(), timings[index]
            others = self._heard_around(pieces, index)
            if (label not in voices or starts is None or len(words) < 2 * int(REFINE_MIN_RUN_WORDS)
                    or end - start < REFINE_MIN_PIECE_S or not others):
                out_pieces.append(piece)
                out_raws.append(raws[index])
                out_timings.append(starts)
                out_sure.append(sureness[index])
                continue
            candidates = [label, *others]
            matrix = np.stack([voices[candidate] for candidate in candidates])
            heard = self._voices_by_segment(audio, starts, end - start, matrix) if REFINE_SEGMENTS else None
            if heard is None or (REFINE_SEGMENT_FALLBACK and None in heard):
                windows = self._voices_by_windows(audio, starts, matrix)
                heard = windows if heard is None else [w if h is None else h for h, w in zip(heard, windows)]
            heard = [0 if voice is None else voice for voice in heard]
            chosen = settle_runs(heard, starts, end - start, int(REFINE_MIN_RUN_WORDS), REFINE_MIN_RUN_S)
            parts = split_turn(words, starts, sureness[index], end - start, chosen)
            split += len(parts) - 1
            for begin, finish, voice, raw, times, sure in parts:
                out_pieces.append((start + begin, start + finish, candidates[voice],
                                   audio[round(begin * SAMPLE_RATE) : round(finish * SAMPLE_RATE)]))
                out_raws.append(raw)
                out_timings.append(times)
                out_sure.append(sure)
        if split:
            log.info("cut %d turns word by word where the voice changed", split)
        return out_pieces, out_raws, out_timings, out_sure

    @staticmethod
    def _load_segmenter(root: Path, threads: int):
        """pyannote segmentation-3.0 on onnxruntime (the pinned file, checked by manifest.verify)."""
        import onnxruntime  # imported here so the unit tests run without the native library

        options = onnxruntime.SessionOptions()
        options.intra_op_num_threads = threads
        options.inter_op_num_threads = 1
        return onnxruntime.InferenceSession(str(root / SEGMENTATION_FILE), options, providers=["CPUExecutionProvider"])

    def _segment(self, audio: np.ndarray) -> list[np.ndarray]:
        """The local speaker of every frame of each SEGMENT_WINDOW of a turn (the last one padded with silence)."""
        count = max(1, math.ceil(audio.size / SEGMENT_WINDOW))
        batch = np.zeros((count, 1, SEGMENT_WINDOW), dtype=np.float32)
        for chunk in range(count):
            part = audio[chunk * SEGMENT_WINDOW : (chunk + 1) * SEGMENT_WINDOW]
            batch[chunk, 0, : part.size] = part
        self._check()
        scores = self._segmenter.run(None, {"x": batch})[0]
        return [local_speakers(np.argmax(chunk, axis=-1)) for chunk in scores]

    def _voices_by_segment(self, audio: np.ndarray, starts: list[float], duration: float,
                           matrix: np.ndarray) -> list[int | None]:
        """Each word's voice (a row of `matrix`, 0 the turn's own): the voice of the local speaker the word was heard
        from, judged on all that speaker's audio in its chunk; None where the model hears only silence or two at once,
        or that speaker's audio is too short to judge."""
        chunks = self._segment(audio)
        groups = word_groups(starts, duration, chunks)
        judged: dict[tuple[int, int], int] = {}
        for group in {group for group in groups if group is not None}:
            spans = group_spans(chunks, group, audio.size)
            if sum(end - begin for begin, end in spans) < REFINE_MIN_GROUP_S * SAMPLE_RATE:
                continue
            speech = np.concatenate([audio[begin:end] for begin, end in spans])
            judged[group] = word_voices((matrix @ self._checked(self._embed, speech))[None, :], 0, REFINE_MARGIN)[0]
        return [judged.get(group) if group is not None else None for group in groups]

    def _voices_by_windows(self, audio: np.ndarray, starts: list[float], matrix: np.ndarray) -> list[int]:
        """Each word's voice (a row of `matrix`, 0 the turn's own) from the REFINE_WINDOW_S windows over its start."""
        window, hop = int(REFINE_WINDOW_S * SAMPLE_RATE), int(REFINE_HOP_S * SAMPLE_RATE)
        begins = window_starts(audio.size, window, hop)
        scores = np.stack([matrix @ self._checked(self._embed, audio[b : b + window]) for b in begins])
        return word_voices(word_scores(starts, [b / SAMPLE_RATE for b in begins], REFINE_WINDOW_S, scores), 0,
                           REFINE_MARGIN)

    @staticmethod
    def _heard_around(pieces: list[tuple[float, float, str | None, np.ndarray]], index: int) -> list[str]:
        """The other voices of the pieces within REFINE_NEIGHBOUR_S of one piece, nearest first, at most
        REFINE_MAX_OTHERS."""
        start, end, label, _ = pieces[index]
        gaps: dict[str, float] = {}
        for other_start, other_end, other, _ in pieces:
            if other is None or other == label:
                continue
            gap = max(0.0, other_start - end, start - other_end)
            if gap <= REFINE_NEIGHBOUR_S:
                gaps[other] = min(gap, gaps.get(other, math.inf))
        return sorted(gaps, key=gaps.get)[: int(REFINE_MAX_OTHERS)]

    def _diarize(self, regions: list[tuple[int, np.ndarray]], speakers: int | None) -> list[tuple[int, int, int]]:
        """(start sample, end sample, cluster) turns over the VAD's speech regions."""
        window, hop = int(WINDOW_S * SAMPLE_RATE), int(HOP_S * SAMPLE_RATE)
        spans: list[tuple[int, int, int]] = []
        short: list[tuple[int, int]] = []
        for group, (offset, audio) in enumerate(regions):
            if audio.size < MIN_REGION_S * SAMPLE_RATE:
                short.append((offset, offset + audio.size))
                continue
            for start in window_starts(audio.size, window, hop):
                spans.append((group, offset + start, offset + min(start + window, audio.size)))
        if not spans:
            return []

        by_group = {group: (offset, audio) for group, (offset, audio) in enumerate(regions)}

        def audio_of(group: int, start: int, end: int) -> np.ndarray:
            offset, audio = by_group[group]
            return audio[start - offset : end - offset]

        embedded = []
        for number, span in enumerate(spans):
            self._track("diarize", DIARIZE_EMBED_SHARE * number / len(spans))
            embedded.append(self._checked(self._embed, audio_of(*span)))
        vectors = np.stack(embedded)
        clustering = self._onnx.FastClustering(
            self._onnx.FastClusteringConfig(
                num_clusters=min(speakers, len(spans)) if speakers else -1,
                threshold=self._cluster_threshold,
            )
        )
        labels = np.asarray(clustering(vectors), dtype=np.int64)
        if not speakers:
            labels = fold_small_clusters(vectors, labels, math.ceil(MIN_SPEAKER_S / HOP_S))
        labels = smooth(labels, [span[0] for span in spans])
        turns = spans_to_turns(spans, labels)

        if short:
            anchors = centroids(vectors, labels)
            for start, end in short:
                turns.append((start, end, nearest(self._embed(self._slice(regions, start, end)), anchors)))
        turns = [turn for turn in sorted(turns) if turn[1] - turn[0] >= MIN_TURN_S * SAMPLE_RATE]
        self._track("diarize", DIARIZE_EMBED_SHARE)
        if not turns or speakers:
            return turns
        return self._fold_small_voices(regions, self._merge_same_voices(regions, turns))

    def _checked(self, function, *args):
        self._check()
        return function(*args)

    @staticmethod
    def _slice(regions: list[tuple[int, np.ndarray]], start: int, end: int) -> np.ndarray:
        for offset, audio in regions:
            if offset <= start and end <= offset + audio.size:
                return audio[start - offset : end - offset]
        raise ValueError("span outside every speech region")

    # --- operations ------------------------------------------------------------------------------

    def transcribe_file(self, path: str | os.PathLike[str], diarize: bool = True,
                        speakers: int | None = None, profile: str = "room", context: str | None = None,
                        cancelled: Callable[[], bool] | None = None,
                        progress_to: Callable[[float], None] | None = None) -> dict:
        """`cancelled` is asked between steps; once it says yes the run raises Cancelled instead of going on.

        `progress_to` is told the share of the run done so far, 0–1, only ever higher (speech/progress.py).
        """
        if cancelled is not None and cancelled():
            raise Cancelled()
        track = progress.Tracker(progress_to, progress.stages_for(diarize)) if progress_to else progress.ignore
        track("decode", 0.0)
        samples = decode(path)
        with self._lock:
            started = time.monotonic()
            self._cancelled = cancelled or _never
            self._track = track
            try:
                self._check()
                track("detect", 0.0)
                result = self._transcribe(samples, diarize, speakers, profile, context)
            except Cancelled:
                log.info("run stopped after %.1fs: the caller went away", time.monotonic() - started)
                raise
            finally:
                self._cancelled = _never
                self._track = progress.ignore
            elapsed = time.monotonic() - started
        audio_s = samples.size / SAMPLE_RATE
        log.info(
            "transcribed %.1fs audio in %.1fs (RTF %.3f), diarize=%s, %d segments, %d speakers",
            audio_s, elapsed, elapsed / audio_s if audio_s else 0.0, diarize,
            len(result["segments"]), len(result["speakers"]),
        )
        return result

    def _transcribe(self, samples: np.ndarray, diarize: bool, speakers: int | None, profile: str = "room",
                    context: str | None = None) -> dict:
        raw = samples
        clip = profile == "clip"
        samples = level(samples, max_gain_db=self._clip_max_gain_db if clip else LEVEL_MAX_GAIN_DB)
        regions = self._speech_segments(samples, self._clip_vad_config if clip else None)
        pieces: list[tuple[float, float, str | None, np.ndarray]] = []
        turns_by_label: dict[str, list[np.ndarray]] = defaultdict(list)
        if diarize:
            labels: dict[int, str] = {}
            for start, end, cluster in self._diarize(regions, speakers):
                label = labels.setdefault(cluster, f"SPEAKER_{len(labels):02d}")
                audio = self._slice(regions, start, end)
                turns_by_label[label].append(audio)
                for offset, part in hard_split(audio) if audio.size > MAX_CHUNK_S * SAMPLE_RATE else [(0, audio)]:
                    begin = (start + offset) / SAMPLE_RATE
                    pieces.append((begin, begin + part.size / SAMPLE_RATE, label, part))
        if not pieces:
            turns_by_label.clear()
            for offset, part in regions:
                begin = offset / SAMPLE_RATE
                pieces.append((begin, begin + part.size / SAMPLE_RATE, None, part))

        # As loud as each piece reached the mic, before levelling: what tells a speaker's own mic from a
        # neighbour's that overheard them (SCRUM-109), and a pause the levelling lifted from real speech.
        levels = [rms_dbfs(raw[round(start * SAMPLE_RATE) : round(start * SAMPLE_RATE) + part.size])
                  for start, _, _, part in pieces]
        if not clip:
            # Dropped before the recogniser, so a pause never reaches the punctuation of the next line.
            keep = audible(levels)
            if not all(keep):
                log.info("dropped %d near-silent pieces: %s", keep.count(False),
                         [(round(piece[0] * 1000), round(value, 1))
                          for piece, value, kept in zip(pieces, levels, keep) if not kept and value is not None])
                pieces = [piece for piece, kept in zip(pieces, keep) if kept]
                levels = [value for value, kept in zip(levels, keep) if kept]
                # A speaker made only of dropped pieces goes with them; the others take their voice from
                # what is left, so the pause does not colour it.
                if turns_by_label:
                    turns_by_label = defaultdict(list)
                    for _, _, label, part in pieces:
                        turns_by_label[label].append(part)

        raws, timings, sureness = self._transcribe_pieces([piece[3] for piece in pieces])
        if REFINE_WORDS and len(turns_by_label) > 1:
            voices = {label: self._voice(turns) for label, turns in turns_by_label.items()}
            cut = self._refine_speakers(pieces, raws, timings, sureness, voices)
            if len(cut[0]) != len(pieces):
                pieces, raws, timings, sureness = cut
                # The voices and the loudness follow the pieces as cut: a quick answer is its speaker's speech now.
                turns_by_label = defaultdict(list)
                for _, _, label, part in pieces:
                    turns_by_label[label].append(part)
                levels = [rms_dbfs(raw[round(start * SAMPLE_RATE) : round(start * SAMPLE_RATE) + part.size])
                          for start, _, _, part in pieces]
        texts, restored_context = self._readable(pieces, raws, context)
        segments = []
        for (start, end, label, part), sentence, loudness, timing, sure in zip(pieces, texts, levels, timings, sureness):
            if sentence:
                sentence, times, scores = line_words(sentence, word_times_ms(start, end, timing), sure, self._numbers)
                segments.append({
                    "startMs": round(start * 1000),
                    "endMs": round(end * 1000),
                    "speaker": label,
                    "text": sentence,
                    "levelDbfs": None if loudness is None else round(loudness, 1),
                    "wordStartsMs": times,
                    "wordConfidence": scores,
                })
        segments.sort(key=lambda segment: (segment["startMs"], segment["endMs"]))

        voices = []
        for number, label in enumerate(sorted(turns_by_label)):
            self._track("voices", number / len(turns_by_label))
            self._check()
            turns = turns_by_label[label]
            voices.append({
                "label": label,
                "speechMs": round(sum(audio.size for audio in turns) * 1000 / SAMPLE_RATE),
                "embedding": [round(float(x), 6) for x in self._voice(turns)],
            })

        return {
            "durationMs": round(samples.size * 1000 / SAMPLE_RATE),
            "language": "vi",
            "asrModel": self.model_ids["asr"],
            "embeddingModel": self.model_ids["embedding"],
            "segments": segments,
            "speakers": voices,
            # The words said before, punctuated again with this sentence after them; null when none were sent or used.
            "context": restored_context,
        }

    def embed_file(self, path: str | os.PathLike[str]) -> tuple[bool, dict]:
        """(accepted, body): the voice embedding of an enrolment sample, or why it was rejected."""
        samples = decode(path)
        with self._lock:
            speech = np.zeros(0, np.float32)
            if samples.size <= MAX_ENROL_AUDIO_S * SAMPLE_RATE:
                voiced = [part for _, part in self._speech_segments(samples)]
                if voiced:
                    speech = np.concatenate(voiced)
            verdict = assess_enrolment(samples, speech, self._consistency, self._min_consistency)
            if verdict.error:
                log.info("enrolment sample rejected: %s %s", verdict.error, verdict.metrics())
                return False, {"error": verdict.error, **verdict.metrics()}
            vector = self._embed(speech)
        return True, {
            "embedding": [round(float(x), 6) for x in vector],
            "model": self.model_ids["embedding"],
            **verdict.metrics(),
        }
