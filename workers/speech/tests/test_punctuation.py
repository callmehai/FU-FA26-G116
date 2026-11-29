import sys
import unittest
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

from speech import pipeline  # noqa: E402
from speech.punctuation import (  # noqa: E402
    Punctuator,
    WordPiece,
    apply_tags,
    case_edit,
    passage,
    sentence_starts,
    sure_cases,
)

LABELS = ["$KEEP", "$TRANSFORM_CASE_CAPITAL", "$APPEND_,", "$APPEND_.", "$APPEND_?", "$MERGE_SPACE"]


class ScriptedSession:
    """Stands in for the ONNX session: tags each word from a table, surely (a logit of 10 against 0: p ≈ 0.9998), and
    records what it was fed."""

    def __init__(self, tags_by_word: dict[int, str]) -> None:
        self.tags_by_word = tags_by_word  # token id -> tag
        self.calls: list[dict[str, np.ndarray]] = []

    def run(self, _outputs, feeds):
        self.calls.append(feeds)
        ids = feeds["input_ids"][0]
        offsets = feeds["input_offsets"][0]
        logits = np.zeros((1, len(offsets), len(LABELS)), dtype=np.float32)
        for position, offset in enumerate(offsets):
            tag = self.tags_by_word.get(int(ids[offset]), "$KEEP")
            logits[0, position, LABELS.index(tag)] = 10.0
        return [logits]


VOCAB = ["[PAD]", "[UNK]", "xin", "chào", "anh", "nam", "##m", "có", "không", "##.", "##,"]


def ids(word: str) -> int:
    return VOCAB.index(word)


class WordPieceTests(unittest.TestCase):
    def test_longest_match_then_continuation(self):
        self.assertEqual(WordPiece(VOCAB).ids("namm"), [ids("nam"), ids("##m")])

    def test_a_word_with_no_match_is_unknown(self):
        self.assertEqual(WordPiece(VOCAB).ids("xyz"), [ids("[UNK]")])

    def test_start_token_comes_after_the_vocabulary(self):
        self.assertEqual(WordPiece(VOCAB).ids("$START"), [len(VOCAB)])


class ApplyTagsTests(unittest.TestCase):
    def test_first_tag_belongs_to_start(self):
        self.assertEqual(
            apply_tags(["xin", "chào"], ["$APPEND_.", "$TRANSFORM_CASE_CAPITAL", "$APPEND_."]),
            ["Xin", "chào."],
        )

    def test_a_second_pass_adds_no_second_mark(self):
        self.assertEqual(apply_tags(["chào."], ["$KEEP", "$APPEND_,"]), ["chào."])

    def test_tags_that_would_change_the_word_count_are_ignored(self):
        self.assertEqual(apply_tags(["xin", "chào"], ["$KEEP", "$MERGE_SPACE", "$KEEP"]), ["xin", "chào"])


class PunctuatorTests(unittest.TestCase):
    def test_lowercases_then_applies_the_tags(self):
        session = ScriptedSession({ids("xin"): "$TRANSFORM_CASE_CAPITAL", ids("chào"): "$APPEND_."})
        punctuator = Punctuator(WordPiece(VOCAB), LABELS, session)
        self.assertEqual(punctuator("XIN CHÀO"), "Xin chào.")

    def test_stops_reading_again_once_nothing_changes(self):
        session = ScriptedSession({})
        Punctuator(WordPiece(VOCAB), LABELS, session)("xin chào")
        self.assertEqual(len(session.calls), 1)

    def test_capitals_are_never_read_again(self):
        # Meeting of 22/11/2026: fed its own capitals back, the tagger capitalised the word after each one, and three
        # passes turned a line into Title Case. A capitalised word is unknown to this vocabulary, so an [UNK] in any
        # pass's input would mean a capital went back in.
        session = ScriptedSession({ids("xin"): "$TRANSFORM_CASE_CAPITAL", ids("chào"): "$APPEND_.",
                                   ids("[UNK]"): "$TRANSFORM_CASE_CAPITAL"})
        out = Punctuator(WordPiece(VOCAB), LABELS, session)("xin chào anh nam có không")
        self.assertGreater(len(session.calls), 1)
        for call in session.calls:
            self.assertNotIn(ids("[UNK]"), call["input_ids"][0].tolist())
        self.assertEqual(out, "Xin chào. Anh nam có không")

    def test_a_capital_from_any_pass_is_kept(self):
        # "nam" is capitalised only in the second pass, after "chào" got its comma in the first.
        class Later(ScriptedSession):
            def run(self, outputs, feeds):
                logits = super().run(outputs, feeds)
                if len(self.calls) == 2:
                    logits[0][0, 4] = 0
                    logits[0][0, 4, LABELS.index("$TRANSFORM_CASE_CAPITAL")] = 10.0
                return logits

        session = Later({ids("chào"): "$APPEND_,"})
        self.assertEqual(Punctuator(WordPiece(VOCAB), LABELS, session)("xin chào anh nam"), "xin chào, anh Nam")

    def test_long_text_is_read_in_overlapping_windows_and_keeps_every_word(self):
        session = ScriptedSession({})
        punctuator = Punctuator(WordPiece(VOCAB), LABELS, session, chunk_words=4, context_words=1)
        words = ["xin", "chào", "anh", "nam", "có", "không", "xin", "chào", "anh"]
        self.assertEqual(punctuator(" ".join(words)), " ".join(words))
        # Windows start at 0, 3, 6: each one re-reads the last word of the window before.
        starts = [len(call["input_offsets"][0]) - 1 for call in session.calls]
        self.assertEqual(starts, [4, 4, 3])


CAP = "$TRANSFORM_CASE_CAPITAL"
UP = "$TRANSFORM_CASE_UPPER"


