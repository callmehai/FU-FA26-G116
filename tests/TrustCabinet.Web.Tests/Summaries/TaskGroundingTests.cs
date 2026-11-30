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
    public void An_owner_nobody_in_the_record_is_called_is_dropped_and_the_task_kept()
    {
        var facts = Facts(("Hoàng Đức Lộc", "Việc này nhờ Khánh làm."));
        Assert.Equal("- Viết kịch bản — trước thứ Hai", TaskGrounding.Apply("- Viết kịch bản — Đức H M — trước thứ Hai", facts));
        Assert.Equal("- Viết kịch bản — Khánh", TaskGrounding.Apply("- Viết kịch bản — Khánh", facts));
    }

    [Fact]
    public void Conclusions_need_a_recorded_conclusion_or_a_decision_said()
    {
        const string written = "- Quản lý tài liệu: Tài liệu chỉ nhận PDF và Word.";
        Assert.Equal("Không có.", TaskGrounding.Conclusions(written, Facts(("Hoàng Đức Lộc", "Tài liệu chỉ nhận PDF và Word."))));
        Assert.Equal(written, TaskGrounding.Conclusions(written, Facts(("Hoàng Đức Lộc", "Vậy chốt là chỉ nhận PDF và Word."))));
        var withAgenda = new MeetingFacts("Họp", [new AgendaFacts(Guid.NewGuid(), "Tài liệu", null, "Chỉ nhận PDF và Word.", null, null)], [], [], []);
        Assert.Equal(written, TaskGrounding.Conclusions(written, withAgenda));
    }

    [Fact]
    public void None_stays_none()
        => Assert.Equal("Không có.", TaskGrounding.Apply("Không có.", Facts(("A", "nhờ làm"))));
}
