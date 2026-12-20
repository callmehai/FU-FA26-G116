using TrustCabinet.Application.Summaries;

namespace TrustCabinet.Web.Tests.Summaries;

/// <summary>Tasks in a draft are kept to what the record can carry (scored on twelve real meetings, 30/11/2026).</summary>
public sealed class TaskGroundingTests
{
    private static readonly DateTimeOffset At = new(2026, 11, 30, 2, 0, 0, TimeSpan.Zero);

    private static MeetingFacts Facts(params (string Speaker, string Text)[] lines)
        => new("Họp tiến độ", [], [], [.. lines.Select((l, i) => new TranscriptLine($"c:{i}", At.AddMinutes(i), l.Speaker, l.Text))]);

    [Fact]
    public void A_record_where_nobody_is_given_work_has_no_tasks()
    {
        var facts = Facts(("Gia Khánh", "Giao diện đăng nhập trình bày như sau."), ("Hoàng Đức Lộc", "Tính năng này đã có."));
        Assert.Equal("Không có.", TaskGrounding.Apply("- Hoàn thiện giao diện — Gia Khánh\n- Demo luồng — Hoàng Đức Lộc", facts));
    }

    [Fact]
    public void Tasks_handed_out_are_kept_and_written_once()
    {
        var facts = Facts(("Hoàng Đức Lộc", "Khánh phụ trách sửa tài liệu trước thứ Sáu nhé."), ("Gia Khánh", "Ok."));
        Assert.Equal("- Sửa tài liệu — Gia Khánh — trước thứ Sáu",
            TaskGrounding.Apply("- Sửa tài liệu — Gia Khánh — trước thứ Sáu\n- Sửa tài liệu — Gia Khánh — trước thứ Sáu", facts));
    }

    [Fact]
    public void A_task_is_kept_only_when_an_assignment_names_its_owner()
    {
        var facts = Facts(("Hoàng Đức Lộc", "Phần kịch bản giao cho Khánh."), ("Gia Khánh", "Ok."), ("Nguyễn Quang Huy", "Giao diện ổn."));
        Assert.Equal("- Viết kịch bản — Gia Khánh",
            TaskGrounding.Apply("- Viết kịch bản — Gia Khánh\n- Demo giao diện — Nguyễn Quang Huy\n- Viết báo cáo — Đức H M\n- Tổng hợp ý kiến", facts));
    }

    [Fact]
    public void Speech_acts_and_owners_nobody_is_are_not_tasks()
    {
        var facts = Facts(("Hoàng Đức Lộc", "Phần luồng họp giao cho Khánh trình bày, Khánh phụ trách luồng."), ("Gia Khánh", "Ok."));
        Assert.Equal("Không có.", TaskGrounding.Apply(
            "- Giao trách nhiệm trình bày luồng họp — Gia Khánh — Không có.\n- Đề xuất luồng họp — Gia Khánh\n- Trình bày luồng họp — Không có.\n- Tóm tắt luồng họp — Thư ký", facts));
    }

    [Fact]
    public void Taking_work_on_counts_as_an_assignment()
    {
        var facts = Facts(("Hoàng Đức Lộc", "Ai sửa lỗi đăng nhập?"), ("Nguyễn Quang Huy", "Để em làm cho."));
        Assert.Equal("- Sửa lỗi đăng nhập — Nguyễn Quang Huy", TaskGrounding.Apply("- Sửa lỗi đăng nhập — Nguyễn Quang Huy", facts));
    }

    [Fact]
    public void Calling_a_name_with_a_deadline_hands_work_out()
    {
        var facts = Facts(("Hoàng Đức Thịnh", "Sơn khảo sát lại dung lượng lưu trữ, báo cáo tôi trước thứ Hai ngày 21."),
            ("Đinh Văn Sơn", "Vâng."), ("Lý Thị Hồng", "Hạn chế dùng ổ cứng cũ thì tốt."));
        Assert.Equal("- Khảo sát dung lượng lưu trữ — Đinh Văn Sơn — trước thứ Hai ngày 21",
            TaskGrounding.Apply("- Khảo sát dung lượng lưu trữ — Đinh Văn Sơn — trước thứ Hai ngày 21\n- Hạn chế dùng ổ cứng cũ — Lý Thị Hồng", facts));
        Assert.Equal(["Hoàng Đức Thịnh: Sơn khảo sát lại dung lượng lưu trữ, báo cáo tôi trước thứ Hai ngày 21."], TaskGrounding.HandOutLines(facts));
    }

    [Fact]
    public void Saying_the_line_does_not_make_its_speaker_the_owner()
    {
        var facts = Facts(("Mai Xuân Trường", "Thầy Phước chốt danh sách hội đồng chấm, gửi tôi trước ngày 22."),
            ("Nguyễn Quang Huy", "Quản trị viên phụ trách quản lý tài khoản và vai trò."));
        Assert.Equal("- Chốt danh sách hội đồng chấm — Đặng Hữu Phước — trước ngày 22", TaskGrounding.Apply(
            "- Chốt danh sách hội đồng chấm — Mai Xuân Trường — trước ngày 22\n- Quản lý tài khoản vai trò — Nguyễn Quang Huy",
            facts with { Agenda = [new AgendaFacts(Guid.NewGuid(), "Hội đồng", "Đặng Hữu Phước", null, null, null)] }));
    }

