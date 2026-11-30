using System.Text;

namespace TrustCabinet.Application.Summaries;

/// <summary>
/// Keeps the tasks of a draft to what the meeting record can carry. Scored on twelve real meetings (30/11/2026), the 7B
/// model wrote tasks for meetings where nobody was given anything (eighteen on one, five copies of one line on another)
/// whatever the prompt said, so the code holds the line, as <see cref="DeadlineGrounding"/> does for deadlines:
/// a task "- &lt;task&gt; — &lt;owner&gt; — &lt;deadline&gt;" is kept only when the record hands work out or has it taken on
/// (a cue such as "giao cho", "phụ trách", "để em làm") next to the owner's name, and only once. The Chair's recorded
/// conclusions are copied, and the model writes none of its own.
/// </summary>
public static class TaskGrounding
{
    private const string Dash = " — ";
    private const string Nothing = "Không có.";

    /// <summary>Words people use when work is handed out or taken on, in lower case.</summary>
    internal static readonly string[] Cues =
    [
        // Not "giao" alone: "giao diện" (user interface) is in every software meeting.
        "giao cho", "giao việc", "được giao", "giao nhiệm vụ", "giao lại", "phụ trách", "nhờ anh", "nhờ em", "nhờ chị",
        "nhờ bạn", "chịu trách nhiệm",
        "đảm nhận", "đảm nhiệm", "phân công", "deadline",
        "hạn chót", "về làm", "làm nốt", "ai làm", "nhận làm", "để em làm", "để tôi làm", "để anh làm",
        "để chị làm", "lo phần", "phải nộp", "nộp trước", "phải xong", "hoàn thành trước", "xử lý giúp", "sửa giúp",
    ];

    public static string Apply(string tasks, MeetingFacts facts)
    {
        if (string.IsNullOrWhiteSpace(tasks) || tasks.Trim() == Nothing) return tasks;
        var handedOut = Assignments(facts);
        if (handedOut.Count == 0) return Nothing;
        // People are called by their given name; an owner must be one of the people of the meeting: "Không có" (the
        // model's empty deadline read as an owner), "Thư ký" or a name nobody has is not one.
        var people = facts.Lines.Select(l => l.Speaker).Concat(facts.Agenda.Select(a => a.Presenter ?? ""))
            .Where(n => n.Length > 0 && !n.StartsWith("Người nói", StringComparison.Ordinal)).Select(GivenName).ToHashSet();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var kept = new List<string>();
        foreach (var line in tasks.Split('\n'))
        {
            if (!line.TrimStart().StartsWith('-')) continue;
            var parts = line.Split(Dash);
            // A task with nobody named, or named for someone no assignment mentions, is the model's own reading.
            if (parts.Length < 2 || SpeechAct(parts[0])) continue;
            var owner = GivenName(parts[1]);
            if (!people.Contains(owner)) continue;
            var words = Words(parts[0]);
            // The assignment must name the owner and say what the task is: two of its words at least. A name next to
            // "phụ trách" in a spec read aloud is not an assignment (30/11/2026).
            if (!handedOut.Any(window => window.Contains(owner, StringComparison.Ordinal)
                    && words.Count(w => window.Contains(w, StringComparison.Ordinal)) >= Math.Min(2, words.Count)))
                continue;
            if (seen.Add(Lower(line).Trim())) kept.Add(line.TrimEnd());
        }
        return kept.Count == 0 ? Nothing : string.Join('\n', kept);
    }

    /// <summary>
    /// Each place work is handed out or taken on: a line with a cue, with the line before and after it and their
    /// speakers ("Khánh làm phần này nhé." — "Ok để em làm."), in lower case.
    /// </summary>
    internal static List<string> Assignments(MeetingFacts facts)
    {
        var lines = facts.Lines;
        var windows = new List<string>();
        for (var i = 0; i < lines.Count; i++)
        {
            if (!Cues.Any(cue => Lower(lines[i].Text).Contains(cue, StringComparison.Ordinal))) continue;
            var window = new StringBuilder();
            for (var j = Math.Max(0, i - 1); j <= Math.Min(lines.Count - 1, i + 1); j++)
                window.Append(lines[j].Speaker).Append(": ").Append(lines[j].Text).Append('\n');
            windows.Add(Lower(window.ToString()));
        }
        foreach (var item in facts.Agenda.Where(a => Cues.Any(cue => Lower(a.Conclusion ?? "").Contains(cue, StringComparison.Ordinal))))
            windows.Add(Lower(item.Conclusion!));
        return windows;
    }

