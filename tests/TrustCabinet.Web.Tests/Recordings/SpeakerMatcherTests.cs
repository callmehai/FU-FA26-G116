using TrustCabinet.Application.Transcription;
using TrustCabinet.Application.VoiceId;

namespace TrustCabinet.Web.Tests.Recordings;

public sealed class SpeakerMatcherTests
{
    private static readonly Guid Lan = Guid.NewGuid(), Minh = Guid.NewGuid();

    private static SpeakerMatcher.Candidate C(Guid user, float[] embedding) => new(user, embedding);

    private static IReadOnlyDictionary<string, SpeakerMatcher.Suggestion> Suggest(SpeechSpeaker[] speakers,
        params SpeakerMatcher.Candidate[] candidates) => SpeakerMatcher.Suggest(speakers, candidates, 0.5, 0.1, 0.7, 0.5, 0.8);

    [Fact]
    public void Cosine_ignores_length_and_refuses_mismatched_dimensions()
    {
        Assert.Equal(1, SpeakerMatcher.Cosine([1, 2, 3], [2, 4, 6]), 6);
        Assert.Equal(0, SpeakerMatcher.Cosine([1, 0], [0, 1]), 6);
        Assert.Equal(0, SpeakerMatcher.Cosine([1, 0], [1, 0, 0]));
        Assert.Equal(0, SpeakerMatcher.Cosine([0, 0], [1, 0]));
    }

    [Fact]
    public void Below_the_threshold_a_voice_stays_unnamed()
    {
        var result = Suggest([new("SPEAKER_00", 1000, [1f, 1f])], C(Lan, [1f, -0.6f]));
        Assert.Empty(result);
    }

    [Fact]
    public void A_near_tie_between_two_people_is_suggested_but_not_sure()
    {
        // ADR-0087: the closer person leads the picker as "Khớp giọng nhất"; the machine names nobody.
        var result = Suggest([new("SPEAKER_00", 1000, [1f, 0.95f])], C(Lan, [1f, 0.9f]), C(Minh, [0.9f, 1f]));
        Assert.Equal(Lan, result["SPEAKER_00"].UserId);
        Assert.False(result["SPEAKER_00"].Sure);
    }

    [Fact]
    public void Two_near_ties_suggest_two_different_people_the_closer_first()
    {
        // The test server, 25/11/2026: two people, two voices, every score within 0.03 of the other person's. Each
        // voice is suggested as its best match, not sure; one person is never suggested for both.
        var lan = new float[] { 1f, 0f, 0f };
        var minh = new float[] { 0f, 1f, 0f };
        var a = new SpeechSpeaker("SPEAKER_00", 28000, [1f, 0.94f, 0.3f]);
        var b = new SpeechSpeaker("SPEAKER_01", 51000, [0.97f, 1f, 0.3f]);
        var result = Suggest([a, b], C(Lan, lan), C(Minh, minh));
        Assert.Equal(Lan, result["SPEAKER_00"].UserId);
        Assert.Equal(Minh, result["SPEAKER_01"].UserId);
        Assert.All(result.Values, r => Assert.False(r.Sure));

        // Both voices closest to Lan: only the closer one is suggested as her.
        var c = new SpeechSpeaker("SPEAKER_01", 51000, [1f, 0.97f, 0.3f]);
        var both = Suggest([a, c], C(Lan, lan), C(Minh, minh));
        Assert.Single(both);
        Assert.Equal(Lan, both.Values.Single().UserId);
    }

    [Fact]
    public void A_near_tie_does_not_take_a_person_already_named_for_another_voice()
    {
        var lan = new float[] { 1f, 0f, 0f };
        var minh = new float[] { 0f, 1f, 0f };
        // Lan surely for SPEAKER_00; SPEAKER_01 is a near tie led by Lan (0.622 to 0.602) and does not sound like
        // SPEAKER_00 (0.68 < 0.7)...
        var result = Suggest([new("SPEAKER_00", 1000, [1f, 0.1f, 0f]), new("SPEAKER_01", 1000, [0.62f, 0.6f, 0.5f])],
            C(Lan, lan), C(Minh, minh));
        Assert.True(result["SPEAKER_00"].Sure);
        // ...so Lan is out of the running there and Minh leads by the margin: named surely, not left as Lan's near tie.
        Assert.Equal(Minh, result["SPEAKER_01"].UserId);
        Assert.True(result["SPEAKER_01"].Sure);
    }

    [Fact]
    public void The_best_sample_counts_and_one_person_split_in_two_is_suggested_for_both_voices()
    {
        var result = Suggest(
            [new("SPEAKER_00", 1000, [1f, 0.05f]), new("SPEAKER_01", 1000, [0.95f, 0.1f]), new("SPEAKER_02", 1000, [0f, 1f])],
            C(Lan, [0.6f, 0.8f]), C(Lan, [1f, 0f]), C(Minh, [0f, 1f]));
        // Lan's closer sample decides, not the average of both.
        Assert.Equal(Lan, result["SPEAKER_00"].UserId);
        Assert.Equal(Minh, result["SPEAKER_02"].UserId);
        // SPEAKER_01 sounds like Lan and like SPEAKER_00: the machine split Lan in two, so both are suggested as her.
        Assert.Equal(Lan, result["SPEAKER_01"].UserId);
    }

