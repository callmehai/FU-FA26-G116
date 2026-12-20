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
        "giao cho", "giao chị", "giao anh", "giao em", "giao cô", "giao thầy", "giao bạn", "giao việc", "được giao", "giao nhiệm vụ", "giao lại", "phụ trách", "nhờ anh", "nhờ em", "nhờ chị",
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
        var people = People(facts);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var kept = new List<string>();
        foreach (var line in tasks.Split('\n'))
        {
            if (!line.TrimStart().StartsWith('-')) continue;
            var parts = line.Split(Dash);
            if (SpeechAct(parts[0])) continue;
            var words = Words(parts[0]);
            // A task of common words only ("Quản lý cuộc họp và dự án") says nothing an assignment could be told by.
            if (words.Count == 0) continue;
            var owner = parts.Length < 2 ? "" : GivenName(parts[1]);
            // The assignment must give the work to the owner and say what it is: two of its words at least. A name next
            // to "phụ trách" in a spec read aloud is not an assignment (30/11/2026).
            var task = people.Contains(owner)
                && handedOut.Any(a => a.Gives(owner) && Names(words, a.About(owner)))
                ? line.TrimEnd()
                : Reassigned(parts, words, handedOut, facts);
            // The same work for the same person once, whatever deadline each copy gives.
            if (task is not null && seen.Add(Lower(string.Join(Dash, task.Split(Dash).Take(2))).Trim().TrimEnd('.'))) kept.Add(task);
        }
        return kept.Count == 0 ? Nothing : string.Join('\n', kept);
    }

    private static bool Names(List<string> words, string said)
        => words.Count(w => said.Contains(w, StringComparison.Ordinal)) >= Math.Min(2, words.Count);

    /// <summary>
    /// A task the record hands out, written for the wrong person or nobody: the 7B model wrote the Chair who gave it, or
    /// left the owner out, for four of five tasks of one meeting (30/11/2026). When one line hands this work out and
    /// calls exactly one person, the task goes to that person; otherwise it is dropped.
    /// </summary>
    private static string? Reassigned(string[] parts, List<string> words, List<Assignment> handedOut, MeetingFacts facts)
    {
        // Half the task's words at least: a long line of a rehearsal shares two words with almost any task (30/11/2026).
        var to = handedOut.Where(a => a.CalledHere.Count == 1 && Names(words, a.Line)
                && words.Count(w => a.Line.Contains(w, StringComparison.Ordinal)) * 2 >= words.Count).Select(a => a.CalledHere.First())
            .Distinct().ToList();
        if (to.Count != 1) return null;
        var name = FullNames(facts).GetValueOrDefault(to[0], to[0]);
        // The model's deadline is the last part when it says one; DeadlineGrounding has already kept it to the record.
        var due = parts.Length >= 2 && parts[^1].Any(char.IsDigit) ? Dash + parts[^1].Trim() : "";
        return $"{parts[0].TrimEnd()}{Dash}{name}{due}";
    }

    /// <summary>The full name of each given name in the meeting: speakers and presenters.</summary>
    private static Dictionary<string, string> FullNames(MeetingFacts facts)
        => facts.Lines.Select(l => l.Speaker).Concat(facts.Agenda.Select(a => a.Presenter ?? ""))
            .Where(n => n.Length > 0 && !n.StartsWith("Người nói", StringComparison.Ordinal))
            .GroupBy(GivenName).ToDictionary(g => g.Key, g => g.OrderByDescending(n => n.Length).First().Trim());

    /// <summary>
    /// Words that set when work is due. A Chair hands work out by calling a name and a deadline more often than with a
    /// cue ("Sơn khảo sát lại dung lượng, báo cáo tôi trước thứ Hai."): on six seeded meetings (30/11/2026) nine of
    /// sixteen tasks were said that way, and all of them were dropped.
    /// </summary>
    internal static readonly string[] DueWords =
    [
        // Not "hạn" alone: "hạn chế" (limit) is common.
        "trước ngày", "trước thứ", "trước chủ nhật", "trước cuối", "trước buổi", "trước khi họp", "trước tết", "thời hạn",
        "hạn nộp", "hạn là", "chậm nhất", "trong tuần này", "trong hôm nay",
    ];

    private static readonly string[] RoleWords = ["là người phụ trách", "là phụ trách", "người phụ trách", "trưởng phụ trách"];

    /// <summary>
    /// Words of a presenter passing the floor to the next one. "Phần tiếp theo là phần thiết kế hệ thống của bạn Huy phụ
    /// trách." introduced Huy's talk at the rehearsal of 20/12/2026, and both the 7B and the 35B model made it a task
    /// "Thiết kế hệ thống — Nguyễn Quang Huy". A line that also says when work is due still hands it out.
    /// </summary>
    private static readonly string[] HandOver =
    [
        "phần tiếp theo", "tiếp theo là phần", "tiếp theo sẽ là phần", "tiếp theo sẽ đến phần", "tiếp theo đến phần",
        "sau đây là phần", "sau đây sẽ là phần", "chuyển sang phần", "đến phần của", "xin mời", "nhường lời",
    ];

    /// <summary>The given names of the people of the meeting: speakers and presenters, unknown voices left out.</summary>
    internal static HashSet<string> People(MeetingFacts facts)
        => facts.Lines.Select(l => l.Speaker).Concat(facts.Agenda.Select(a => a.Presenter ?? ""))
            .Where(n => n.Length > 0 && !n.StartsWith("Người nói", StringComparison.Ordinal)).Select(GivenName).ToHashSet();

    /// <summary>
    /// A line that hands work out or takes it on: it has a cue, it calls one of the people by name followed by "sẽ", or
    /// it calls one of the people by name and says when the work is due. A presenter passing the floor does not, unless
    /// the line also says when work is due.
    /// </summary>
    internal static bool HandsOut(TranscriptLine line, HashSet<string> people)
    {
        // A role being described ("Khánh là người phụ trách tài liệu") is not work handed out in the meeting.
        var text = RoleWords.Aggregate(Lower(line.Text), (t, role) => t.Replace(role, " ", StringComparison.Ordinal));
        var due = DueWords.Any(d => text.Contains(d, StringComparison.Ordinal));
        if (!due && HandOver.Any(h => text.Contains(h, StringComparison.Ordinal))) return false;
        if (Cues.Any(cue => text.Contains(cue, StringComparison.Ordinal))) return true;
        if (CalledToDo(Split(text), people)) return true;
        return due && Split(text).Any(people.Contains);
    }

    /// <summary>
    /// A person called by name and told what they will do: "Huy sẽ dọn sạch dữ liệu…", "Khánh thì sẽ sửa…". The Chair of
    /// 19/12/2026 handed out the work of four people this way, with no cue and no deadline, and the draft kept a single
    /// task, given to the wrong people. A given name that is also a pronoun ("anh", "em") is left out: "anh sẽ" is said by everyone.
    /// </summary>
    internal static bool CalledToDo(string[] words, HashSet<string> people)
    {
        for (var k = 0; k + 1 < words.Length; k++)
        {
            if (!people.Contains(words[k]) || Pronouns.Contains(words[k])) continue;
            if (words[k + 1] == "sẽ" || (words[k + 1] == "thì" && k + 2 < words.Length && words[k + 2] == "sẽ")) return true;
        }
        return false;
    }

    private static readonly HashSet<string> Pronouns = ["anh", "chị", "em", "bạn", "cô", "thầy", "mình", "tôi", "ông", "bà"];

    /// <summary>
    /// The lines that hand work out, as "Speaker: text", for the model to write the tasks from: it writes them from the
    /// summaries otherwise, which keep the topic but drop who was given what by when.
    /// </summary>
    public static List<string> HandOutLines(MeetingFacts facts, int most = 40)
    {
        var people = People(facts);
        return [.. Sentences(facts).Where(l => HandsOut(l, people)).Take(most).Select(l => $"{l.Speaker}: {l.Text.Trim()}")];
    }

    /// <summary>
    /// One place work is handed out or taken on, in lower case: the line and the lines before and after it with their
    /// speakers, the names called in what was said, and who said they would do it.
    /// </summary>
    internal sealed record Assignment(string Line, string Text, HashSet<string> Called, HashSet<string> TookOn,
        HashSet<string> CalledHere)
    {
        /// <summary>
        /// Where the task must be named: the line that hands it out, or the whole exchange for someone who took it on
        /// ("Ai sửa lỗi đăng nhập?" — "Để em làm."). A neighbour's words are not the work handed out (30/11/2026).
        /// </summary>
        public string About(string owner) => TookOn.Contains(owner) ? Text : Line;

        /// <summary>
        /// Whether the work went to this person: called by name, or taking it on. Speaking the line is not enough: a
        /// member reading out "X phụ trách…" from a spec, or a Chair handing work out, became its owner eleven times
        /// once the lines were shown to the model (30/11/2026).
        /// </summary>
        public bool Gives(string owner) => Called.Contains(owner) || TookOn.Contains(owner);
    }

    /// <summary>Words of someone taking work on themselves.</summary>
    private static readonly string[] TakeOn =
        ["để em làm", "để tôi làm", "để anh làm", "để chị làm", "nhận làm", "em nhận", "tôi nhận", "em làm cho", "em sẽ làm", "để em lo"];

    /// <summary>
    /// Each place work is handed out or taken on: a line that <see cref="HandsOut"/>, with the line before and after it
    /// ("Khánh làm phần này nhé." — "Ok để em làm.").
    /// </summary>
    internal static List<Assignment> Assignments(MeetingFacts facts)
    {
        var lines = Sentences(facts);
        var people = People(facts);
        var found = new List<Assignment>();
        for (var i = 0; i < lines.Count; i++)
        {
            if (!HandsOut(lines[i], people)) continue;
            var text = new StringBuilder();
            var called = new HashSet<string>(StringComparer.Ordinal);
            var tookOn = new HashSet<string>(StringComparer.Ordinal);
            for (var j = Math.Max(0, i - 1); j <= Math.Min(lines.Count - 1, i + 1); j++)
            {
                var said = Lower(lines[j].Text);
                text.Append(Lower(lines[j].Speaker)).Append(": ").Append(said).Append('\n');
                // Not the speaker's own name: "hội trường" said by Trường, "em là Hải" said by Hải.
                var speaker = GivenName(lines[j].Speaker);
                called.UnionWith(Split(said).Where(w => people.Contains(w) && w != speaker));
                if (TakeOn.Any(t => said.Contains(t, StringComparison.Ordinal))) tookOn.Add(GivenName(lines[j].Speaker));
            }
            var here = Lower(lines[i].Text);
            var self = GivenName(lines[i].Speaker);
            found.Add(new(here, text.ToString(), called, tookOn, [.. Split(here).Where(w => people.Contains(w) && w != self)]));
        }
        foreach (var item in facts.Agenda.Where(a => Cues.Any(cue => Lower(a.Conclusion ?? "").Contains(cue, StringComparison.Ordinal))))
        {
            var said = Lower(item.Conclusion!);
            HashSet<string> named = [.. Split(said).Where(people.Contains)];
            found.Add(new(said, said, named, [], named));
        }
        return found;
    }

    /// <summary>
    /// The record a sentence at a time: work is handed out in one sentence. A long line of a rehearsal said "…phụ trách
    /// gửi email…" in one sentence and "khánh trình bày" in the next, and four tasks went to Khánh (30/11/2026).
    /// </summary>
    private static List<TranscriptLine> Sentences(MeetingFacts facts)
        => [.. facts.Lines.SelectMany(l => l.Text.Split((char[])['.', '?', '!'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(t => t.Length > 0).Select(t => l with { Text = t + "." }))];

    private static string[] Split(string text)
        => text.Split((char[])[' ', ',', '.', ';', ':', '?', '!', '"', '(', ')', '\n'], StringSplitOptions.RemoveEmptyEntries);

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
        "giới thiệu", "nhắc", "góp ý", "chia sẻ", "giao trách nhiệm trình bày", "đánh giá về", "phân tích", "giao việc",
        "người phụ trách",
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
