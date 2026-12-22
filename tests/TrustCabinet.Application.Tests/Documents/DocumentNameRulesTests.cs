using TrustCabinet.Domain.Documents;

namespace TrustCabinet.Application.Tests.Documents;

/// <summary>A new file or folder whose name a sibling already has is numbered "(1)", "(2)"… (Lộc 22/12/2026).</summary>
public sealed class DocumentNameRulesTests
{
    private static string File(string name, params string[] siblings) => DocumentNameRules.UniqueFileNames([name], siblings)[0];

    [Theory]
    [InlineData("bao-cao.pdf", "bao-cao.pdf")]                  // free: unchanged
    [InlineData("bao-cao.pdf", "bao-cao (1).pdf", "bao-cao.pdf")]
    [InlineData("bao-cao.pdf", "bao-cao (2).pdf", "bao-cao.pdf", "bao-cao (1).pdf")]
    [InlineData("bao-cao.pdf", "bao-cao (1).pdf", "bao-cao.pdf", "bao-cao (2).pdf")]   // the smallest free number
    [InlineData("bao-cao (1).pdf", "bao-cao (1) (1).pdf", "bao-cao (1).pdf", "bao-cao.pdf")] // a number is not read back
    [InlineData("a.tar.gz", "a.tar (1).gz", "a.tar.gz")]          // only the last extension
    [InlineData("Báo cáo.PDF", "Báo cáo (1).PDF", "báo cáo.pdf")] // case is ignored, the new name's own case kept
    [InlineData("README", "README (1)", "readme")]               // no extension
    [InlineData(".pdf", "(1).pdf", ".pdf")]                       // nothing before the extension
    public void A_taken_file_name_gets_the_smallest_free_number_before_its_extension(string name, string expected,
        params string[] siblings)
        => Assert.Equal(expected, File(name, siblings));

    [Fact]
    public void Names_match_whatever_the_Unicode_composition()
    {
        // macOS sends file names decomposed: "Họp" as H, o, combining dot below, p.
        var decomposed = "Họp.pdf".Normalize(System.Text.NormalizationForm.FormD);

        Assert.Equal("Họp (1).pdf", File("Họp.pdf", decomposed));
    }

    [Fact]
    public void Files_of_one_upload_are_numbered_against_each_other_too()
        => Assert.Equal(["a.pdf", "a (1).pdf", "b.docx", "A (2).PDF"],
            DocumentNameRules.UniqueFileNames(["a.pdf", "a.pdf", "b.docx", "A.PDF"], []));

    [Fact]
    public void A_file_name_at_the_limit_loses_the_end_of_its_stem_not_its_extension()
    {
        var name = new string('x', DocumentFileRules.MaxFileNameLength - 4) + ".pdf";

        var unique = File(name, name);

        Assert.Equal(DocumentFileRules.MaxFileNameLength, unique.Length);
        Assert.EndsWith("x (1).pdf", unique);
    }

    [Fact]
    public void A_cut_never_splits_a_surrogate_pair()
    {
        // 255 characters; 247 of room before " (1).pdf", so the cut falls between the two halves of the 124th emoji.
        var name = string.Concat(Enumerable.Repeat("😀", 124)) + new string('y', 3) + ".pdf";

        var unique = File(name, name);

        Assert.True(unique.Length <= DocumentFileRules.MaxFileNameLength);
        Assert.False(char.IsHighSurrogate(unique[unique.IndexOf(" (1)", StringComparison.Ordinal) - 1]));
    }

    [Theory]
    [InlineData("Họp tháng 12", "Họp tháng 12")]
    [InlineData("Họp tháng 12", "Họp tháng 12 (1)", "họp tháng 12")]
    [InlineData("Họp 12.2026", "Họp 12.2026 (1)", "Họp 12.2026")]   // a folder has no extension
    public void A_taken_folder_name_gets_the_number_at_its_end(string name, string expected, params string[] siblings)
        => Assert.Equal(expected, DocumentNameRules.UniqueFolderName(name, siblings));

    [Fact]
    public void A_folder_name_at_the_limit_stays_within_it()
    {
        var name = new string('z', DocumentFileRules.MaxFolderNameLength);

        var unique = DocumentNameRules.UniqueFolderName(name, [name]);

        Assert.Equal(DocumentFileRules.MaxFolderNameLength, unique.Length);
        Assert.EndsWith("z (1)", unique);
    }
}
