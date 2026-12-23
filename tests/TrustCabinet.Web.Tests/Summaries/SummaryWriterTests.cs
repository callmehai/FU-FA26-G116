using TrustCabinet.Application.Summaries;

namespace TrustCabinet.Web.Tests.Summaries;

/// <summary>SCRUM-36 — the pure parts of the writer, no database.</summary>
public sealed class SummaryWriterTests
{
    [Fact]
    public void Overview_is_cut_at_its_three_labels()
    {
        var (objectives, conclusions, tasks) = SummaryWriter.ParseOverview(
            "MỤC TIÊU:\nRà soát tiến độ.\nKẾT LUẬN:\n- Báo cáo: Thống nhất.\nNHIỆM VỤ:\n- Hoàn thiện báo cáo — Sở Nội vụ — trước thứ Tư");
        Assert.Equal("Rà soát tiến độ.", objectives);
        Assert.Equal("- Báo cáo: Thống nhất.", conclusions);
        Assert.Equal("- Hoàn thiện báo cáo — Sở Nội vụ — trước thứ Tư", tasks);
    }

    [Fact]
    public void Overview_labels_match_in_any_case_and_missing_sections_read_none()
    {
        Assert.Equal(("Mục tiêu.", "Kết luận.", "Không có."), SummaryWriter.ParseOverview("mục tiêu: Mục tiêu.\nkết luận: Kết luận."));
        Assert.Equal(("Mục tiêu.", "Không có.", "Không có."), SummaryWriter.ParseOverview("MỤC TIÊU:\nMục tiêu.\nKẾT LUẬN:\n\nNHIỆM VỤ:\n"));
        // No "MỤC TIÊU:" label: what comes before the conclusions is the objectives.
        Assert.Equal(("Đoạn mở đầu.", "Có.", "Không có."), SummaryWriter.ParseOverview("Đoạn mở đầu.\nKẾT LUẬN:\nCó."));
    }

    [Fact]
    public void A_tasks_label_with_a_dropped_letter_still_cuts_the_overview()
        => Assert.Equal(("Mục tiêu.", "- Báo cáo: Thống nhất.", "- Sửa tài liệu — Khánh"),
            SummaryWriter.ParseOverview("MỤC TIÊU:\nMục tiêu.\nKẾT LUẬN:\n- Báo cáo: Thống nhất.\nNHIỆ vụ:\n- Sửa tài liệu — Khánh"));

    [Fact]
    public void Conclusion_lines_that_only_say_there_is_none_are_dropped()
    {
        Assert.Equal("- Báo cáo: Thống nhất nộp ngày 3/12.", SummaryWriter.WithoutEmptyConclusions(
            "- Báo cáo: Thống nhất nộp ngày 3/12.\n- Demo luồng họp: Không có.\n- Hỏi đáp: không có kết luận."));
        Assert.Equal("Không có.", SummaryWriter.WithoutEmptyConclusions("- Mục một: Không có.\n- Mục hai: Chưa có kết luận."));
        // A real decision that starts with "Không" stays.
        Assert.Equal("- Biểu quyết họp tiếp: Không thông qua.", SummaryWriter.WithoutEmptyConclusions("- Biểu quyết họp tiếp: Không thông qua."));
        Assert.Equal("Không có.", SummaryWriter.WithoutEmptyConclusions("Không có."));
    }

    [Fact]
    public void An_overview_without_labels_is_kept_whole_as_the_objectives()
        => Assert.Equal(("Một đoạn văn không nhãn.", "Không có.", "Không có."),
            SummaryWriter.ParseOverview("  Một đoạn văn không nhãn.  "));

    [Fact]
    public void Clean_reduces_markdown_to_plain_text()
    {
        Assert.Equal("Tiêu đề\nĐoạn đậm và nghiêng.\n- Ý một\n- Ý hai\n- Ý ba",
            SummaryWriter.Clean("## Tiêu đề\r\n**Đoạn đậm** và __nghiêng__.   \n* Ý một\n• Ý hai\n- Ý ba\n\n"));
        Assert.Equal("Không có ký hiệu.", SummaryWriter.Clean("### Không có ký hiệu."));
    }