    /// <summary>
    /// A "task" that only says what someone said ("Đề xuất…", "Giải thích…", "Giao trách nhiệm trình bày…"): the model
    /// turned a rehearsal's talks into eleven of them (30/11/2026).
    /// </summary>
    internal static bool SpeechAct(string task)
    {
        var t = Lower(task).TrimStart('-', ' ');
        return SpeechActs.Any(v => t.StartsWith(Lower(v), StringComparison.Ordinal));
    }

    private static readonly string[] SpeechActs =
    [
        "đề xuất", "giải thích", "trình bày", "nhấn mạnh", "thảo luận", "nêu", "báo cáo về", "phát biểu", "hỏi", "trả lời",
        "giới thiệu", "nhắc", "góp ý", "chia sẻ", "giao trách nhiệm trình bày", "đánh giá về", "phân tích",
    ];

    /// <summary>Syllables too common to tell one task from another.</summary>
    private static readonly HashSet<string> Common =
    [
        "các", "của", "cho", "và", "với", "theo", "trong", "những", "một", "này", "đó", "lại", "thêm", "việc", "công",
        "phần", "hoàn", "thành", "thực", "hiện", "tiếp", "tục", "chuẩn", "bị", "xem", "xét", "trước", "sau", "ngày", "tuần",
        "tháng", "giao", "phụ", "trách", "nhiệm", "người", "được", "cần", "phải", "làm", "đến", "về", "nội", "dung",
        "cuộc", "họp", "trình", "bày", "hệ", "thống", "chức", "năng", "luồng", "quản", "lý", "dự", "án",
    ];

    /// <summary>The telling syllables of a task: lower case, three letters or more, the common ones left out.</summary>
    internal static List<string> Words(string task)
        => [.. Lower(task).TrimStart('-', ' ').Split((char[])[' ', ',', '.', ';', ':', '(', ')', '"', '/'], StringSplitOptions.RemoveEmptyEntries)
            .Where(w => w.Length >= 3 && !Common.Contains(w)).Distinct()];

    /// <summary>The name people are called by: the last word of a Vietnamese full name ("Hoàng Đức Lộc" → "lộc").</summary>
    internal static string GivenName(string owner)
    {
        var words = Lower(owner).Split((char[])[' ', ',', '.', '(', ')'], StringSplitOptions.RemoveEmptyEntries);
        return words.Length == 0 ? "\u0000" : words[^1];
    }

    /// <summary>
    /// The Chair's conclusions, from the data only: the conclusion recorded on each agenda item, copied as written. The
    /// model's own "conclusions" are dropped. Asked to write them only where something was decided, the 7B model still
    /// turned a rehearsal with no Chair into seventeen of them, and answered "Không có." for a meeting whose two items
    /// had the Chair's conclusion (30/11/2026). They are the operative text, as the vote lines are, and the Secretary can
    /// still add one by hand. Without any recorded, a meeting with a closed vote keeps what the model wrote about it.
    /// </summary>
    public static string Conclusions(string conclusions, MeetingFacts facts)
    {
        var recorded = facts.Agenda.Where(a => !string.IsNullOrWhiteSpace(a.Conclusion))
            .Select(a => $"- {a.Title.Trim()}: {Sentence(a.Conclusion!)}").ToList();
        if (recorded.Count > 0) return string.Join('\n', recorded);
        return facts.Votes.Count > 0 ? conclusions : Nothing;
    }

    private static string Sentence(string text)
    {
        var t = string.Join(' ', text.Split((char[])['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).Select(l => l.Trim())).Trim();
        return t.EndsWith('.') || t.EndsWith('!') || t.EndsWith('?') ? t : t + ".";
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
