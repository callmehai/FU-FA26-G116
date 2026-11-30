using System.Text;
using System.Text.RegularExpressions;

namespace TrustCabinet.Application.Summaries;

/// <summary>
/// Puts each point of a part summary back on the person who said it. Scored on twelve real meetings (30/11/2026), the
/// 7B model gave forty-five points to the wrong speaker, most often an unknown voice's ("Người nói 1") or the teacher's
/// to a named member, whatever the prompt said. A sentence that names one speaker of the part is checked against what
/// each of them said: when someone else said clearly more of its words, and the named one said at most half as many,
/// the name is replaced. Sentences about a presentation ("X trình bày") and those naming several people are left alone.
/// </summary>
public static partial class SpeakerGrounding
{
    /// <summary>Fewest telling words a sentence needs before it is checked: short ones match anybody.</summary>
    private const int FewestWords = 3;

    public static string Apply(string summary, IReadOnlyList<TranscriptLine> lines)
    {
        if (string.IsNullOrWhiteSpace(summary) || lines.Count == 0) return summary;
        var said = lines.GroupBy(l => l.Speaker)
            .ToDictionary(g => g.Key, g => Lower(string.Join('\n', g.Select(l => l.Text))), StringComparer.Ordinal);
        // Longest first, so "Người nói 12" is not read as "Người nói 1".
        var speakers = said.Keys.OrderByDescending(s => s.Length).ToList();
        var result = new StringBuilder();
        foreach (Match sentence in SentenceRegex().Matches(summary))
            result.Append(Regrounded(sentence.Value, speakers, said));
        return result.ToString();
    }

    private static string Regrounded(string sentence, List<string> speakers, Dictionary<string, string> said)
    {
        var named = speakers.Where(s => Names(sentence, s)).ToList();
        // "Người nói 12" also contains "Người nói 1": keep only names not inside a longer one found.
        named = [.. named.Where(n => !named.Any(m => m != n && m.Contains(n, StringComparison.Ordinal)))];
        if (named.Count != 1 || Lower(sentence).Contains("trình bày", StringComparison.Ordinal)) return sentence;
        var who = named[0];
        var words = TaskGrounding.Words(sentence.Replace(who, " ", StringComparison.Ordinal));
        if (words.Count < FewestWords) return sentence;
        int Score(string speaker) => words.Count(w => said[speaker].Contains(w, StringComparison.Ordinal));
        var own = Score(who);
        var best = speakers.Where(s => s != who).Select(s => (Speaker: s, Score: Score(s)))
            .OrderByDescending(x => x.Score).FirstOrDefault();
        if (best.Speaker is null) return sentence;
        var enough = Math.Max(FewestWords, (words.Count + 1) / 2);
        return best.Score >= enough && own * 2 <= best.Score
            ? Regex.Replace(sentence, Regex.Escape(who) + @"(?!\d)", best.Speaker.Replace("$", "$$"))
            : sentence;
    }

    /// <summary>Whether the sentence names this speaker, not a longer label that starts the same ("Người nói 12").</summary>
    private static bool Names(string sentence, string speaker)
        => Regex.IsMatch(sentence, Regex.Escape(speaker) + @"(?!\d)");

    /// <summary>A sentence with what ends it: up to ". ", "? ", "! " or a line break.</summary>
    [GeneratedRegex(@"[^.!?\n]*(?:[.!?]+(?=\s|$)|\n|$)\s*", RegexOptions.Singleline)]
    private static partial Regex SentenceRegex();

    private static string Lower(string text) => text.Normalize(NormalizationForm.FormC).ToLowerInvariant();
}
