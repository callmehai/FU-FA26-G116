import sys
import unittest
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

from speech import pipeline  # noqa: E402


class WindowStartTests(unittest.TestCase):
    def test_short_region_is_one_window(self):
        self.assertEqual(pipeline.window_starts(10, 15, 7), [0])

    def test_last_window_is_aligned_to_the_end(self):
        self.assertEqual(pipeline.window_starts(40, 15, 7), [0, 7, 14, 21, 25])

    def test_exact_fit_adds_nothing(self):
        self.assertEqual(pipeline.window_starts(29, 15, 7), [0, 7, 14])


class PadRegionTests(unittest.TestCase):
    def test_pads_without_overlapping_neighbours_or_bounds(self):
        regions = [(5, 20), (24, 40), (100, 118)]
        self.assertEqual(
            pipeline.pad_regions(regions, total=120, pad=10),
            [(0, 24), (20, 50), (90, 120)],
        )

    def test_empty(self):
        self.assertEqual(pipeline.pad_regions([], total=10, pad=3), [])


def unit(*values):
    vector = np.array(values, dtype=np.float32)
    return vector / np.linalg.norm(vector)


class FoldSmallClusterTests(unittest.TestCase):
    def test_small_cluster_joins_the_nearest_large_one(self):
        vectors = np.stack([unit(1, 0), unit(1, 0.1), unit(1, -0.1), unit(0, 1), unit(0.1, 1),
                            unit(-0.1, 1), unit(0.9, 0.2)])
        labels = np.array([0, 0, 0, 1, 1, 1, 2])
        self.assertEqual(pipeline.fold_small_clusters(vectors, labels, 3).tolist(), [0, 0, 0, 1, 1, 1, 0])

    def test_nothing_changes_when_every_cluster_is_small(self):
        labels = np.array([0, 1])
        vectors = np.stack([unit(1, 0), unit(0, 1)])
        self.assertEqual(pipeline.fold_small_clusters(vectors, labels, 3).tolist(), [0, 1])


class SmoothTests(unittest.TestCase):
    def test_single_disagreeing_window_takes_its_neighbours_label(self):
        labels = np.array([0, 1, 0, 0, 1, 1])
        self.assertEqual(pipeline.smooth(labels, [0] * 6).tolist(), [0, 0, 0, 0, 1, 1])

    def test_does_not_smooth_across_regions(self):
        labels = np.array([0, 1, 0])
        self.assertEqual(pipeline.smooth(labels, [0, 1, 2]).tolist(), [0, 1, 0])


class SpansToTurnsTests(unittest.TestCase):
    def test_overlaps_split_at_their_middle_and_runs_merge(self):
        spans = [(0, 0, 15), (0, 7, 22), (0, 14, 29), (0, 21, 36)]
        labels = np.array([0, 0, 1, 1])
        # Boundary between window 1 (7–22) and window 2 (14–29) is the middle of 14–22.
        self.assertEqual(pipeline.spans_to_turns(spans, labels), [(0, 18, 0), (18, 36, 1)])

    def test_regions_never_merge(self):
        spans = [(0, 0, 10), (1, 50, 60)]
        self.assertEqual(pipeline.spans_to_turns(spans, np.array([0, 0])), [(0, 10, 0), (50, 60, 0)])


class MergeTurnsTests(unittest.TestCase):
    def test_back_to_back_turns_of_one_speaker_join(self):
        turns = [(18, 36, 0), (0, 18, 0), (36, 50, 1)]
        self.assertEqual(pipeline.merge_turns(turns), [(0, 36, 0), (36, 50, 1)])

    def test_a_pause_stays_a_cut(self):
        self.assertEqual(pipeline.merge_turns([(0, 10, 0), (50, 60, 0)]), [(0, 10, 0), (50, 60, 0)])


class ClosestPairTests(unittest.TestCase):
    def test_finds_the_most_similar_voices_and_keeps_the_lower_label(self):
        voices = {0: unit(1, 0), 3: unit(0, 1), 5: unit(1, 0.1)}
        cosine, keep, drop = pipeline.closest_pair(voices)
        self.assertAlmostEqual(cosine, float(unit(1, 0) @ unit(1, 0.1)), places=5)
        self.assertEqual((keep, drop), (0, 5))

    def test_one_voice_has_no_pair(self):
        self.assertIsNone(pipeline.closest_pair({0: unit(1, 0)}))