class SureCasesTests(unittest.TestCase):
    """Meeting of 29/11/2026: a list of screen names read out came back "Đăng Nhập Nội Bộ Năng Suất Xác Thực"."""

    def test_crowded_capitals_the_tagger_is_unsure_of_are_left_out(self):
        words = "đăng nhập nội bộ năng suất xác thực".split()
        tags = ["$KEEP", CAP, CAP, CAP, CAP, CAP, CAP, CAP, CAP]
        probabilities = [1.0] + [0.7] * 8
        self.assertEqual(sure_cases(words, tags, probabilities, least=0.95), [None] * 8)

    def test_crowded_capitals_the_tagger_is_sure_of_are_kept(self):
        words = "về hà nội thành phố hồ chí minh".split()
        tags = ["$KEEP", "$KEEP", CAP, CAP, "$KEEP", "$KEEP", CAP, CAP, CAP]
        probabilities = [1.0, 0.9, 1.0, 1.0, 0.9, 0.9, 0.99, 0.99, 0.99]
        self.assertEqual(sure_cases(words, tags, probabilities, least=0.95),
                         [None, CAP, CAP, None, None, CAP, CAP, CAP])

    def test_a_name_on_its_own_keeps_its_capital_however_sure(self):
        # Across the team's transcripts the tagger names "Huy", "Khánh", "Google" at 0.6–0.9.
        words = "anh huy gửi lại cho tôi bản đó nhé".split()
        tags = ["$KEEP", "$KEEP", CAP] + ["$KEEP"] * 7
        probabilities = [1.0, 0.9, 0.65] + [0.9] * 7
        self.assertEqual(sure_cases(words, tags, probabilities, least=0.95), [None, CAP] + [None] * 7)

    def test_two_capitals_close_together_are_not_a_crowd(self):
        words = "hải và khánh nói".split()
        tags = ["$KEEP", CAP, "$KEEP", CAP, "$KEEP"]
        probabilities = [1.0, 0.7, 0.9, 0.7, 0.9]
        self.assertEqual(sure_cases(words, tags, probabilities, least=0.95), [CAP, None, CAP, None])

    def test_only_a_word_without_vietnamese_letters_goes_all_capitals(self):
        self.assertEqual(case_edit("vdf", UP), UP)
        self.assertIsNone(case_edit("và", UP))
        self.assertEqual(case_edit("và", CAP), CAP)
        self.assertIsNone(case_edit("và", "$KEEP"))


class SentenceStartTests(unittest.TestCase):
    def test_a_word_after_a_sentence_end_gets_a_capital(self):
        self.assertEqual(sentence_starts(["ok.", "thế", "à?", "vâng!", "được,", "rồi"]),
                         ["ok.", "Thế", "à?", "Vâng!", "Được,", "rồi"])

    def test_the_first_word_is_left_to_the_tagger(self):
        self.assertEqual(sentence_starts(["xin", "chào"]), ["xin", "chào"])


class PassageTests(unittest.TestCase):
    def test_one_sentence_across_two_lines_is_closed_only_at_the_end(self):
        restore = lambda text: "Xin chào anh Nam, có không"  # noqa: E731
        self.assertEqual(passage(["xin chào", "anh nam có không"], restore), ["Xin chào", "anh Nam, có không."])

    def test_a_passage_starts_with_a_capital(self):
        restore = lambda text: "hơn bản ghi đâu"  # noqa: E731
        self.assertEqual(passage(["hơn bản ghi đâu"], restore), ["Hơn bản ghi đâu."])

    def test_a_line_left_open_before_a_new_sentence_gets_its_full_stop(self):
        restore = lambda text: "Hôm nay họp quý bốn Đề nghị Thư ký báo cáo"  # noqa: E731
        self.assertEqual(
            passage(["hôm nay họp quý bốn", "đề nghị thư ký báo cáo"], restore),
            ["Hôm nay họp quý bốn.", "Đề nghị Thư ký báo cáo."],
        )

    def test_a_line_that_already_ends_with_a_mark_keeps_it(self):
        restore = lambda text: "Xin chào, Anh Nam"  # noqa: E731
        self.assertEqual(passage(["xin chào", "anh nam"], restore), ["Xin chào,", "Anh Nam."])

    def test_a_changed_word_count_returns_the_lines_unchanged(self):
        restore = lambda text: "Xinchào."  # noqa: E731
        self.assertEqual(passage(["xin chào"], restore), ["xin chào"])

    def test_no_words_returns_the_lines(self):
        self.assertEqual(passage(["", " "], lambda text: text), ["", " "])


def piece(start: float, end: float, label: str | None):
    return (start, end, label, np.zeros(0, np.float32))


class PassagesTests(unittest.TestCase):
    def test_runs_of_one_speaker_join_until_a_long_pause_or_another_speaker(self):
        pieces = [
            piece(0, 2, "SPEAKER_00"),
            piece(2.5, 4, "SPEAKER_00"),
            piece(4.2, 6, "SPEAKER_01"),
            piece(6.5, 8, "SPEAKER_00"),
            piece(8 + pipeline.PASSAGE_MAX_GAP_S + 1, 20, "SPEAKER_00"),
        ]
        self.assertEqual(pipeline.passages(pieces, ["A"] * 5), [[0, 1], [2], [3], [4]])

    def test_pieces_without_words_are_skipped_and_order_is_by_time(self):
        pieces = [piece(3, 4, None), piece(0, 1, None), piece(1.5, 2, None)]
        self.assertEqual(pipeline.passages(pieces, ["B", "A", "  "]), [[1, 0]])


if __name__ == "__main__":
    unittest.main()
