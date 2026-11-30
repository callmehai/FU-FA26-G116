using TrustCabinet.Application.Summaries;

namespace TrustCabinet.Web.Tests.Summaries;

/// <summary>Tasks in a draft are kept to what the record can carry (scored on twelve real meetings, 30/11/2026).</summary>
public sealed class TaskGroundingTests
{
    private static readonly DateTimeOffset At = new(2026, 11, 30, 2, 0, 0, TimeSpan.Zero);

    private static MeetingFacts Facts(params (string Speaker, string Text)[] lines)
        => new("Họp tiến độ", [], [], [], [.. lines.Select((l, i) => new TranscriptLine($"c:{i}", At.AddMinutes(i), l.Speaker, l.Text))]);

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
    public void Conclusions_come_from_the_recorded_ones_only()
    {
        const string written = "- Quản lý tài liệu: Tài liệu chỉ nhận PDF và Word.";
        Assert.Equal("Không có.", TaskGrounding.Conclusions(written, Facts(("Hoàng Đức Lộc", "Tài liệu chỉ nhận PDF và Word."))));
        Assert.Equal("Không có.", TaskGrounding.Conclusions(written, Facts(("Hoàng Đức Lộc", "Vậy chốt là chỉ nhận PDF và Word."))));
        var voted = new MeetingFacts("Họp", [], ["Họp tiếp: Đồng ý 4 phiếu. Kết luận: Thông qua."], [], []);
        Assert.Equal(written, TaskGrounding.Conclusions(written, voted));
        // The Chair's recorded conclusions are copied, whatever the model wrote.
        var withAgenda = new MeetingFacts("Họp", [new AgendaFacts(Guid.NewGuid(), "Tài liệu", null, "Chỉ nhận PDF và Word", null, null),
            new AgendaFacts(Guid.NewGuid(), "Khác", null, null, null, null)], [], [], []);
        Assert.Equal("- Tài liệu: Chỉ nhận PDF và Word.", TaskGrounding.Conclusions("Không có.", withAgenda));
    }

    [Fact]
    public void None_stays_none()
        => Assert.Equal("Không có.", TaskGrounding.Apply("Không có.", Facts(("A", "nhờ làm"))));
}