class FoldSmallVoiceTests(unittest.TestCase):
    """After the second pass, a voice under MIN_SPEAKER_SHARE of the speech gives each of its turns to the closest
    other voice, judged on the whole turn (stubs: a turn's audio is its start, its embedding is looked up)."""

    def engine(self, turn_vectors, voice_vectors):
        engine = object.__new__(pipeline.Engine)
        engine._slice = lambda regions, start, end: np.array([start])
        engine._embed = lambda audio: turn_vectors[int(audio[0])]
        engine._voice = lambda parts: voice_vectors[tuple(int(audio[0]) for audio in parts)]
        engine._check = lambda: None
        return engine

    def test_each_small_turn_takes_its_own_nearest_voice(self):
        # Voices 0 and 1 hold 98 and 100 samples; voice 2 holds 2 of 200 (1%), in two turns that sound like 1 and 0.
        turns = [(0, 98, 0), (100, 101, 2), (101, 201, 1), (300, 301, 2)]
        engine = self.engine({100: unit(0.1, 1), 300: unit(1, 0.1)}, {(0,): unit(1, 0), (101,): unit(0, 1)})
        self.assertEqual(engine._fold_small_voices([], turns), [(0, 98, 0), (100, 201, 1), (300, 301, 0)])

    def test_a_voice_at_the_share_stays(self):
        turns = [(0, 96, 0), (100, 104, 2), (104, 200, 1)]  # 4 of 196 samples: 2.04%
        self.assertEqual(self.engine({}, {})._fold_small_voices([], turns), turns)


class WordVoiceTests(unittest.TestCase):
    """ADR-0095: who said each word of a turn, from short windows compared with the voices already found."""

    def test_a_word_takes_the_mean_of_the_windows_over_it(self):
        # Windows of 1 s at 0, 0.5 and 1.0; scores against two voices.
        scores = np.array([[0.9, 0.1], [0.5, 0.5], [0.1, 0.9]])
        got = pipeline.word_scores([0.2, 0.7, 1.2, 2.5], [0.0, 0.5, 1.0], 1.0, scores)
        np.testing.assert_allclose(got[0], [0.9, 0.1])  # only the first window covers 0.2
        np.testing.assert_allclose(got[1], [0.7, 0.3])  # the first two cover 0.7
        np.testing.assert_allclose(got[2], [0.3, 0.7])  # the last two cover 1.2
        np.testing.assert_allclose(got[3], [0.1, 0.9])  # past every window: the nearest one

    def test_another_voice_needs_the_margin(self):
        scores = np.array([[0.6, 0.65], [0.5, 0.7], [0.7, 0.2]])
        self.assertEqual(pipeline.word_voices(scores, own=0, margin=0.08), [0, 1, 0])

    def test_runs(self):
        self.assertEqual(pipeline.word_runs([0, 0, 1, 1, 1, 0]), [(0, 2), (2, 5), (5, 6)])
        self.assertEqual(pipeline.word_runs([]), [])

    def test_a_one_word_run_goes_back_to_its_neighbours(self):
        starts = [0.0, 0.4, 0.8, 1.2, 1.6, 2.0]
        self.assertEqual(pipeline.settle_runs([0, 0, 0, 1, 0, 0], starts, 2.4, 2, 0.8), [0] * 6)

    def test_a_quick_answer_between_two_turns_stays(self):
        # A says three words, B answers in two words over a second, A goes on: three runs, each long enough.
        starts = [0.0, 0.4, 0.8, 1.2, 1.8, 2.4, 2.8, 3.2]
        voices = [0, 0, 0, 1, 1, 0, 0, 0]
        self.assertEqual(pipeline.settle_runs(voices, starts, 3.6, 2, 0.8), voices)

    def test_a_short_run_joins_the_longer_neighbour(self):
        # The middle run of two words lasts 0.4 s: it joins the run after it, which lasts longer.
        starts = [0.0, 0.5, 1.0, 1.2, 1.4, 1.8, 2.2, 2.6]
        self.assertEqual(pipeline.settle_runs([0, 0, 1, 1, 2, 2, 2, 2], starts, 3.0, 2, 0.8),
                         [0, 0, 2, 2, 2, 2, 2, 2])

    def test_one_voice_is_left_alone(self):
        self.assertEqual(pipeline.settle_runs([1, 1], [0.0, 0.3], 0.6, 2, 0.8), [1, 1])

    def test_a_turn_is_cut_with_its_words_times_and_scores(self):
        words = ["tao", "định", "mua", "siêu", "dễ", "có", "nên", "không"]
        starts = [0.1, 0.4, 0.7, 1.2, 1.5, 2.1, 2.4, 2.7]
        sure = [90, 80, 70, 60, 50, 40, 30, 20]
        parts = pipeline.split_turn(words, starts, sure, 3.0, [0, 0, 0, 1, 1, 0, 0, 0])
        self.assertEqual([(p[0], p[1], p[2], p[3]) for p in parts],
                         [(0.0, 1.2, 0, "tao định mua"), (1.2, 2.1, 1, "siêu dễ"), (2.1, 3.0, 0, "có nên không")])
        np.testing.assert_allclose(parts[0][4], [0.1, 0.4, 0.7])
        np.testing.assert_allclose(parts[1][4], [0.0, 0.3])
        np.testing.assert_allclose(parts[2][4], [0.0, 0.3, 0.6])
        self.assertEqual([p[5] for p in parts], [[90, 80, 70], [60, 50], [40, 30, 20]])

    def test_a_turn_without_scores_is_cut_without_them(self):
        parts = pipeline.split_turn(["a", "b"], [0.0, 1.0], None, 2.0, [0, 1])
        self.assertEqual([p[5] for p in parts], [None, None])


