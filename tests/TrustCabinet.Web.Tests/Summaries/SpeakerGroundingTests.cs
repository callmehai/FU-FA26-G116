using TrustCabinet.Application.Summaries;

namespace TrustCabinet.Web.Tests.Summaries;

/// <summary>Points of a part summary go back to who said them (scored on twelve real meetings, 30/11/2026).</summary>
public sealed class SpeakerGroundingTests
{
    private static readonly DateTimeOffset At = new(2026, 11, 30, 2, 0, 0, TimeSpan.Zero);

    private static List<TranscriptLine> Lines(params (string Speaker, string Text)[] lines)
        => [.. lines.Select((l, i) => new TranscriptLine($"c:{i}", At.AddMinutes(i), l.Speaker, l.Text))];

    [Fact]
    public void A_point_given_to_the_wrong_speaker_goes_back_to_who_said_it()
    {
        var lines = Lines(("Nguyễn Quang Hưng", "Các em nên chia nhóm làm hai, một nhóm test một nhóm hoàn thiện báo cáo."),
            ("Hoàng Đức Lộc", "Vâng ạ."), ("Người nói 1", "Em tải file mô hình về máy rồi."), ("Người nói 12", "Ok."));
        Assert.Equal("Nguyễn Quang Hưng đề xuất chia nhóm làm hai để test và hoàn thiện báo cáo. Hoàng Đức Lộc đồng ý.",
            SpeakerGrounding.Apply("Hoàng Đức Lộc đề xuất chia nhóm làm hai để test và hoàn thiện báo cáo. Hoàng Đức Lộc đồng ý.", lines));
        Assert.Equal("Người nói 1 đã tải file mô hình về máy.",
            SpeakerGrounding.Apply("Người nói 12 đã tải file mô hình về máy.", lines));
    }

    [Fact]
    public void Right_speakers_presentations_and_several_names_are_left_alone()
    {
        var lines = Lines(("Gia Khánh", "Luồng duyệt cuộc họp gồm ba bước kiểm tra."), ("Trần Việt Hải", "Luồng duyệt cuộc họp cần thêm bước kiểm tra."));
        const string summary = "Gia Khánh trình bày luồng duyệt cuộc họp gồm ba bước kiểm tra.\nTrần Việt Hải đề nghị thêm bước kiểm tra cho luồng duyệt. Gia Khánh và Trần Việt Hải thống nhất luồng duyệt ba bước kiểm tra.";
        Assert.Equal(summary, SpeakerGrounding.Apply(summary, lines));
    }
}