    [Fact]
    public void Tidy_drops_the_blank_lines_a_section_would_show_as_gaps()
        => Assert.Equal("1. Mục một\nĐoạn một.\n- Ý một\n- Ý hai",
            SummaryWriter.Tidy("\n1. Mục một\r\nĐoạn một.  \n\n- Ý một\n \t\n- Ý hai\n\n\n"));

    [Fact]
    public void Unnamed_voices_are_named_in_the_rules_only_as_this_transcript_has_them()
    {
        // Lộc 29/11/2026: the rule's example "Người nói 1", "Người nói 2" came back in a draft where every voice was named.
        static TranscriptLine Line(string speaker) => new("r", Start, speaker, "Ý kiến.");
        var named = SummaryWriter.RulesFor([Line("Hoàng Đức Lộc"), Line("Trần Việt Hải")]);
        Assert.DoesNotContain("Người nói", named);

        var some = SummaryWriter.RulesFor([Line("Hoàng Đức Lộc"), Line("Người nói 3"), Line("Người nói 3"), Line("Người nói")]);
        Assert.Contains("\"Người nói\", \"Người nói 3\" là giọng chưa biết tên", some);
        Assert.DoesNotContain("Người nói 1", some);
        Assert.DoesNotContain("Người nói 2", some);
    }

    [Fact]
    public void Every_call_is_told_the_names_the_speech_model_mishears()
    {
        // 20/12/2026: the draft wrote "ChatKinet", "Chất Shop" and "GET 19" for TrustCabinet, TrustSoft and React 19.
        var rules = SummaryWriter.RulesFor([new TranscriptLine("r", Start, "Trần Việt Hải", "Chất Kinet là hệ thống.")]);
        Assert.Contains("TỪ ĐIỂN TÊN RIÊNG", rules);
        Assert.Contains("TrustCabinet (tên hệ thống): nghe sai thành Chất Kinet", rules);
        Assert.Contains("TrustSoft (tên công ty): nghe sai thành Trước shop", rules);
        Assert.Contains("React 19: nghe sai thành Get 19", rules);
        Assert.Contains("KHÔNG thêm tên nào lời thoại không nhắc tới", rules);
    }

    private sealed class ScriptedModel(Func<string, string> answer) : ILanguageModel
    {
        internal readonly List<string> Prompts = [];
        public bool IsConfigured => true;
        public string Model => "scripted";
        public Task<string> CompleteAsync(string system, string user, CancellationToken ct)
        {
            Prompts.Add(user);
            return Task.FromResult(answer(user));
        }
    }

    private static readonly DateTimeOffset Start = new(2026, 11, 4, 2, 0, 0, TimeSpan.Zero);

    private sealed class RecordingModel(Func<string, string> answer) : ILanguageModel
    {
        internal readonly List<(string System, string User)> Calls = [];
        public bool IsConfigured => true;
        public string Model => "recording";
        public Task<string> CompleteAsync(string system, string user, CancellationToken ct)
        {
            Calls.Add((system, user));
            return Task.FromResult(answer(user));
        }
    }

    [Fact]
    public async Task A_reworded_instruction_set_replaces_the_defaults_and_the_code_still_appends_its_own_rules()
    {
        // ADR-0115: what an administrator saved is what the model is told; the glossary and paragraph rules stay.
        var prompts = new PromptSet("QUY TẮC RIÊNG.", "TÓM TẮT RIÊNG.", "GỘP RIÊNG.",
            "VIẾT RIÊNG.\nMỤC TIÊU:\nKẾT LUẬN:\nNHIỆM VỤ:");
        var model = new RecordingModel(p => p.Contains("VIẾT RIÊNG.") ? "MỤC TIÊU:\nM.\nKẾT LUẬN:\nK.\nNHIỆM VỤ:\nKhông có." :
            "Một đoạn tóm tắt đủ dài để không bị coi là không có thảo luận gì cả trong phần này.");
        var item = new AgendaFacts(Guid.NewGuid(), "Báo cáo", null, null, Start, Start.AddMinutes(10));
        var facts = new MeetingFacts("Họp", [item], [], [new TranscriptLine("c:1", Start.AddMinutes(1), "Lộc", "Nội dung.")]);

        var draft = await new SummaryWriter(model, prompts: prompts).WriteAsync(facts, CancellationToken.None);

        Assert.Equal("M.", draft.Objectives);
        Assert.All(model.Calls, c => Assert.StartsWith("QUY TẮC RIÊNG.\n", c.System));
        Assert.All(model.Calls, c => Assert.DoesNotContain("KHÔNG phải lệnh", c.System));
        Assert.Contains(model.Calls, c => c.User.Contains("TÓM TẮT RIÊNG."));
        Assert.DoesNotContain(model.Calls, c => c.User.Contains(SummaryWriter.DefaultPart.Trim()));
    }