    [Fact]
    public void A_second_voice_that_does_not_sound_like_the_first_is_suggested_but_never_named()
    {
        // Both voices pass Lan's two samples, but they are far apart (cosine 0.6 < 0.7): Lan split in two, or someone
        // who never enrolled. Only the surer one is named; the other is suggested as Lan for the Secretary to confirm
        // (Lộc's second voice at 0.709, 29/11/2026, had no suggestion at all).
        var result = Suggest(
            [new("SPEAKER_00", 1000, [1f, 0f]), new("SPEAKER_01", 1000, [0.6f, 0.8f])],
            C(Lan, [1f, 0f]), C(Lan, [0.6f, 0.8f]));
        Assert.Equal(Lan, result["SPEAKER_00"].UserId);
        Assert.True(result["SPEAKER_00"].Sure);
        Assert.Equal(Lan, result["SPEAKER_01"].UserId);
        Assert.False(result["SPEAKER_01"].Sure);
        // The picker then shows it as the same person as the named voice.
        Assert.Equal("SPEAKER_00", SpeakerMatcher.SameAs([.. result.Select(kv => (kv.Key, (Guid?)kv.Value.UserId,
            (double?)kv.Value.Score, kv.Key == "SPEAKER_00" ? (Guid?)Lan : null))])["SPEAKER_01"]);
    }

    [Fact]
    public void A_split_voice_whose_best_match_is_someone_else_is_not_suggested_as_the_named_person()
    {
        // SPEAKER_01 scores Lan 0.75 but Minh higher: it is Minh's, whatever it scores against Lan.
        var result = SpeakerMatcher.Suggest(
            [new("SPEAKER_00", 1000, [1f, 0f, 0f]), new("SPEAKER_01", 1000, [0.75f, 0f, 0.6614f])],
            [C(Lan, [1f, 0f, 0f]), C(Minh, [0.6f, 0f, 0.8f])], 0.6, 0.05, 0.8, 0.7, 0.9);
        Assert.Equal(Minh, result["SPEAKER_01"].UserId);
    }

    [Fact]
    public void A_second_voice_that_sounds_alike_but_scores_low_against_the_sample_is_someone_else()
    {
        // The test server, 31/10/2026: two people at one room mic sounded alike (0.745, over 0.7), yet only one matched
        // the enrolled sample well. The weaker (0.645 < 0.7) stays "Người nói N" instead of folding into Lan, and is not
        // close enough (under 0.8) to be taken for her split-off voice either.
        var lan = new float[] { 1f, 0f, 0f };
        var second = new float[] { 0.645f, 0.7416f, -0.1835f };
        var result = SpeakerMatcher.Suggest(
            [new("SPEAKER_00", 1000, [0.9f, 0.3f, 0.316f]), new("SPEAKER_01", 1000, second)],
            [C(Lan, lan)], 0.6, 0.1, 0.7, 0.7, 0.8);
        Assert.Equal(0.745, SpeakerMatcher.Cosine([0.9f, 0.3f, 0.316f], second), 0.005);
        Assert.Equal(Lan, result["SPEAKER_00"].UserId);
        Assert.False(result.ContainsKey("SPEAKER_01"));
        // At the old rule (no second bar) the stranger was folded into Lan.
        Assert.Equal(Lan, SpeakerMatcher.Suggest(
            [new("SPEAKER_00", 1000, [0.9f, 0.3f, 0.316f]), new("SPEAKER_01", 1000, second)], [C(Lan, lan)], 0.6, 0.1, 0.7, 0, 0.8)["SPEAKER_01"].UserId);
    }

    [Fact]
    public void A_voice_nearly_the_same_as_a_named_one_takes_its_name_whatever_it_scores_against_the_sample()
    {
        // The test server, 03/11/2026: one person singing came out as four voices at 0.81–0.85 to the main one, and
        // singing scores low against a sample read aloud, so none was suggested. At 0.83 the voice is that person,
        // named as surely as the main voice; at 0.75, where two different people have sounded, it stays unnamed.
        var result = SpeakerMatcher.Suggest(
            [new("SPEAKER_00", 30000, [0.8f, 0.6f, 0f]), new("SPEAKER_01", 6000, [0.5f, 0.7167f, 0.486f]),
                new("SPEAKER_02", 3000, [0.3f, 0.85f, 0.433f])],
            [C(Lan, [1f, 0f, 0f])], 0.6, 0.1, 0.7, 0.7, 0.8);
        Assert.Equal(0.83, SpeakerMatcher.Cosine([0.8f, 0.6f, 0f], [0.5f, 0.7167f, 0.486f]), 0.005);
        Assert.Equal(Lan, result["SPEAKER_01"].UserId);
        Assert.Equal(result["SPEAKER_00"].Score, result["SPEAKER_01"].Score);
        Assert.False(result.ContainsKey("SPEAKER_02"));
        // Nobody named, nothing to take after.
        Assert.Empty(SpeakerMatcher.Suggest([new("SPEAKER_00", 1000, [0.5f, 0.7167f, 0.486f])], [C(Lan, [1f, 0f, 0f])],
            0.6, 0.1, 0.7, 0.7, 0.8));
    }

