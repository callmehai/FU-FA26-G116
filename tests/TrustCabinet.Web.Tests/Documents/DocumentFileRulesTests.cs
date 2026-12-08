using TrustCabinet.Domain.Documents;
using TrustCabinet.Domain.Entities;
using TrustCabinet.Infrastructure.Documents;

namespace TrustCabinet.Web.Tests.Documents;

public sealed class DocumentFileRulesTests
{
    /// <summary>The rules with the page counter run in this process: these PDFs are the test's own, not hostile.</summary>
    private static Task<DocumentUploadOutcome> Validate(IReadOnlyList<DocumentUploadCandidate> candidates)
        => DocumentFileRules.ValidateAsync(candidates,
            (stream, ct) => DocumentFileRules.CountPdfPagesAsync(stream, new PdfPigInspector(), ct), default);

    private static Task<string?> Detect(byte[] bytes) => DocumentFileRules.DetectContentTypeAsync(new MemoryStream(bytes), default);

    [Fact]
    public async Task Pdf_and_docx_are_recognised_by_their_bytes()
    {
        Assert.Equal(DocumentFileRules.PdfContentType, await Detect(SampleFiles.Pdf()));
        Assert.Equal(DocumentFileRules.DocxContentType, await Detect(SampleFiles.Docx()));
    }

    [Fact]
    public async Task Xlsx_is_recognised_by_its_bytes_but_not_its_macro_enabled_or_template_kin()
    {
        // SCRUM-285 (review council 03/12/2026): Excel workbooks join PDF and DOCX.
        Assert.Equal(DocumentFileRules.XlsxContentType, await Detect(SampleFiles.Xlsx()));
        Assert.Equal(DocumentFileRules.XlsxContentType, await Detect(SampleFiles.Xlsx(byExtension: true)));
        Assert.Null(await Detect(SampleFiles.Xlsx("application/vnd.ms-excel.sheet.macroEnabled.main+xml")));
        Assert.Null(await Detect(SampleFiles.Xlsx("application/vnd.openxmlformats-officedocument.spreadsheetml.template.main+xml")));
        Assert.Null(await Detect(SampleFiles.Xlsx("application/vnd.ms-excel.sheet.binary.macroEnabled.main")));
    }

    [Theory]
    [InlineData("Số liệu.xlsx", true, true)]
    [InlineData("SO-LIEU.XLSX", true, true)]     // the extension check ignores case
    [InlineData("so-lieu.docx", true, false)]    // XLSX bytes named .docx
    [InlineData("so-lieu.xls", true, false)]     // the old binary format is not taken
    [InlineData("so-lieu.xlsm", true, false)]
    [InlineData("du-thao.xlsx", false, false)]   // DOCX bytes named .xlsx
    public async Task An_xlsx_name_must_agree_with_xlsx_bytes(string name, bool xlsxBytes, bool accepted)
    {
        var bytes = xlsxBytes ? SampleFiles.Xlsx() : SampleFiles.Docx();
        var result = await Validate([new(name, bytes.Length, () => new MemoryStream(bytes))]);
        Assert.Equal(accepted ? DocumentUploadFailure.None : DocumentUploadFailure.Invalid, result.Failure);
        if (!accepted) return;
        var file = Assert.Single(result.Files!);
        Assert.Equal(DocumentFileRules.XlsxContentType, file.ContentType);
        Assert.Null(file.PageCount);
    }

    [Fact]
    public async Task A_pdf_that_opens_with_a_line_break_is_still_a_pdf()
    {
        // Hải 20/11/2026: CVs from an online builder start "\n%PDF-1.7"; Acrobat, pdf.js and PdfPig open them.
        foreach (var prefix in new[] { "\n"u8.ToArray(), "\r\n"u8.ToArray(), "  \t\n"u8.ToArray() })
        {
            byte[] bytes = [.. prefix, .. SampleFiles.Pdf()];
            Assert.Equal(DocumentFileRules.PdfContentType, await Detect(bytes));
            Assert.Equal(1, await Pages(bytes));
        }
        // Only whitespace, and not too much of it: anything else in front still fails.
        Assert.Null(await Detect([.. "x\n"u8.ToArray(), .. SampleFiles.Pdf()]));
        Assert.Null(await Detect([.. Enumerable.Repeat((byte)'\n', 65), .. SampleFiles.Pdf()]));
    }