class RefineSpeakerTests(unittest.TestCase):
    """The engine cuts a piece where its words' voice changes, and leaves alone a piece it cannot judge."""

    def engine(self, vectors_by_second):
        engine = object.__new__(pipeline.Engine)
        # A window's audio holds its start in samples; its embedding is looked up by the whole second it starts in.
        engine._embed = lambda audio: vectors_by_second[int(audio[0] // pipeline.SAMPLE_RATE)]
        engine._check = lambda: None
        return engine

    @staticmethod
    def piece(start, end, label):
        return (start, end, label, np.arange(round((end - start) * pipeline.SAMPLE_RATE), dtype=np.float32))

    def test_a_quick_answer_inside_a_turn_becomes_its_own_line(self):
        a, b = unit(1, 0), unit(0, 1)
        # Windows starting in seconds 0–1 sound like A, 2 like B, 3 and on like A again.
        engine = self.engine({0: a, 1: a, 2: b, 3: a, 4: a, 5: a})
        pieces = [self.piece(10.0, 16.0, "SPEAKER_00"), self.piece(17.0, 19.0, "SPEAKER_01")]
        raws = ["một hai ba bốn năm sáu bảy tám", "chín mười"]
        timings = [[0.0, 0.6, 1.2, 2.6, 3.1, 4.6, 5.0, 5.5], [0.0, 1.0]]
        sure = [[90] * 8, [80, 80]]
        out = engine._refine_speakers(pieces, raws, timings, sure, {"SPEAKER_00": a, "SPEAKER_01": b})
        self.assertEqual([(p[0], p[1], p[2]) for p in out[0]],
                         [(10.0, 12.6, "SPEAKER_00"), (12.6, 14.6, "SPEAKER_01"), (14.6, 16.0, "SPEAKER_00"),
                          (17.0, 19.0, "SPEAKER_01")])
        self.assertEqual(out[1], ["một hai ba", "bốn năm", "sáu bảy tám", "chín mười"])

    def test_a_piece_with_no_other_voice_nearby_stays_whole(self):
        a, b = unit(1, 0), unit(0, 1)
        engine = self.engine({second: b for second in range(10)})
        pieces = [self.piece(0.0, 6.0, "SPEAKER_00"), self.piece(30.0, 32.0, "SPEAKER_01")]
        raws = ["một hai ba bốn năm", "sáu bảy"]
        timings = [[0.0, 1.0, 2.0, 3.0, 4.0], [0.0, 1.0]]
        out = engine._refine_speakers(pieces, raws, timings, [None, None], {"SPEAKER_00": a, "SPEAKER_01": b})
        self.assertEqual(out[0], pieces)

    def test_a_piece_without_word_times_stays_whole(self):
        a, b = unit(1, 0), unit(0, 1)
        engine = self.engine({second: b for second in range(10)})
        pieces = [self.piece(0.0, 6.0, "SPEAKER_00"), self.piece(7.0, 9.0, "SPEAKER_01")]
        out = engine._refine_speakers(pieces, ["một hai ba bốn", "năm sáu"], [None, [0.0, 1.0]], [None, None],
                                      {"SPEAKER_00": a, "SPEAKER_01": b})
        self.assertEqual(out[0], pieces)


if __name__ == "__main__":
    unittest.main()
