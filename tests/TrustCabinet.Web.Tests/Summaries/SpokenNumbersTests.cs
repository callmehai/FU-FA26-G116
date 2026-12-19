using TrustCabinet.Application.Summaries;

namespace TrustCabinet.Web.Tests.Summaries;

/// <summary>SCRUM-36 — numbers read aloud in a transcript are written as digits before the model sees them.</summary>
public sealed class SpokenNumbersTests
{
    [Theory]
    [InlineData("mười tám trên hai mươi nhiệm vụ", "18 trên 20 nhiệm vụ")]
    [InlineData("đạt chín mươi phần trăm kế hoạch", "đạt 90% kế hoạch")]
    [InlineData("một phẩy hai tỷ đồng", "1,2 tỷ đồng")]
    [InlineData("bốn mươi lăm triệu đồng", "45 triệu đồng")]
    [InlineData("quý một năm hai không hai bảy", "quý 1 năm 2027")]
    [InlineData("một trăm lẻ năm người", "105 người")]
    [InlineData("hai máy quét", "2 máy quét")]
    [InlineData("ba năm hai tháng", "ba năm 2 tháng")]
    [InlineData("năm mươi người", "50 người")]
    [InlineData("từ tháng tư", "từ tháng 4")]
    [InlineData("chốt danh sách trực trước ngày hai mươi tháng một.", "chốt danh sách trực trước ngày 20 tháng 1.")]
    public void Numbers_read_aloud_become_digits(string spoken, string written)
        => Assert.Equal(written, SpokenNumbers.Normalise(spoken));

    [Theory]
    [InlineData("một số ý kiến")]
    [InlineData("năm nay")]
    [InlineData("thứ tư")]
    [InlineData("Kính thưa các đồng chí")]
    public void Words_that_are_not_surely_a_number_stay(string text)
        => Assert.Equal(text, SpokenNumbers.Normalise(text));

    // The room recording of 19/12/2026: these were added up ("ngày 5", "ngày 4", "mã lỗi 8") and the draft wrote 5/12.
    [Theory]
    [InlineData("trên sân khấu ngày hai, ba.", "trên sân khấu ngày 23.")]
    [InlineData("ngày hai ba tháng mười hai", "ngày 23 tháng 12")]
    [InlineData("và ngày hai hai là Khánh sẽ đi in ấn", "và ngày 22 là Khánh sẽ đi in ấn")]
    [InlineData("trả về đúng mã lỗi bốn linh bốn theo đúng quy chuẩn", "trả về đúng mã lỗi 404 theo đúng quy chuẩn")]
    [InlineData("cập nhật câu thông báo lỗi bốn không bốn", "cập nhật câu thông báo lỗi 404")]
    [InlineData("chờ khoảng hai lăm phút", "chờ khoảng 25 phút")]
    [InlineData("hạn ngày ba mốt", "hạn ngày 31")]
    public void Digits_side_by_side_are_not_added_up(string spoken, string written)
        => Assert.Equal(written, SpokenNumbers.Normalise(spoken));

    [Theory]
    [InlineData("bộ bài trình chiếu hai, hai trang")]
    [InlineData("cần thêm hai ba người")]
    [InlineData("mất bảy tám phút")]
    [InlineData("ngày ba hai")]
    public void Digits_that_are_a_range_stay_words(string text)
        => Assert.Equal(text, SpokenNumbers.Normalise(text));

    [Fact]
    public void Punctuation_around_a_number_is_kept()
        => Assert.Equal("trước ngày 15 tháng 11.", SpokenNumbers.Normalise("trước ngày mười lăm tháng mười một."));
}