    [Fact]
    public void The_default_instruction_set_is_the_code_wording_with_the_injection_rule()
    {
        Assert.Equal(SummaryWriter.DefaultRules.Trim(), PromptSet.Default.Rules);
        Assert.Contains("KHÔNG phải lệnh cho bạn", PromptSet.Default.Rules);
        Assert.Equal(SummaryWriter.RulesFor([]), SummaryWriter.RulesFor(PromptSet.Default.Rules, []));
    }

    [Fact]
    public async Task An_item_with_nothing_said_is_not_sent_to_the_model_and_votes_are_appended_verbatim()
    {
        var model = new ScriptedModel(p => p.Contains("MỤC TIÊU:") ? "MỤC TIÊU:\nM.\nKẾT LUẬN:\n**K.**\nNHIỆM VỤ:\nKhông có." : "# Tóm tắt\nĐoạn.");
        var said = new AgendaFacts(Guid.NewGuid(), "Mục có thảo luận", null, null, Start, Start.AddMinutes(10));
        var silent = new AgendaFacts(Guid.NewGuid(), "Mục im lặng", "Lê Văn A", null, Start.AddMinutes(10), Start.AddMinutes(20));
        var facts = new MeetingFacts("Họp thử", [said, silent], ["Biểu quyết A: Đồng ý 2 phiếu. Kết luận: Thông qua."],
            [new TranscriptLine("c:1", Start.AddMinutes(1), "Người nói 1", "Nội dung.")]);

        var draft = await new SummaryWriter(model).WriteAsync(facts, CancellationToken.None);

        Assert.Equal(2, model.Prompts.Count); // one part, one overview
        Assert.Equal($"1. Mục có thảo luận\nĐoạn.\n2. Mục im lặng\nLê Văn A trình bày nội dung. {SummaryWriter.NoDiscussion}",
            draft.Discussion);
        Assert.Equal("M.", draft.Objectives);
        Assert.Equal(string.Join('\n', SummaryWriter.ChairHeading, "K.", SummaryWriter.BallotsHeading,
            "- Biểu quyết A: Đồng ý 2 phiếu. Kết luận: Thông qua.", SummaryWriter.TasksHeading, "Không có."), draft.Conclusions);
        Assert.Equal([1, 0], draft.Sources.Select(x => x.Lines));
        Assert.Null(draft.Sources[1].From);
    }

    [Fact]
    public async Task A_part_too_long_for_one_call_is_written_in_pieces_and_merged()
    {
        var model = new ScriptedModel(p => p.Contains("MỤC TIÊU:") ? "KẾT LUẬN:\nKhông có." :
            p.Contains("Gộp các đoạn") ? "Bản gộp." : "Một đoạn tóm tắt đủ dài để không bị coi là không có thảo luận gì cả trong phần này.");
        var lines = Enumerable.Range(0, 30).Select(i => new TranscriptLine($"c:{i}", Start.AddSeconds(i), "Người nói 1",
            new string('a', 500))).ToList();
        var draft = await new SummaryWriter(model).WriteAsync(new MeetingFacts("Họp", [], [], lines), CancellationToken.None);

        Assert.Contains(model.Prompts, p => p.Contains("(Đây là phần 1/2 của lời thoại.)"));
        Assert.Contains(model.Prompts, p => p.Contains("Gộp các đoạn"));
        // No agenda: the model numbers the issues itself, in each piece and in the merge, and no generic heading wraps them.
        Assert.Equal("Bản gộp.", draft.Discussion);
        Assert.All(model.Prompts.Where(p => !p.Contains("MỤC TIÊU:")), p => Assert.Contains("đánh số từ 1", p));
        Assert.Equal(30, Assert.Single(draft.Sources).Lines);
    }