    [Fact]
    public async Task Docx_follows_the_package_rules_not_just_what_word_writes()
    {
        // BOM-prefixed parts with the main type declared per extension: System.IO.Packaging output.
        Assert.Equal(DocumentFileRules.DocxContentType, await Detect(SampleFiles.Docx(byExtension: true)));
        // The main part is whatever _rels/.rels names.
        Assert.Equal(DocumentFileRules.DocxContentType, await Detect(SampleFiles.Docx(mainPart: "word/document2.xml")));
        // Word's "Strict Open XML Document" names it with the ISO 29500 Strict relationship type.
        Assert.Equal(DocumentFileRules.DocxContentType, await Detect(SampleFiles.Docx(strict: true)));
        Assert.Null(await Detect(SampleFiles.Docx(withRelationship: false)));
        Assert.Null(await Detect(SampleFiles.Docx("application/vnd.ms-word.document.macroEnabled.main+xml", byExtension: true)));
        // An Override for the main part wins over the extension's Default.
        Assert.Null(await Detect(SampleFiles.Docx("application/vnd.ms-word.document.macroEnabled.main+xml",
            extraTypes: $"<Default Extension=\"xml\" ContentType=\"{SampleFiles.DocxMain}\"/>")));
    }

    [Fact]
    public async Task Everything_else_is_rejected()
    {
        Assert.Null(await Detect(SampleFiles.Png()));
        // The header must open the file: otherwise an HTML page with "%PDF-" in a comment passes.
        Assert.Null(await Detect([.. new byte[1], .. SampleFiles.Pdf()]));
        Assert.Null(await Detect("<html><script>alert(1)</script><!-- %PDF-1.4 -->"u8.ToArray()));
        // A DOCM that merely mentions the DOCX type somewhere else in [Content_Types].xml.
        Assert.Null(await Detect(SampleFiles.Docx("application/vnd.ms-word.document.macroEnabled.main+xml",
            extraTypes: $"<!-- {SampleFiles.DocxMain} --><Override PartName=\"/x.xml\" ContentType=\"{SampleFiles.DocxMain}\"/>")));
        // ZipArchive loads the whole central directory: one too large to inspect cheaply is refused.
        Assert.Null(await Detect(SampleFiles.Docx(padding: 5001)));
        Assert.Equal(DocumentFileRules.DocxContentType, await Detect(SampleFiles.Docx(padding: 100)));
        Assert.Null(await Detect(SampleFiles.Docx("application/vnd.ms-word.document.macroEnabled.main+xml")));
        Assert.Null(await Detect(SampleFiles.Docx("application/vnd.openxmlformats-officedocument.wordprocessingml.template.main+xml")));
        Assert.Null(await Detect(SampleFiles.Docx(withDocument: false)));
        Assert.Null(await Detect([0x50, 0x4B, 0x03, 0x04, 1, 2, 3, 4, 5]));   // zip header, no zip
        Assert.Null(await Detect([]));
    }

    /// <summary>A real PDF that says it is <paramref name="length"/> bytes long: the limits read the declared size.</summary>
    private static DocumentUploadCandidate Sized(string name, long length)
        => new(name, length, () => new MemoryStream(SampleFiles.Pdf()));