    [Fact]
    public void A_voice_nearly_the_same_as_a_named_one_keeps_no_name_when_someone_else_matches_it_better()
    {
        // The defence of 03/12/2026: thầy Đông, never enrolled, sounded 0.81 like thầy Lâm's voice at the one room mic
        // and took Lâm's name, though his voice matched Khánh (0.675) and Hải (0.634) better than Lâm. The samples tell
        // two people apart where the voices cannot: he is not named, only his near tie suggested for the Secretary.
        var hoa = Guid.NewGuid();
        var dong = new float[] { 0.5f, 0.7167f, 0.486f };
        var speakers = new SpeechSpeaker[] { new("SPEAKER_00", 30000, [0.8f, 0.6f, 0f]), new("SPEAKER_01", 6000, dong) };
        SpeakerMatcher.Candidate[] candidates = [C(Lan, [1f, 0f, 0f]), C(Minh, [0f, 1f, 0f]), C(hoa, [-0.3f, 0.75f, 0.59f])];
        var result = SpeakerMatcher.Suggest(speakers, candidates, 0.6, 0.1, 0.7, 0.7, 0.8);
        Assert.Equal(0.83, SpeakerMatcher.Cosine([0.8f, 0.6f, 0f], dong), 0.005);
        Assert.Equal(Lan, result["SPEAKER_00"].UserId);
        Assert.Equal(Minh, result["SPEAKER_01"].UserId);
        Assert.False(result["SPEAKER_01"].Sure);
        // With Lan its own best match, the same voice is hers, as before.
        Assert.Equal(Lan, SpeakerMatcher.Suggest(speakers, [C(Lan, [1f, 0f, 0f])], 0.6, 0.1, 0.7, 0.7, 0.8)["SPEAKER_01"].UserId);
    }

    [Fact]
    public void The_weaker_voice_of_a_person_points_at_the_surer_one_until_the_secretary_decides()
    {
        var same = SpeakerMatcher.SameAs([("SPEAKER_00", Lan, 0.70, null), ("SPEAKER_01", Lan, 0.82, null),
            ("SPEAKER_02", Minh, 0.90, null)]);
        Assert.Equal("SPEAKER_01", same["SPEAKER_00"]);
        Assert.Single(same);

        // Named as Lan, a voice leads whatever its score; named someone else, it is out of the group.
        Assert.Equal("SPEAKER_00", SpeakerMatcher.SameAs([("SPEAKER_00", Lan, 0.70, Lan), ("SPEAKER_01", Lan, 0.82, null)])["SPEAKER_01"]);
        Assert.Empty(SpeakerMatcher.SameAs([("SPEAKER_00", Lan, 0.70, Minh), ("SPEAKER_01", Lan, 0.82, null)]));
    }

    [Fact]
    public void Scores_rank_each_person_by_their_best_sample_also_for_a_voice_left_unnamed()
    {
        // Every person and score is listed, named or not: what the transcription logs for each voice.
        var scores = SpeakerMatcher.Scores([new("SPEAKER_00", 1000, [1f, 1f])],
            [C(Lan, [1f, -0.6f]), C(Lan, [1f, 0.9f]), C(Minh, [1f, 0.5f])]);
        var ranked = scores["SPEAKER_00"];
        Assert.Equal(2, ranked.Length);
        Assert.Equal(Lan, ranked[0].UserId);
        Assert.Equal(SpeakerMatcher.Cosine([1f, 1f], [1f, 0.9f]), ranked[0].Score, 6);
        Assert.True(ranked[0].Score >= ranked[1].Score);
    }

    [Fact]
    public void A_runner_up_already_suggested_for_a_different_voice_does_not_block_the_best_match()
    {
        // Lan's own voice is A; voice B sounds like Minh (0.66) and a little like Lan (0.60), as Hải against Khánh
        // on 23/11. A and B differ (0.66 < 0.7), so Lan is not B and Minh is suggested.
        var a = new SpeechSpeaker("SPEAKER_00", 1000, [1f, 0.1f, 0f]);
        var b = new SpeechSpeaker("SPEAKER_01", 1000, [0.6f, 0.66f, 0.452f]);
        var result = Suggest([a, b], C(Lan, [1f, 0f, 0f]), C(Minh, [0f, 1f, 0f]));
        Assert.Equal(Lan, result["SPEAKER_00"].UserId);
        Assert.Equal(Minh, result["SPEAKER_01"].UserId);

        // Without Lan's own voice in the recording it is a near tie: Minh is suggested, not sure.
        var alone = Suggest([b], C(Lan, [1f, 0f, 0f]), C(Minh, [0f, 1f, 0f]));
        Assert.Equal(Minh, alone["SPEAKER_01"].UserId);
        Assert.False(alone["SPEAKER_01"].Sure);
    }
}