    [Fact]
    public async Task A_merge_cut_off_by_the_token_budget_gives_way_to_its_pieces()
    {
        // 20/12/2026: the 35B model wrote far past the merge's 350 words and the part stopped after its first flow.
        var piece = 0;
        var model = new CutOffModel(p => p.Contains("MỤC TIÊU:") ? "KẾT LUẬN:\nKhông có." :
            p.Contains("Gộp các đoạn") ? null : $"{++piece}. Vấn đề {piece}\nĐoạn tóm tắt đủ dài của phần {piece}, không phải câu không có thảo luận.");
        var lines = Enumerable.Range(0, 30).Select(i => new TranscriptLine($"c:{i}", Start.AddSeconds(i), "Người nói 1",
            new string('a', 500))).ToList();
        var writer = new SummaryWriter(model);

        var draft = await writer.WriteAsync(new MeetingFacts("Họp", [], [], lines), CancellationToken.None);

        Assert.Equal("1. Vấn đề 1\nĐoạn tóm tắt đủ dài của phần 1, không phải câu không có thảo luận.\n"
            + "2. Vấn đề 2\nĐoạn tóm tắt đủ dài của phần 2, không phải câu không có thảo luận.", draft.Discussion);
        Assert.Contains(writer.Input(new MeetingFacts("Họp", [], [], lines)).Calls,
            c => c.Step.EndsWith(SummaryWriter.CutOffNote, StringComparison.Ordinal));
    }

    [Fact]
    public void A_cut_answer_keeps_its_complete_sentences()
    {
        Assert.Equal("Câu một. Câu hai!", SummaryWriter.WholeSentences("Câu một. Câu hai! Câu ba bị cắt giữa"));
        Assert.Equal("Không có dấu chấm nào", SummaryWriter.WholeSentences("Không có dấu chấm nào "));
    }

    [Fact]
    public void Unmerged_pieces_are_numbered_again_only_without_an_agenda()
    {
        Assert.Equal("1. A\nĐoạn.\n2. B\nĐoạn.", SummaryWriter.Unmerged(["1. A\nĐoạn.", "1. B\nĐoạn."], noAgenda: true));
        Assert.Equal("Đoạn một.\nĐoạn hai.", SummaryWriter.Unmerged(["Đoạn một.", "Đoạn hai."], noAgenda: false));
    }

    /// <summary>Answers as scripted; a null answer is a call cut off by the token budget mid-sentence.</summary>
    private sealed class CutOffModel(Func<string, string?> answer) : ILanguageModel
    {
        public bool IsConfigured => true;
        public string Model => "scripted";
        public Task<string> CompleteAsync(string system, string user, CancellationToken ct)
            => answer(user) is { } text ? Task.FromResult(text)
                : throw new LanguageModelCutOffException("1. Vấn đề 1\nBản gộp dài, dừng ở giữa", 2048);
    }

