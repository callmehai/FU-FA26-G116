using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using Microsoft.Extensions.Logging.Abstractions;
using TrustCabinet.Domain.Documents;
using TrustCabinet.Infrastructure.Documents;
using UglyToad.PdfPig;

namespace TrustCabinet.Web.Tests.Documents;

/// <summary>The real stamping of a downloaded copy (SCRUM-286, ADR-0103), on files built the way Word and Excel write them.</summary>
public sealed class DocumentWatermarkerTests
{
    private const string Line = "Nguyễn Văn A · a@trustcabinet.local · 09:30 07/12/2026";
    private static readonly XNamespace W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
    private static readonly XNamespace R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace V = "urn:schemas-microsoft-com:vml";
    private static readonly XNamespace O = "urn:schemas-microsoft-com:office:office";
    private static readonly XNamespace S = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";

    private readonly DocumentWatermarker _watermarker = new(NullLogger<DocumentWatermarker>.Instance);

    private async Task<byte[]?> Stamp(byte[] original, string contentType, string line = Line)
    {
        await using var stamped = await _watermarker.StampAsync(new MemoryStream(original), contentType, line,
            CancellationToken.None);
        if (stamped is null) return null;
        using var copy = new MemoryStream();
        await stamped.CopyToAsync(copy);
        Assert.Equal(copy.Length, stamped.Length);
        return copy.ToArray();
    }

    [Fact]
    public async Task Every_pdf_page_carries_the_line_and_the_pages_stay()
    {
        var stamped = await Stamp(SampleFiles.Pdf("gốc", pages: 3), DocumentFileRules.PdfContentType);

        using var pdf = PdfDocument.Open(stamped!);
        Assert.Equal(3, pdf.NumberOfPages);
        foreach (var page in pdf.GetPages())
        {
            Assert.Equal(595, page.Width, 1);
            // Rows of the line repeated; spacing between words is the reader's guess, so compare without it.
            Assert.Contains(Line.Replace(" ", ""), page.Text.Replace(" ", ""));
        }
    }

    [Fact]
    public async Task The_pdf_watermark_reaches_every_edge_of_pages_of_any_size_and_turn()
    {
        // Portrait shown landscape, portrait, landscape, portrait turned the other way, portrait: two layers, each laid
        // over the pages of its shape.
        var stamped = await Stamp(SampleFiles.Pdf((595, 842, 90), (595, 842, 0), (842, 595, 0), (595, 842, 270), (595, 842, 0)),
            DocumentFileRules.PdfContentType);

        using var pdf = PdfDocument.Open(stamped!);
        Assert.Equal([842, 595, 842, 842, 595], pdf.GetPages().Select(p => (int)Math.Round(p.Width)));
        foreach (var page in pdf.GetPages())
        {
            // PdfPig gives the page and its letters as shown, rotation applied.
            var shown = page.Letters.Select(l => l.StartBaseLine)
                .Where(p => p.X >= 0 && p.X <= page.Width && p.Y >= 0 && p.Y <= page.Height).ToList();
            // A square layer scaled to fit left a tenth of the page bare at two of its sides.
            Assert.Contains(shown, p => p.X < page.Width / 10);
            Assert.Contains(shown, p => p.X > page.Width * 9 / 10);
            Assert.Contains(shown, p => p.Y < page.Height / 10);
            Assert.Contains(shown, p => p.Y > page.Height * 9 / 10);
        }
    }

    [Fact]
    public async Task A_damaged_pdf_or_an_unknown_type_is_not_stamped()
    {
        Assert.Null(await Stamp("%PDF-1.7\nnot really"u8.ToArray(), DocumentFileRules.PdfContentType));
        Assert.Null(await Stamp(SampleFiles.Pdf(), "image/png"));
    }