    [Fact]
    public async Task Ten_files_of_10_MB_are_the_most_one_upload_takes()
    {
        // UC-36a, UC-39, NFR, UC-36b (meeting decision 19/11/2026): 10 MB a file, 10 files and 100 MB an upload.
        Assert.Equal(10L * 1024 * 1024, DocumentFileRules.MaxFileBytes);
        Assert.Equal(10, DocumentFileRules.MaxFiles);
        Assert.Equal(100L * 1024 * 1024, DocumentFileRules.MaxTotalBytes);

        var full = Enumerable.Range(0, 10).Select(i => Sized($"{i}.pdf", DocumentFileRules.MaxFileBytes)).ToArray();
        Assert.Equal(DocumentUploadFailure.None, (await Validate(full)).Failure);

        var oneTooBig = await Validate([Sized("lon.pdf", DocumentFileRules.MaxFileBytes + 1)]);
        Assert.Equal(DocumentUploadFailure.Invalid, oneTooBig.Failure);
        Assert.Equal(["lon.pdf: tệp lớn hơn 10 MB."], oneTooBig.Errors!["files[0]"]);

        var eleven = Enumerable.Range(0, 11).Select(i => Sized($"{i}.pdf", 1024)).ToArray();
        Assert.Equal(DocumentUploadFailure.TooMany, (await Validate(eleven)).Failure);
        Assert.Equal(DocumentUploadFailure.TooMany,
            (await Validate([Sized("a.pdf", DocumentFileRules.MaxTotalBytes), Sized("b.pdf", 1)])).Failure);
    }

    [Theory]
    [InlineData("C:\\Users\\me\\Báo cáo.pdf", "Báo cáo.pdf")]
    [InlineData("  thư mục/tờ trình.docx ", "tờ trình.docx")]
    [InlineData("", null)]
    [InlineData("a/", null)]
    [InlineData("tab\there.pdf", null)]
    [InlineData("Bao cao‮xcod.pdf", null)]   // right-to-left override: would show as "Bao caofdp.docx"
    [InlineData("a​b.pdf", null)]            // zero-width space
    public void File_names_keep_only_the_last_segment(string input, string? expected)
        => Assert.Equal(expected, DocumentFileRules.NormalizeFileName(input));

    [Fact]
    public void A_256_character_file_name_is_too_long()
    {
        Assert.NotNull(DocumentFileRules.NormalizeFileName(new string('a', 251) + ".pdf"));
        Assert.Null(DocumentFileRules.NormalizeFileName(new string('a', 252) + ".pdf"));
    }

    [Fact]
    public void Folder_date_is_the_planned_start_in_vietnam_time()
    {
        var meeting = new Meeting { Title = "Họp", PlannedStartTime = new DateTimeOffset(2026, 10, 23, 17, 0, 0, TimeSpan.Zero) };
        Assert.Equal("Họp – 24/10/2026", DocumentFileRules.UploadFolderName(meeting));
        meeting.PlannedStartTime = new DateTimeOffset(2026, 10, 23, 16, 59, 0, TimeSpan.Zero);
        Assert.Equal("Họp – 23/10/2026", DocumentFileRules.UploadFolderName(meeting));
    }

    [Theory]
    [InlineData("poly.html", true)]     // real PDF bytes under a name that would download as HTML
    [InlineData("x.pdf.exe", true)]
    [InlineData("..", true)]
    [InlineData("du-thao.pdf", false)]  // DOCX bytes named .pdf
    [InlineData("BAO-CAO.PDF", true)]   // the extension check ignores case: this one passes
    public async Task The_name_must_be_pdf_or_docx_and_agree_with_the_bytes(string name, bool pdfBytes)
    {
        var bytes = pdfBytes ? SampleFiles.Pdf() : SampleFiles.Docx();
        var result = await Validate([new(name, bytes.Length, () => new MemoryStream(bytes))]);
        Assert.Equal(name == "BAO-CAO.PDF" ? DocumentUploadFailure.None : DocumentUploadFailure.Invalid, result.Failure);
    }