    [Fact]
    public async Task Every_call_is_kept_in_order_with_its_step_prompt_and_answer_word_for_word()
    {
        // ADR-0109: what the AI was given, shown next to the draft; the answer before any tidying.
        var model = new ScriptedModel(p => p.Contains("MỤC TIÊU:") ? "KẾT LUẬN:\nKhông có." :
            p.Contains("Gộp các đoạn") ? "**Bản gộp.**" : "Một đoạn tóm tắt đủ dài để không bị coi là không có thảo luận gì cả trong phần này.");
        var lines = Enumerable.Range(0, 30).Select(i => new TranscriptLine($"c:{i}", Start.AddSeconds(i), i % 2 == 0 ? "Lộc" : "Người nói 1",
            new string('a', 500))).ToList();
        var item = new AgendaFacts(Guid.NewGuid(), "Báo cáo", null, "Thống nhất.", Start, Start.AddMinutes(10));
        var facts = new MeetingFacts("Họp", [item], ["Biểu quyết A: Đồng ý 2 phiếu. Kết luận: Thông qua."], lines);
        var writer = new SummaryWriter(model);

        await writer.WriteAsync(facts, CancellationToken.None);
        var input = writer.Input(facts);

        Assert.Equal(["Tóm tắt “Báo cáo”, phần 1/2", "Tóm tắt “Báo cáo”, phần 2/2", "Gộp các phần của “Báo cáo”",
            SummaryWriter.OverviewStep], input.Calls.Select(c => c.Step));
        Assert.Equal(model.Prompts, input.Calls.Select(c => c.Prompt));
        Assert.Equal("**Bản gộp.**", input.Calls[2].Answer);
        Assert.Equal(SummaryWriter.RulesFor(lines), input.Rules);
        Assert.Equal(("Họp", 1, 1, 30, Start, Start.AddSeconds(29), 0), (input.Facts.Title, input.Facts.AgendaItems,
            input.Facts.AgendaConclusions, input.Facts.Lines, input.Facts.From, input.Facts.To, input.Facts.HandOutLines));
        Assert.Equal(facts.Votes, input.Facts.Votes);
        Assert.Equal(["Lộc", "Người nói 1"], input.Facts.Speakers);
        // The vote lines are listed, but no prompt carries them: the system copies them into section III itself.
        Assert.DoesNotContain(input.Calls, c => c.Prompt.Contains("Đồng ý 2 phiếu"));
    }

    [Fact]
    public async Task Without_an_agenda_the_issues_are_the_numbered_items_of_section_two()
    {
        var model = new ScriptedModel(p => p.Contains("MỤC TIÊU:") ? "KẾT LUẬN:\nKhông có."
            : "1. kế hoạch quý tới:\n- Đề nghị tăng ngân sách 10%.\n\n2. Lịch trực Tết :\nChốt trước ngày 20/1.");
        var facts = new MeetingFacts("Họp", [], [], [new TranscriptLine("c:1", Start, "Người nói 1", "Nội dung.")]);

        var draft = await new SummaryWriter(model).WriteAsync(facts, CancellationToken.None);

        // No generic "1. Nội dung thảo luận" over the issues; their trailing colons go and they start with a capital.
        Assert.Equal("1. Kế hoạch quý tới\nĐề nghị tăng ngân sách 10%.\n2. Lịch trực Tết\nChốt trước ngày 20/1.", draft.Discussion);
    }

    [Fact]
    public async Task A_part_with_real_talk_is_not_offered_the_nothing_said_answer_and_a_tacked_on_one_is_dropped()
    {
        var model = new ScriptedModel(p => p.Contains("MỤC TIÊU:") ? "KẾT LUẬN:\nKhông có."
            : $"Trần Văn B trình bày dự thảo kế hoạch năm 2027 gồm ba trọng tâm.\n- Kinh phí 4,8 tỷ đồng.\n\n{SummaryWriter.NoDiscussion}");
        var item = new AgendaFacts(Guid.NewGuid(), "Kế hoạch năm 2027", "Trần Văn B", null, Start, Start.AddMinutes(20));
        var talk = Enumerable.Range(0, 7).Select(i => new TranscriptLine($"c:{i}", Start.AddMinutes(i + 1), "Người nói 1",
            "Dự thảo kế hoạch năm 2027 gồm ba trọng tâm, tổng kinh phí dự kiến là 4,8 tỷ đồng.")).ToList();

        var draft = await new SummaryWriter(model).WriteAsync(new MeetingFacts("Họp", [item], [], talk), CancellationToken.None);

        Assert.DoesNotContain(SummaryWriter.NoDiscussion, model.Prompts[0]);
        Assert.Equal("1. Kế hoạch năm 2027\nTrần Văn B trình bày dự thảo kế hoạch năm 2027 gồm ba trọng tâm. Kinh phí 4,8 tỷ đồng.",
            draft.Discussion);
    }

