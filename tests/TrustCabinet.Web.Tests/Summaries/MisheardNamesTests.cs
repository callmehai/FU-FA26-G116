using TrustCabinet.Application.Summaries;

namespace TrustCabinet.Web.Tests.Summaries;

/// <summary>ADR-0114 — product names the speech model writes as Vietnamese syllables are spelled right before the draft.</summary>
public sealed class MisheardNamesTests
{
    [Theory]
    [InlineData("hệ thống Chất Kinet giải quyết", "hệ thống TrustCabinet giải quyết")]
    [InlineData("đây là trớt ebinet", "đây là TrustCabinet")]
    [InlineData("tại công ty trước shop", "tại công ty TrustSoft")]
    [InlineData("phần mềm EKBS trên thị trường", "phần mềm eCabinet trên thị trường")]
    [InlineData("BK Evnet thì đắt", "BKAV eCabinet thì đắt")]
    [InlineData("dùng FPCO web API", "dùng ASP.NET Core web API")]
    [InlineData("frontend GET 19 với ty script", "frontend React 19 với TypeScript")]
    [InlineData("chạy gith action khi mở pulli web", "chạy GitHub Actions khi mở pull request")]
    [InlineData("test bằng X unit oxy", "test bằng xUnit")]
    [InlineData("cơ sở dữ liệu POS rebit, progest 17", "cơ sở dữ liệu PostgreSQL, PostgreSQL 17")]
    [InlineData("gọi qua like kit, cache bằng revie", "gọi qua LiveKit, cache bằng Redis")]
    [InlineData("ticket trên gra của nhóm", "ticket trên Jira của nhóm")]
    public void Misheard_names_are_spelled_right(string heard, string written)
        => Assert.Equal(written, MisheardNames.Fix(heard));

    [Theory]
    [InlineData("review lại tài liệu trước khi họp")]
    [InlineData("chất lượng bản ghi tốt")]
    [InlineData("đi Grab tới công ty")]
    [InlineData("BK là trường cũ của tôi")]
    public void Ordinary_words_are_left_alone(string text)
        => Assert.Equal(text, MisheardNames.Fix(text));
}