    [Fact]
    public void A_deadline_without_a_name_of_the_meeting_hands_nothing_out()
    {
        var facts = Facts(("Hoàng Đức Thịnh", "Hồ sơ phải gửi sở trước ngày 15."), ("Đinh Văn Sơn", "Vâng."));
        Assert.Empty(TaskGrounding.HandOutLines(facts));
        Assert.Equal("Không có.", TaskGrounding.Apply("- Gửi hồ sơ sở — Đinh Văn Sơn — trước ngày 15", facts));
    }

    [Fact]
    public void Conclusions_come_from_the_recorded_ones_only()
    {
        const string written = "- Quản lý tài liệu: Tài liệu chỉ nhận PDF và Word.";
        Assert.Equal("Không có.", TaskGrounding.Conclusions(written, Facts(("Hoàng Đức Lộc", "Tài liệu chỉ nhận PDF và Word."))));
        Assert.Equal("Không có.", TaskGrounding.Conclusions(written, Facts(("Hoàng Đức Lộc", "Vậy chốt là chỉ nhận PDF và Word."))));
        var voted = new MeetingFacts("Họp", [], ["Họp tiếp: Đồng ý 4 phiếu. Kết luận: Thông qua."], []);
        Assert.Equal(written, TaskGrounding.Conclusions(written, voted));
        // The Chair's recorded conclusions are copied, whatever the model wrote.
        var withAgenda = new MeetingFacts("Họp", [new AgendaFacts(Guid.NewGuid(), "Tài liệu", null, "Chỉ nhận PDF và Word", null, null),
            new AgendaFacts(Guid.NewGuid(), "Khác", null, null, null, null)], [], []);
        Assert.Equal("- Tài liệu: Chỉ nhận PDF và Word.", TaskGrounding.Conclusions("Không có.", withAgenda));
    }

    // The Chair of 19/12/2026 gave four people their work as "<name> sẽ …", with no cue and no deadline.
    [Fact]
    public void Calling_a_name_with_se_hands_work_out()
    {
        var facts = Facts(
            ("Hoàng Đức Lộc", "Đầu tiên là Huy sẽ dọn sạch dữ liệu mẫu cho cuộc họp. Khánh thì sẽ sửa khoảng cách bảng tài liệu."),
            ("Trần Việt Hải", "Mình sẽ bật mic để ghi âm trực tiếp."),
            ("Trường Huy", "Mình không kẹt gì nhé Lộc."),
            ("Gia Khánh", "Mình nhận hết rồi nha."));
        Assert.Equal(
            ["Hoàng Đức Lộc: Đầu tiên là Huy sẽ dọn sạch dữ liệu mẫu cho cuộc họp.", "Hoàng Đức Lộc: Khánh thì sẽ sửa khoảng cách bảng tài liệu."],
            TaskGrounding.HandOutLines(facts));
        Assert.Equal("- Dọn sạch dữ liệu mẫu — Trường Huy\n- Sửa khoảng cách bảng tài liệu — Gia Khánh",
            TaskGrounding.Apply("- Dọn sạch dữ liệu mẫu — Trường Huy\n- Sửa khoảng cách bảng tài liệu — Gia Khánh\n- Bật mic ghi âm — Trần Việt Hải", facts));
    }

    [Fact]
    public void A_given_name_that_is_a_pronoun_does_not_hand_work_out_with_se()
    {
        var facts = Facts(("Nguyễn Văn Anh", "Báo cáo đã gửi."), ("Hoàng Đức Lộc", "Anh sẽ xem lại sau."));
        Assert.Empty(TaskGrounding.HandOutLines(facts));
    }

    [Fact]
    public void Passing_the_floor_to_the_next_presenter_hands_no_work_out()
    {
        var facts = Facts(
            ("Hoàng Đức Lộc", "Phần tiếp theo là phần thiết kế hệ thống của bạn Huy phụ trách."),
            ("Nguyễn Quang Huy", "Em xin trình bày về thiết kế hệ thống."),
            ("Trần Việt Hải", "Tiếp theo sẽ đến phần của bạn Lộc về các luồng trong hệ thống."));
        Assert.Empty(TaskGrounding.HandOutLines(facts));
        Assert.Equal("Không có.", TaskGrounding.Apply("- Thiết kế hệ thống — Nguyễn Quang Huy", facts));
    }

    [Fact]
    public void Passing_the_floor_with_a_deadline_still_hands_work_out()
    {
        var facts = Facts(("Hoàng Đức Lộc", "Phần tiếp theo là kịch bản demo, Khánh phụ trách, nộp trước thứ Sáu."), ("Gia Khánh", "Ok."));
        Assert.Equal("- Viết kịch bản demo — Gia Khánh — trước thứ Sáu",
            TaskGrounding.Apply("- Viết kịch bản demo — Gia Khánh — trước thứ Sáu", facts));
    }

    [Fact]
    public void None_stays_none()
        => Assert.Equal("Không có.", TaskGrounding.Apply("Không có.", Facts(("A", "nhờ làm"))));
}