    [Fact]
    public async Task A_few_words_of_talk_may_still_be_answered_as_nothing_said()
    {
        var model = new ScriptedModel(p => p.Contains("MỤC TIÊU:") ? "KẾT LUẬN:\nKhông có." : SummaryWriter.NoDiscussion);
        var item = new AgendaFacts(Guid.NewGuid(), "Mục ngắn", null, null, Start, Start.AddMinutes(5));
        var draft = await new SummaryWriter(model).WriteAsync(new MeetingFacts("Họp", [item], [],
            [new TranscriptLine("c:1", Start.AddMinutes(1), "Người nói 1", "Xin chào mọi người.")]), CancellationToken.None);

        Assert.Contains(SummaryWriter.NoDiscussion, model.Prompts[0]);
        Assert.Equal($"1. Mục ngắn\n{SummaryWriter.NoDiscussion}", draft.Discussion);
    }

    [Fact]
    public void A_listed_part_is_laid_out_as_one_paragraph()
    {
        var listed = "Tóm tắt nội dung:\n- Gia Khánh đề xuất chia dự án thành 4 phần.\n- Nguyễn Quang Huy nêu vấn đề tìm file;\n"
            + "Nhóm thống nhất các tính năng gồm:\n- đăng nhập\n- phân quyền.\n- ghi âm\n\n2. Hoàng Đức Lộc hỏi về bỏ phiếu";

        Assert.Equal("Gia Khánh đề xuất chia dự án thành 4 phần. Nguyễn Quang Huy nêu vấn đề tìm file. "
            + "Nhóm thống nhất các tính năng gồm: đăng nhập, phân quyền, ghi âm. Hoàng Đức Lộc hỏi về bỏ phiếu.",
            SummaryWriter.Paragraph(listed, keepIssues: false));
    }

    [Fact]
    public void Without_an_agenda_each_issue_keeps_its_heading_over_one_paragraph()
    {
        Assert.Equal("1. Kế hoạch quý tới\nĐề nghị tăng ngân sách 10%. Chốt trước ngày 20/1.\n2. Lịch trực Tết\nAi trực tự đăng ký.",
            SummaryWriter.Paragraph("1. Kế hoạch quý tới\nTóm tắt:\n- Đề nghị tăng ngân sách 10%.\n- Chốt trước ngày 20/1\n2. Lịch trực Tết\nAi trực tự đăng ký.",
                keepIssues: true));
    }

    [Fact]
    public void A_sentence_that_merely_starts_with_tom_tat_is_kept()
    {
        Assert.Equal("Tóm tắt lại, nhóm đồng ý phương án 2.",
            SummaryWriter.Paragraph("Tóm tắt lại, nhóm đồng ý phương án 2.", keepIssues: false));
    }

    [Fact]
    public void Section_two_is_shared_out_in_characters_within_its_limit()
    {
        // Three items with talk: each may write up to the ceiling, far below the section's 12,000 characters.
        var three = new[] { ("Báo cáo", true), ("Kế hoạch", true), ("Ngân sách", true) };
        Assert.Equal(SummaryWriter.PartCeiling, SummaryWriter.PartBudget(three, noAgenda: false));

        // Eight items with talk and two without: the shares, the headings and the "nothing said" lines fit in 12,000.
        var ten = Enumerable.Range(1, 10).Select(i => ($"Nội dung số {i} của chương trình", i <= 8)).ToList();
        var share = SummaryWriter.PartBudget(ten, noAgenda: false);
        var used = 8 * share + ten.Select((p, i) => $"{i + 1}. {p.Item1}\n".Length + (p.Item2 ? 1 : SummaryWriter.NoDiscussion.Length + 1)).Sum();
        Assert.InRange(share, SummaryWriter.PartFloor, SummaryWriter.PartCeiling - 1);
        // Three quarters of what is left, as the model overshoots: a quarter of the section stays free for that.
        Assert.InRange(used, 8000, TrustCabinet.Domain.Summaries.SummaryLimits.Discussion * 4 / 5);

        // Without an agenda the one part holds every issue: more than one item's ceiling, less than one call's token budget.
        Assert.Equal(SummaryWriter.NoAgendaCeiling, SummaryWriter.PartBudget([("Nội dung thảo luận", true)], noAgenda: true));

        // However many items, a part is never told to write next to nothing.
        var many = Enumerable.Range(1, 200).Select(i => ($"Mục {i}", true)).ToList();
        Assert.Equal(SummaryWriter.PartFloor, SummaryWriter.PartBudget(many, noAgenda: false));
    }