    [Fact]
    public async Task Total_size_over_100_MB_is_checked_before_any_file_is_read()
    {
        Stream Unread() => throw new InvalidOperationException("Must not be read.");
        var five = Enumerable.Range(0, 5).Select(i => new DocumentUploadCandidate($"{i}.pdf", 21L * 1024 * 1024, Unread)).ToArray();
        Assert.Equal(DocumentUploadFailure.TooMany, (await Validate(five)).Failure);

        var exactly = Enumerable.Range(0, 4).Select(i => new DocumentUploadCandidate($"{i}.pdf", 25L * 1024 * 1024, () => new MemoryStream(SampleFiles.Pdf()))).ToArray();
        Assert.NotEqual(DocumentUploadFailure.TooMany, (await Validate(exactly)).Failure);
    }

    [Fact]
    public async Task Every_bad_file_is_reported_and_the_server_counts_the_pages_of_a_pdf()
    {
        var bad = await Validate([
            new("ok.pdf", 10, () => new MemoryStream(SampleFiles.Pdf())),
            new("rong.pdf", 0, () => new MemoryStream()),
            new("anh.pdf", 16, () => new MemoryStream(SampleFiles.Png())),
        ]);
        Assert.Equal(DocumentUploadFailure.Invalid, bad.Failure);
        Assert.Equal(["files[1]", "files[2]"], bad.Errors!.Keys.Order());

        var good = await Validate([
            new("a.pdf", 10, () => new MemoryStream(SampleFiles.Pdf("a", pages: 4))),
            new("b.pdf", 10, () => new MemoryStream(SampleFiles.Pdf("b"))),
            new("c.docx", 10, () => new MemoryStream(SampleFiles.Docx())),
        ]);
        Assert.Equal([4, 1, null], good.Files!.Select(f => f.PageCount));
    }

    private static Task<int?> Pages(byte[] bytes) => DocumentFileRules.CountPdfPagesAsync(new MemoryStream(bytes), new PdfPigInspector(), default);

    [Fact]
    public async Task A_pdf_whose_structure_does_not_read_is_not_a_pdf()
    {
        Assert.Equal(3, await Pages(SampleFiles.Pdf(pages: 3)));
        // A header and an end marker with nothing between: what the old header-only check let through.
        Assert.Null(await Pages("%PDF-1.4\n% chi co header\n%%EOF\n"u8.ToArray()));
        Assert.Null(await Pages("%PDF-1.7\n1 0 obj << /Type /Catalog >> endobj\n%%EOF\n"u8.ToArray()));
        // A catalog with no page at all.
        var empty = System.Text.Encoding.ASCII.GetString(SampleFiles.Pdf(pages: 1))
            .Replace("/Kids [3 0 R] /Count 1", "/Kids [] /Count 0");
        Assert.Null(await Pages(System.Text.Encoding.ASCII.GetBytes(empty)));
        // Body cut short: the cross-reference table points past the end.
        var real = SampleFiles.Pdf(pages: 2);
        Assert.Null(await Pages([.. real.AsSpan(0, 40), .. real.AsSpan(real.Length - 60)]));
    }

    [Fact]
    public async Task Junk_after_the_end_of_a_pdf_is_refused_without_a_slow_search()
    {
        // Megabytes after the last %%EOF send the parser on a byte-by-byte search for startxref (minutes for 50 MB);
        // the tail check refuses the file first.
        var padded = new byte[8 * 1024 * 1024];
        SampleFiles.Pdf(pages: 2).CopyTo(padded, 0);
        var watch = System.Diagnostics.Stopwatch.StartNew();
        Assert.Null(await Pages(padded));
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(2), $"took {watch.Elapsed}");
        // A few trailing bytes, as some writers leave, are fine.
        Assert.Equal(2, await Pages([.. SampleFiles.Pdf(pages: 2), .. "\r\n\n  \n"u8.ToArray()]));
    }
}
