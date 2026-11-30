using System.Text;

namespace TrustCabinet.Application.Summaries;

/// <summary>
/// Keeps the tasks of a draft to what the meeting record can carry. Scored on twelve real meetings (30/11/2026), the 7B
/// model wrote tasks for meetings where nobody was given anything (eighteen on one, five copies of one line on another)
/// whatever the prompt said, so the code holds the line, as <see cref="DeadlineGrounding"/> does for deadlines:
/// <list type="bullet">
/// <item>a record in which nobody hands out or takes on work (no "giao", "phụ trách", "nhờ"… anywhere) has no tasks;</item>
/// <item>the same task line twice is written once;</item>
/// <item>an owner — the middle part of "- &lt;task&gt; — &lt;owner&gt; — &lt;deadline&gt;" — nobody in the record is called is
/// dropped, the task kept.</item>
/// </list>
/// </summary>
public static class TaskGrounding
{
    private const string Dash = " — ";
    private const string Nothing = "Không có.";

    /// <summary>Words people use when work is handed out or taken on, in lower case.</summary>
    internal static readonly string[] Cues =
    [
        // Not "giao" alone: "giao diện" (user interface) is in every software meeting.
        "giao cho", "giao việc", "được giao", "giao nhiệm vụ", "giao lại", "phụ trách", "nhờ", "chịu trách nhiệm",
        "đảm nhận", "đảm nhiệm", "phân công", "deadline",
        "hạn chót", "về làm", "làm nốt", "ai làm", "nhận làm", "sẽ làm", "để em làm", "để tôi làm", "để anh làm",
        "để chị làm", "lo phần", "phải nộp", "nộp trước", "phải xong", "hoàn thành trước", "xử lý giúp", "sửa giúp",
    ];

    public static string Apply(string tasks, MeetingFacts facts)
    {
        if (string.IsNullOrWhiteSpace(tasks) || tasks.Trim() == Nothing) return tasks;
        var record = Record(facts);
        if (!Cues.Any(cue => record.Contains(cue, StringComparison.Ordinal))) return Nothing;
        var names = facts.Lines.Select(l => l.Speaker).Concat(facts.Agenda.Select(a => a.Presenter ?? ""))
            .Where(n => n.Length > 0).Select(Lower).ToHashSet();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var kept = new List<string>();
        foreach (var line in tasks.Split('\n'))
        {
            var grounded = Owner(line, names, record);
            if (grounded.TrimStart().StartsWith('-') && !seen.Add(Lower(grounded).Trim())) continue;
            kept.Add(grounded);
        }
        var text = string.Join('\n', kept).Trim();
        return text.Length == 0 ? Nothing : text;
    }

    /// <summary>Words of a decision being taken, in lower case.</summary>
    internal static readonly string[] DecisionCues = ["kết luận", "chốt", "thống nhất", "quyết định", "thông qua"];

    /// <summary>
    /// The Chair's conclusions, or "Không có." when the record holds none: no agenda item has a recorded conclusion and
    /// nobody says anything is concluded, settled, agreed or decided. On a rehearsal with no Chair the model wrote
    /// seventeen "conclusions" out of what was presented (30/11/2026).
    /// </summary>
    public static string Conclusions(string conclusions, MeetingFacts facts)
    {
        if (facts.Agenda.Any(a => !string.IsNullOrWhiteSpace(a.Conclusion))) return conclusions;
        var record = Record(facts);
        return DecisionCues.Any(cue => record.Contains(cue, StringComparison.Ordinal)) ? conclusions : Nothing;
    }

    /// <summary>A task line without the owner part when nobody of that name speaks, presents or is spoken of.</summary>
    internal static string Owner(string line, IReadOnlySet<string> names, string record)
    {
        if (!line.TrimStart().StartsWith('-')) return line;
        var parts = line.Split(Dash);
        if (parts.Length < 2) return line;
        var owner = Lower(parts[1]).Trim();
        if (owner.Length == 0 || names.Contains(owner) || names.Any(n => n.Contains(owner, StringComparison.Ordinal)
            || owner.Contains(n, StringComparison.Ordinal)) || record.Contains(owner, StringComparison.Ordinal))
            return line;
        return string.Join(Dash, parts.Where((_, i) => i != 1));
    }

    private static string Record(MeetingFacts facts)
    {
        var record = new StringBuilder(facts.Title).Append('\n');
        foreach (var item in facts.Agenda) record.Append(item.Title).Append('\n').Append(item.Conclusion).Append('\n');
        // A closed vote is a decision taken ("Kết luận: Thông qua").
        foreach (var vote in facts.Votes) record.Append(vote).Append('\n');
        foreach (var line in facts.Lines) record.Append(line.Text).Append('\n');
        return Lower(record.ToString());
    }

    private static string Lower(string text) => text.Normalize(NormalizationForm.FormC).ToLowerInvariant();
}