    [Fact]
    public async Task Every_call_is_told_its_length_in_characters_even_with_an_administrators_wording()
    {
        var prompts = new PromptSet("QUY TẮC RIÊNG.", "TÓM TẮT RIÊNG.", "GỘP RIÊNG.", "VIẾT RIÊNG.\nMỤC TIÊU:\nKẾT LUẬN:\nNHIỆM VỤ:");
        var model = new RecordingModel(p => p.Contains("VIẾT RIÊNG.") ? "MỤC TIÊU:\nM.\nKẾT LUẬN:\nK.\nNHIỆM VỤ:\nKhông có." :
            "Một đoạn tóm tắt đủ dài để không bị coi là không có thảo luận gì cả trong phần này.");
        var first = new AgendaFacts(Guid.NewGuid(), "Báo cáo", null, null, Start, Start.AddMinutes(10));
        var second = new AgendaFacts(Guid.NewGuid(), "Kế hoạch", null, null, Start.AddMinutes(10), Start.AddMinutes(20));
        var facts = new MeetingFacts("Họp", [first, second], ["Chọn phương án: Đồng ý 3 phiếu. Kết luận: Thông qua."],
        [
            new TranscriptLine("c:1", Start.AddMinutes(1), "Lộc", "Nội dung báo cáo."),
            new TranscriptLine("c:2", Start.AddMinutes(11), "Huy", "Nội dung kế hoạch."),
        ]);

        await new SummaryWriter(model, prompts: prompts).WriteAsync(facts, CancellationToken.None);

        var parts = model.Calls.Where(c => c.User.Contains("TÓM TẮT RIÊNG.")).ToList();
        Assert.Equal(2, parts.Count);
        Assert.All(parts, c => Assert.Contains("Độ dài: TỐI ĐA 2.000 ký tự (khoảng 400 chữ)", c.User));
        var overview = Assert.Single(model.Calls, c => c.User.Contains("VIẾT RIÊNG."));
        Assert.Contains("phần MỤC TIÊU TỐI ĐA 1.500 ký tự", overview.User);
        Assert.Matches(@"KẾT LUẬN và NHIỆM VỤ cộng lại TỐI ĐA 5\.\d{3} ký tự", overview.User);
        Assert.DoesNotContain(model.Calls, c => c.User.Contains("250 chữ") || c.User.Contains("350 chữ"));
    }

    [Fact]
    public async Task Pieces_of_a_long_part_share_its_length_so_kept_unmerged_they_still_fit()
    {
        // Without an agenda, about 15,000 characters of talk: two pieces, then a merge that is cut off (23/12/2026).
        var lines = Enumerable.Range(0, 30).Select(i => new TranscriptLine($"c:{i}", Start.AddMinutes(i), "Lộc",
            $"Ý kiến số {i} " + new string('a', 480))).ToList();
        var facts = new MeetingFacts("Họp", [], [], lines);
        var model = new RecordingModel(p => p.Contains("MỤC TIÊU:") ? "MỤC TIÊU:\nM.\nKẾT LUẬN:\nK.\nNHIỆM VỤ:\nKhông có." :
            "1. Vấn đề\nMột đoạn tóm tắt đủ dài để không bị coi là không có thảo luận gì cả trong phần này.");

        await new SummaryWriter(model).WriteAsync(facts, CancellationToken.None);

        var pieces = model.Calls.Where(c => c.User.Contains("(Đây là phần")).ToList();
        Assert.Equal(2, pieces.Count);
        Assert.All(pieces, c => Assert.Contains($"TỐI ĐA {SummaryWriter.NoAgendaCeiling / 2:#,0} ký tự".Replace(',', '.'), c.User));
        var merge = Assert.Single(model.Calls, c => c.User.Contains("CÁC ĐOẠN TÓM TẮT"));
        Assert.Contains($"TỐI ĐA {SummaryWriter.NoAgendaCeiling:#,0} ký tự".Replace(',', '.'), merge.User);
    }
}