    [Fact]
    public async Task A_docx_without_headers_gets_one_with_the_watermark()
    {
        var stamped = await Stamp(Docx(sections: ["<w:sectPr><w:pgSz w:w=\"11906\" w:h=\"16838\"/></w:sectPr>"]),
            DocumentFileRules.DocxContentType);

        using var zip = new ZipArchive(new MemoryStream(stamped!));
        var sectPr = Part(zip, "word/document.xml").Descendants(W + "sectPr").Single();
        // A header reference comes first in sectPr, before the page size (CT_SectPr is a sequence).
        var reference = Assert.IsType<XElement>(sectPr.FirstNode);
        Assert.Equal(W + "headerReference", reference.Name);
        Assert.Equal("default", (string?)reference.Attribute(W + "type"));
        var id = (string)reference.Attribute(R + "id")!;
        var target = Part(zip, "word/_rels/document.xml.rels").Root!.Elements()
            .Single(r => (string?)r.Attribute("Id") == id).Attribute("Target")!.Value;
        Assert.All(Watermark(Part(zip, "word/" + target)), row => Assert.Contains(Line, row));
        Assert.Contains(Part(zip, "[Content_Types].xml").Root!.Elements(),
            o => (string?)o.Attribute("PartName") == "/word/" + target
                && ((string?)o.Attribute("ContentType"))!.EndsWith("header+xml", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_docx_header_keeps_its_text_and_gains_the_watermark_in_every_section_and_kind()
    {
        // Two sections: the first with its own header and a first-page one, the second inheriting.
        var stamped = await Stamp(Docx(
            sections:
            [
                "<w:sectPr><w:headerReference w:type=\"default\" r:id=\"rIdH1\"/><w:titlePg/></w:sectPr>",
                "<w:sectPr/>",
            ],
            headers: ("rIdH1", "header1.xml", "<w:p><w:pPr><w:pStyle w:val=\"Header\"/></w:pPr><w:r><w:t>Công văn số 12</w:t></w:r></w:p>")),
            DocumentFileRules.DocxContentType);

        using var zip = new ZipArchive(new MemoryStream(stamped!));
        var header = Part(zip, "word/header1.xml");
        Assert.All(Watermark(header), row => Assert.Contains(Line, row));
        // The file's header declared only w: the shape brings Word's own prefixes for what it adds.
        Assert.Contains("<v:shape xmlns:v=", Encoding.UTF8.GetString(Bytes(zip, "word/header1.xml")));
        // Same paragraph, after its properties, so the header gains no empty line.
        var paragraph = Assert.Single(header.Root!.Elements(W + "p"));
        Assert.Equal(W + "pPr", ((XElement)paragraph.FirstNode!).Name);
        Assert.Contains("Công văn số 12", paragraph.Value);

        var sections = Part(zip, "word/document.xml").Descendants(W + "sectPr").ToList();
        // titlePg shows a first-page header the file did not have: it gets the watermark's own.
        var kinds = sections[0].Elements(W + "headerReference").Select(h => (string?)h.Attribute(W + "type")).ToList();
        Assert.Equal(["first", "default"], kinds);
        // The later section inherits the first one's headers, so it is left alone.
        Assert.Empty(sections[1].Elements(W + "headerReference"));
    }

    [Theory]
    // A4 portrait, and A3 landscape: more page, more lines.
    [InlineData(11906, 16838, 9)]
    [InlineData(23811, 16838, 11)]
    public async Task A_docx_watermark_is_diagonal_rows_across_the_whole_page(int width, int height, int atLeast)
    {
        var stamped = await Stamp(Docx(sections: [$"<w:sectPr><w:pgSz w:w=\"{width}\" w:h=\"{height}\"/></w:sectPr>"]),
            DocumentFileRules.DocxContentType);

        using var zip = new ZipArchive(new MemoryStream(stamped!));
        var header = zip.Entries.Single(e => e.FullName.StartsWith("word/trustcabinet-watermark", StringComparison.Ordinal)).FullName;
        var shapes = Part(zip, header).Descendants(V + "shape").ToList();
        Assert.True(shapes.Count >= atLeast, $"{shapes.Count} lines");
        // Placed on the page, not in the margins, each a row of the line repeated past both edges of the page.
        Assert.All(shapes, shape => Assert.Contains("mso-position-horizontal-relative:page", (string?)shape.Attribute("style")));
        Assert.All(shapes, shape => Assert.Equal(Line, shape.Element(V + "textpath")!.Attribute("string")!.Value));
        Assert.Equal(shapes.Count, shapes.Select(s => (string?)s.Attribute("id")).Distinct().Count());
    }

    [Fact]
    public async Task A_guest_line_long_enough_for_word_to_skip_a_wide_shape_still_gets_shapes_word_draws()
    {
        // A guest's invited name and email may be hundreds of characters; Word draws no WordArt box about 300 times
        // wider than high, so each copy of the line is its own shape.
        var line = new string('N', 200) + " · " + new string('e', 240) + "@trustcabinet.local · 09:30 07/12/2026";
        var stamped = await Stamp(Docx(sections: ["<w:sectPr/>"]), DocumentFileRules.DocxContentType, line);

        using var zip = new ZipArchive(new MemoryStream(stamped!));
        var header = zip.Entries.Single(e => e.FullName.StartsWith("word/trustcabinet-watermark", StringComparison.Ordinal)).FullName;
        var shapes = Part(zip, header).Descendants(V + "shape").ToList();
        Assert.True(shapes.Count > 1);
        Assert.All(shapes, shape =>
        {
            var style = ((string)shape.Attribute("style")!).Split(';').Select(p => p.Split(':')).ToDictionary(p => p[0], p => p[1]);
            var ratio = double.Parse(style["width"][..^2], CultureInfo.InvariantCulture)
                / double.Parse(style["height"][..^2], CultureInfo.InvariantCulture);
            Assert.True(ratio < 280, $"{ratio}");
            Assert.Equal(DocumentWatermarker.MinFontSize, double.Parse(style["height"][..^2], CultureInfo.InvariantCulture));
        });
    }

    [Fact]
    public void Page_sizes_come_from_the_page_tree_inherited_cropped_and_turned()
    {
        // The media box sits on the page tree, a crop box on one page, a rotation on another; nothing else is read.
        var file = SampleFiles.BuildPdf("TrustCabinet",
        [
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R 4 0 R 5 0 R] /Count 3 /MediaBox [0 0 595 842] >>",
            "<< /Type /Page /Parent 2 0 R >>",
            "<< /Type /Page /Parent 2 0 R /CropBox [50 50 350 250] >>",
            "<< /Type /Page /Parent 2 0 R /Rotate -90 >>",
        ]);

        using var pdf = PdfDocument.Open(file);
        Assert.Equal([(595f, 842f), (300f, 200f), (842f, 595f)], DocumentWatermarker.PageSizes(pdf));
    }

    [Theory]
    [InlineData(new[] { 1 }, "1")]
    [InlineData(new[] { 1, 2, 3, 5, 7, 8 }, "1-3,5,7-8")]
    public void Pages_become_qpdf_ranges(int[] pages, string expected) => Assert.Equal(expected, DocumentWatermarker.Ranges(pages));

    [Fact]
    public async Task Every_xlsx_worksheet_prints_a_header_picture_where_the_schema_wants_it()
    {
        var stamped = await Stamp(Xlsx(
            "<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><sheetData/><pageMargins left=\"0.7\" right=\"0.7\" top=\"0.75\" bottom=\"0.75\" header=\"0.3\" footer=\"0.3\"/><tableParts count=\"0\"/></worksheet>",
            "<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><sheetData/><headerFooter differentFirst=\"1\"><oddHeader>&amp;LSở Tài chính&amp;CDự toán</oddHeader><oddFooter>Trang &amp;P</oddFooter></headerFooter></worksheet>"),
            DocumentFileRules.XlsxContentType);

        using var zip = new ZipArchive(new MemoryStream(stamped!));
        var first = Part(zip, "xl/worksheets/sheet1.xml").Root!;
        Assert.Equal(["sheetData", "pageMargins", "headerFooter", "legacyDrawingHF", "picture", "tableParts"],
            first.Elements().Select(e => e.Name.LocalName));
        // "&G" prints the header's picture: the watermark, behind the cells.
        Assert.Equal("&C&G", first.Element(S + "headerFooter")!.Element(S + "oddHeader")!.Value);
        Assert.Equal(["CH"], HeaderShapes(zip, "sheet1").Select(s => (string?)s.Attribute("id")));

        var second = Part(zip, "xl/worksheets/sheet2.xml").Root!.Element(S + "headerFooter")!;
        Assert.Equal(["oddHeader", "oddFooter", "firstHeader"], second.Elements().Select(e => e.Name.LocalName));
        Assert.Equal("Trang &P", second.Element(S + "oddFooter")!.Value);
        Assert.Equal("&LSở Tài chính&C&G", second.Element(S + "oddHeader")!.Value);
        Assert.Equal("&C&G", second.Element(S + "firstHeader")!.Value);
        // A first-page header has a picture shape of its own.
        Assert.Equal(["CH", "CHFIRST"], HeaderShapes(zip, "sheet2").Select(s => (string?)s.Attribute("id")));
    }

    [Fact]
    public async Task The_xlsx_header_picture_is_the_printed_area_and_one_png_per_size()
    {
        // Sheets 1 and 2 print on A4 portrait with Excel's default margins; sheet 3 on A4 landscape with narrow ones.
        var stamped = await Stamp(Xlsx(
            $"<worksheet xmlns=\"{S}\"><sheetData/></worksheet>",
            $"<worksheet xmlns=\"{S}\"><sheetData/></worksheet>",
            $"<worksheet xmlns=\"{S}\"><sheetData/><pageMargins left=\"0.25\" right=\"0.25\" top=\"0.75\" bottom=\"0.5\" header=\"0.5\" footer=\"0.3\"/><pageSetup paperSize=\"9\" orientation=\"landscape\"/></worksheet>"),
            DocumentFileRules.XlsxContentType);

        using var zip = new ZipArchive(new MemoryStream(stamped!));
        var styles = new[] { "sheet1", "sheet2", "sheet3" }.Select(sheet => (string)HeaderShapes(zip, sheet).Single().Attribute("style")!).ToList();
        Assert.Contains("width:494pt;height:766pt", styles[0]);
        Assert.Contains("width:806pt;height:523pt", styles[2]);
        var images = zip.Entries.Where(e => e.FullName.StartsWith("xl/media/trustcabinet-print", StringComparison.Ordinal)).ToList();
        Assert.Equal(2, images.Count);
        Assert.All(images, image => Assert.Equal([0x89, (byte)'P', (byte)'N', (byte)'G'], Bytes(zip, image.FullName)[..4]));
        Assert.Contains(Part(zip, "[Content_Types].xml").Root!.Elements(),
            d => (string?)d.Attribute("Extension") == "vml" && ((string?)d.Attribute("ContentType"))!.EndsWith("vmlDrawing", StringComparison.Ordinal));
        // Each sheet's drawing numbers its shapes apart from the others'.
        Assert.Equal(3, new[] { "sheet1", "sheet2", "sheet3" }.Select(sheet => (string?)HeaderShapes(zip, sheet).Single().Attribute(O + "spid")).Distinct().Count());
    }

    [Fact]
    public async Task A_worksheet_with_header_pictures_of_its_own_gets_the_line_in_its_header()
    {
        var stamped = await Stamp(Xlsx($"<worksheet xmlns=\"{S}\" xmlns:r=\"{R}\"><sheetData/><legacyDrawingHF r:id=\"rId5\"/></worksheet>"),
            DocumentFileRules.XlsxContentType);

        using var zip = new ZipArchive(new MemoryStream(stamped!));
        var sheet = Part(zip, "xl/worksheets/sheet1.xml").Root!;
        Assert.Equal("&C" + Line, sheet.Element(S + "headerFooter")!.Element(S + "oddHeader")!.Value);
        Assert.Equal("rId5", (string?)Assert.Single(sheet.Elements(S + "legacyDrawingHF")).Attribute(R + "id"));
    }

    [Fact]
    public async Task Every_xlsx_worksheet_shows_the_line_as_its_background_on_screen()
    {
        var stamped = await Stamp(Xlsx(
            $"<worksheet xmlns=\"{S}\"><sheetData/></worksheet>",
            $"<worksheet xmlns=\"{S}\" xmlns:r=\"{R}\"><sheetData/><picture r:id=\"rId9\"/></worksheet>"),
            DocumentFileRules.XlsxContentType);

        using var zip = new ZipArchive(new MemoryStream(stamped!));
        var images = new List<string>();
        foreach (var sheet in new[] { "sheet1", "sheet2" })
        {
            var id = (string)Assert.Single(Part(zip, $"xl/worksheets/{sheet}.xml").Root!.Elements(S + "picture")).Attribute(R + "id")!;
            var relationship = Part(zip, $"xl/worksheets/_rels/{sheet}.xml.rels").Root!.Elements()
                .Single(r => (string?)r.Attribute("Id") == id);
            Assert.Equal(R.NamespaceName + "/image", (string?)relationship.Attribute("Type"));
            images.Add(relationship.Attribute("Target")!.Value);
        }
        // One picture for the whole workbook, a PNG the package declares.
        var image = new Uri(new Uri("pack://package/xl/worksheets/sheet1.xml"), Assert.Single(images.Distinct())).AbsolutePath[1..];
        Assert.Equal("xl/media/trustcabinet-watermark.png", image);
        Assert.Equal([0x89, (byte)'P', (byte)'N', (byte)'G'], Bytes(zip, image)[..4]);
        Assert.Contains(Part(zip, "[Content_Types].xml").Root!.Elements(),
            d => (string?)d.Attribute("Extension") == "png" && (string?)d.Attribute("ContentType") == "image/png");
    }

    [Fact]
    public async Task A_name_long_enough_to_wrap_still_stamps_every_page_alike()
    {
        // A guest's invited name and email may be hundreds of characters; the layer's spill-over must not reach page 2.
        var line = new string('N', 200) + " · " + new string('e', 240) + "@trustcabinet.local · 09:30 07/12/2026";
        var stamped = await Stamp(SampleFiles.Pdf("gốc", pages: 3), DocumentFileRules.PdfContentType, line);

        using var pdf = PdfDocument.Open(stamped!);
        var letters = pdf.GetPages().Select(p => p.Letters.Count).ToList();
        Assert.Equal(3, letters.Count);
        Assert.All(letters, count => Assert.Equal(letters[0], count));
    }

    [Fact]
    public async Task A_store_that_fails_mid_read_is_not_taken_for_a_file_that_cannot_be_stamped()
    {
        await Assert.ThrowsAsync<IOException>(() => _watermarker.StampAsync(new FailingStream(), DocumentFileRules.PdfContentType,
            Line, CancellationToken.None));
    }

    [Fact]
    public async Task A_later_section_with_a_first_page_header_gets_the_watermark_through_the_first_section()
    {
        var stamped = await Stamp(Docx(sections: ["<w:sectPr/>", "<w:sectPr><w:titlePg/></w:sectPr>"]),
            DocumentFileRules.DocxContentType);

        using var zip = new ZipArchive(new MemoryStream(stamped!));
        var sections = Part(zip, "word/document.xml").Descendants(W + "sectPr").ToList();
        var kinds = sections[0].Elements(W + "headerReference").Select(h => (string?)h.Attribute(W + "type")).Order().ToList();
        Assert.Equal(["default", "first"], kinds);
    }

    [Fact]
    public async Task A_chartsheet_is_stamped_and_the_header_goes_before_excels_alternate_content()
    {
        const string mc = "http://schemas.openxmlformats.org/markup-compatibility/2006";
        var stamped = await Stamp(Xlsx(
            $"<worksheet xmlns=\"{S}\" xmlns:mc=\"{mc}\"><sheetData/><pageMargins left=\"0.7\" right=\"0.7\" top=\"0.75\" bottom=\"0.75\" header=\"0.3\" footer=\"0.3\"/><mc:AlternateContent><mc:Fallback><controls/></mc:Fallback></mc:AlternateContent></worksheet>",
            $"<chartsheet xmlns=\"{S}\"><sheetViews><sheetView workbookViewId=\"0\"/></sheetViews><drawing xmlns:r=\"{R}\" r:id=\"rId1\"/></chartsheet>"),
            DocumentFileRules.XlsxContentType);

        using var zip = new ZipArchive(new MemoryStream(stamped!));
        Assert.Equal(["sheetData", "pageMargins", "headerFooter", "legacyDrawingHF", "picture", "AlternateContent"],
            Part(zip, "xl/worksheets/sheet1.xml").Root!.Elements().Select(e => e.Name.LocalName));
        var chart = Part(zip, "xl/worksheets/sheet2.xml").Root!;
        Assert.Equal(["sheetViews", "headerFooter", "drawing"], chart.Elements().Select(e => e.Name.LocalName));
        Assert.Equal("&C" + Line, chart.Element(S + "headerFooter")!.Element(S + "oddHeader")!.Value);
    }

    [Theory]
    [InlineData(1, 4)]
    [InlineData(126, 254)]
    [InlineData(127, 254)]
    [InlineData(300, 254)]
    public void A_header_full_of_ampersands_stays_within_excels_limit_and_never_splits_one(int ampersands, int expected)
    {
        var header = DocumentWatermarker.Header(null, new string('&', ampersands));

        Assert.Equal(expected, header.Length);
        Assert.StartsWith("&C", header);
        Assert.Equal(0, (header.Length - 2) % 2);
    }

    [Theory]
    // The left and right sections stay, codes and escaped ampersands as they were; the centre becomes the line.
    [InlineData("&LCông ty A && B&CBáo cáo&R&P / &N", "&LCông ty A && B&CLINE&R&P / &N")]
    [InlineData("Báo cáo&R&\"Arial,Bold\"Trang &P", "&CLINE&R&\"Arial,Bold\"Trang &P")]
    [InlineData("&LMật", "&LMật&CLINE")]
    [InlineData(null, "&CLINE")]
    public void An_xlsx_header_keeps_its_left_and_right_sections(string? header, string expected)
        => Assert.Equal(expected, DocumentWatermarker.Header(header, "LINE"));

    [Fact]
    public void Sides_too_long_to_leave_room_for_the_line_give_way_to_it()
    {
        var header = DocumentWatermarker.Header("&L" + new string('x', 200), Line);

        Assert.Equal("&C" + Line, header);
    }

    [Fact]
    public async Task A_part_that_unpacks_past_the_limit_is_not_rewritten()
    {
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            Write(zip, "_rels/.rels", Rels(("rId1", "officeDocument", "word/document.xml")));
            using var stream = zip.CreateEntry("word/document.xml", CompressionLevel.SmallestSize).Open();
            var zeros = new byte[1024 * 1024];
            for (var i = 0; i <= DocumentWatermarker.MaxPartBytes / zeros.Length; i++) stream.Write(zeros);
        }

        Assert.Null(await Stamp(buffer.ToArray(), DocumentFileRules.DocxContentType));
    }

    /// <summary>The picture shapes of a worksheet's header drawing, through its relationship.</summary>
    private static List<XElement> HeaderShapes(ZipArchive zip, string sheet)
    {
        var id = (string)Part(zip, $"xl/worksheets/{sheet}.xml").Root!.Element(S + "legacyDrawingHF")!.Attribute(R + "id")!;
        var relationship = Part(zip, $"xl/worksheets/_rels/{sheet}.xml.rels").Root!.Elements().Single(r => (string?)r.Attribute("Id") == id);
        Assert.Equal(R.NamespaceName + "/vmlDrawing", (string?)relationship.Attribute("Type"));
        var drawing = new Uri(new Uri($"pack://package/xl/worksheets/{sheet}.xml"), relationship.Attribute("Target")!.Value).AbsolutePath[1..];
        var image = Part(zip, drawing[..drawing.LastIndexOf('/')] + "/_rels" + drawing[drawing.LastIndexOf('/')..] + ".rels").Root!.Elements().Single();
        Assert.NotNull(zip.GetEntry(new Uri(new Uri("pack://package/" + drawing), image.Attribute("Target")!.Value).AbsolutePath[1..]));
        var shapes = Part(zip, drawing).Descendants(V + "shape").ToList();
        Assert.All(shapes, s => Assert.Equal((string?)image.Attribute("Id"), (string?)s.Element(V + "imagedata")!.Attribute(O + "relid")));
        return shapes;
    }

    /// <summary>The rows of the watermark: several, each the line repeated.</summary>
    private static List<string> Watermark(XDocument header)
    {
        var rows = header.Descendants(V + "textpath").Select(t => (string?)t.Attribute("string")).OfType<string>().ToList();
        Assert.True(rows.Count > 1, $"{rows.Count} rows");
        return rows;
    }

    private static byte[] Bytes(ZipArchive zip, string name)
    {
        using var stream = zip.GetEntry(name)!.Open();
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }

    private static XDocument Part(ZipArchive zip, string name)
    {
        using var stream = zip.GetEntry(name)!.Open();
        return XDocument.Load(stream);
    }

    private static byte[] Docx(string[] sections, (string Id, string File, string Body)? headers = null)
    {
        var body = string.Concat(sections.Take(sections.Length - 1)
            .Select(s => $"<w:p><w:pPr>{s}</w:pPr><w:r><w:t>Phần</w:t></w:r></w:p>")) + "<w:p><w:r><w:t>Cuối</w:t></w:r></w:p>" + sections[^1];
        return Package(zip =>
        {
            Write(zip, "[Content_Types].xml", Types(("/word/document.xml", SampleFiles.DocxMain)));
            Write(zip, "_rels/.rels", Rels(("rId1", "officeDocument", "word/document.xml")));
            Write(zip, "word/document.xml",
                $"<w:document xmlns:w=\"{W}\" xmlns:r=\"{R}\"><w:body>{body}</w:body></w:document>");
            if (headers is { } h)
            {
                Write(zip, "word/_rels/document.xml.rels", Rels((h.Id, "header", h.File)));
                Write(zip, "word/" + h.File, $"<w:hdr xmlns:w=\"{W}\">{h.Body}</w:hdr>");
            }
        });
    }

    private static byte[] Xlsx(params string[] sheets) => Package(zip =>
    {
        Write(zip, "[Content_Types].xml", Types(("/xl/workbook.xml", SampleFiles.XlsxMain)));
        Write(zip, "_rels/.rels", Rels(("rId1", "officeDocument", "xl/workbook.xml")));
        Write(zip, "xl/workbook.xml", $"<workbook xmlns=\"{S}\"/>");
        Write(zip, "xl/_rels/workbook.xml.rels", Rels([.. sheets.Select((sheet, i) => ($"rId{i + 1}",
            sheet.StartsWith("<chartsheet", StringComparison.Ordinal) ? "chartsheet" : "worksheet", $"worksheets/sheet{i + 1}.xml"))]));
        for (var i = 0; i < sheets.Length; i++) Write(zip, $"xl/worksheets/sheet{i + 1}.xml", sheets[i]);
    });

    private static byte[] Package(Action<ZipArchive> fill)
    {
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true)) fill(zip);
        return buffer.ToArray();
    }

    private static string Types(params (string Part, string Type)[] overrides)
        => "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">"
            + string.Concat(overrides.Select(o => $"<Override PartName=\"{o.Part}\" ContentType=\"{o.Type}\"/>")) + "</Types>";

    private static string Rels(params (string Id, string Type, string Target)[] rels)
        => "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">"
            + string.Concat(rels.Select(r => $"<Relationship Id=\"{r.Id}\" Type=\"{R}/{r.Type}\" Target=\"{r.Target}\"/>"))
            + "</Relationships>";

    private static void Write(ZipArchive zip, string name, string content)
    {
        using var writer = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false));
        writer.Write(content);
    }

    /// <summary>A store connection that drops after the first bytes.</summary>
    private sealed class FailingStream : MemoryStream
    {
        public FailingStream() : base("%PDF-1.7"u8.ToArray()) { }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
            => Position == 0 ? base.ReadAsync(buffer, cancellationToken) : throw new IOException("connection reset");
    }
}
