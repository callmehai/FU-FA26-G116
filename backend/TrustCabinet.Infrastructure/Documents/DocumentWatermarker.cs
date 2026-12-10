using System.Globalization;
using System.IO.Compression;
using System.Xml;
using System.Xml.Linq;
using Microsoft.Extensions.Logging;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using TrustCabinet.Application.Documents;
using TrustCabinet.Domain.Documents;
using TrustCabinet.Infrastructure.Summaries;
using UglyToad.PdfPig.Parser.Parts;
using UglyToad.PdfPig.Tokens;

namespace TrustCabinet.Infrastructure.Documents;

/// <summary>
/// Stamps a downloaded copy with who took it (SCRUM-286, ADR-0103), from libraries the backend already has:
/// <list type="bullet">
/// <item>PDF: QuestPDF draws, for every page of the file, a page of the same size tiled with diagonal lines, and its qpdf
/// (<see cref="DocumentOperation"/>) lays each over its page, so the whole page is covered whatever its size.</item>
/// <item>DOCX: Word's own kind of watermark, VML text shapes behind the page, as diagonal lines across the whole page, in
/// every header the file uses, plus a header of its own for the first section when that section has none.</item>
/// <item>XLSX: Excel has no watermark. The sheet background (Page Layout → Background) is a tile of diagonal lines, shown
/// on screen behind the cells; it does not print, so the line also goes in the page header of every sheet.</item>
/// </list>
/// The stored original is copied to a temporary file first and never written.
/// </summary>
public sealed class DocumentWatermarker(ILogger<DocumentWatermarker> logger) : IDocumentWatermarker
{
    /// <summary>An XML part bigger than this, unpacked, is not rewritten: the upload is at most 10 MB packed.</summary>
    internal const long MaxPartBytes = 64L * 1024 * 1024;

    public async Task<Stream?> StampAsync(Stream original, string contentType, string text, CancellationToken ct)
    {
        var input = Path.GetTempFileName();
        string? output = null;
        var handedOver = false;
        try
        {
            // Outside the catch below: a store that fails mid-read is "try again" for the caller, not a file that
            // cannot be stamped.
            await using (var copy = File.Create(input)) await original.CopyToAsync(copy, ct);
            output = Path.GetTempFileName();
            bool stamped;
            try
            {
                stamped = contentType switch
                {
                    DocumentFileRules.PdfContentType => StampPdf(input, output, text),
                    DocumentFileRules.DocxContentType => StampPackage(input, output, zip => StampDocx(zip, text)),
                    DocumentFileRules.XlsxContentType => StampPackage(input, output, zip => StampXlsx(zip, text)),
                    _ => false,
                };
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // A damaged or password-protected file: refused, never handed over unstamped.
                logger.LogWarning(ex, "Could not stamp a {ContentType} file", contentType);
                return null;
            }
            if (!stamped) return null;
            var result = new FileStream(output, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, 81920,
                FileOptions.Asynchronous | FileOptions.DeleteOnClose);
            handedOver = true;
            return result;
        }
        finally
        {
            File.Delete(input);
            if (!handedOver && output is not null) File.Delete(output);
        }
    }

    // ---- PDF ----

    /// <summary>The watermark's font size, in points, on a PDF page and on a Word page alike, unless the line is too long.</summary>
    internal const float FontSize = 28;

    /// <summary>The distance between two diagonal lines, in points.</summary>
    internal const float LineGap = 150;

    /// <summary>The most layer pages one file gets; pages of further sizes share the layer nearest their shape.</summary>
    internal const int MaxLayers = 32;

    private static bool StampPdf(string input, string output, string text)
    {
        // qpdf scales a layer page to fit and turns it upright, so a layer of the page's shape as shown fills it. One
        // layer per size, rounded to 10 points: a file of a thousand A4 pages draws one.
        List<(float Width, float Height)> sizes;
        using (var pdf = UglyToad.PdfPig.PdfDocument.Open(input))
            sizes = PageSizes(pdf);
        if (sizes.Count == 0) return false;
        var layers = new List<(float Width, float Height)>();
        var targets = new List<List<int>>();
        for (var page = 0; page < sizes.Count; page++)
        {
            var size = (MathF.Round(sizes[page].Width / 10) * 10, MathF.Round(sizes[page].Height / 10) * 10);
            var index = layers.IndexOf(size);
            if (index < 0 && layers.Count < MaxLayers)
            {
                layers.Add(size);
                targets.Add([]);
                index = layers.Count - 1;
            }
            else if (index < 0)
            {
                var ratio = size.Item1 / size.Item2;
                index = layers.Select((l, i) => (Difference: MathF.Abs(l.Width / l.Height - ratio), i)).Min().i;
            }
            targets[index].Add(page + 1);
        }

        var layer = Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(layer, WatermarkPages(text, layers));
            var operation = DocumentOperation.LoadFile(input);
            for (var i = 0; i < layers.Count; i++)
                operation = operation.OverlayFile(new DocumentOperation.LayerConfiguration
                {
                    FilePath = layer, TargetPages = Ranges(targets[i]), SourcePages = $"{i + 1}", RepeatSourcePages = $"{i + 1}",
                });
            operation.Save(output);
            return true;
        }
        finally
        {
            File.Delete(layer);
        }
    }

    /// <summary>
    /// Each page's size as a reader shows it: the crop box, else the media box, inherited down the page tree, turned by
    /// the page's rotation. Read from the page dictionaries alone, so no page's content is parsed here (ADR-0044 keeps
    /// that in a child process); a node seen twice is skipped.
    /// </summary>
    internal static List<(float Width, float Height)> PageSizes(UglyToad.PdfPig.PdfDocument pdf)
    {
        var scanner = pdf.Structure.TokenScanner;
        T? Get<T>(DictionaryToken node, NameToken key) where T : class, IToken
            => node.TryGet(key, out var token) && DirectObjectFinder.TryGet<T>(token, scanner, out var value) ? value : null;

        var sizes = new List<(float, float)>();
        var seen = new HashSet<DictionaryToken>(ReferenceEqualityComparer.Instance);
        var stack = new Stack<(DictionaryToken Node, ArrayToken? Media, ArrayToken? Crop, int Rotate)>();
        if (Get<DictionaryToken>(pdf.Structure.Catalog.CatalogDictionary, NameToken.Pages) is { } root)
            stack.Push((root, null, null, 0));
        while (stack.TryPop(out var item))
        {
            var (node, media, crop, rotate) = item;
            if (!seen.Add(node)) continue;
            media = Get<ArrayToken>(node, NameToken.MediaBox) ?? media;
            crop = Get<ArrayToken>(node, NameToken.CropBox) ?? crop;
            rotate = Get<NumericToken>(node, NameToken.Rotate)?.Int ?? rotate;
            if (Get<ArrayToken>(node, NameToken.Kids) is { } kids)
            {
                // Reversed onto the stack, so pages come off in order.
                for (var i = kids.Length - 1; i >= 0; i--)
                    if (DirectObjectFinder.TryGet<DictionaryToken>(kids[i], scanner, out var kid))
                        stack.Push((kid, media, crop, rotate));
                continue;
            }
            var box = Box(crop) ?? Box(media) ?? (612, 792);
            sizes.Add(((rotate % 360 + 360) % 360) is 90 or 270 ? (box.Height, box.Width) : box);
        }
        return sizes;

        (float Width, float Height)? Box(ArrayToken? box)
        {
            if (box is not { Length: 4 }) return null;
            var n = box.Data.Select(t => DirectObjectFinder.TryGet<NumericToken>(t, scanner, out var v) ? (float)v.Double : float.NaN).ToArray();
            var (width, height) = (MathF.Abs(n[2] - n[0]), MathF.Abs(n[3] - n[1]));
            return float.IsFinite(width) && float.IsFinite(height) && width >= 1 && height >= 1 ? (width, height) : null;
        }
    }

    /// <summary>Page numbers as qpdf's page ranges: "1-3,7,9-10".</summary>
    internal static string Ranges(IReadOnlyList<int> pages)
    {
        var parts = new List<string>();
        for (var i = 0; i < pages.Count;)
        {
            var end = i;
            while (end + 1 < pages.Count && pages[end + 1] == pages[end] + 1) end++;
            parts.Add(end == i ? $"{pages[i]}" : $"{pages[i]}-{pages[end]}");
            i = end + 1;
        }
        return string.Join(',', parts);
    }

    /// <summary>
    /// One transparent page per size, tiled edge to edge with lines of <paramref name="text"/> turned 35°: each line
    /// repeats the text past both edges, a line every <see cref="LineGap"/> points. The middle line has one whole copy
    /// centred on the page, and the lines next to it are offset by half a copy.
    /// </summary>
    internal static byte[] WatermarkPages(string text, IReadOnlyList<(float Width, float Height)> sizes)
        => WatermarkDocument(text, sizes).GeneratePdf();

    /// <summary>The pages of <see cref="WatermarkPages"/>, to render as a PDF or as pictures.</summary>
    /// <param name="fontSize">The largest font size; lines are spaced in proportion to it.</param>
    private static QuestPDF.Fluent.Document WatermarkDocument(string text, IReadOnlyList<(float Width, float Height)> sizes,
        float fontSize = FontSize)
    {
        var gap = LineGap * fontSize / FontSize;
        // Also registers the embedded Liberation Serif, which covers Vietnamese, and turns system fonts off.
        var line = MinutesPdf.Clean(text);
        return QuestPDF.Fluent.Document.Create(document =>
        {
            foreach (var (width, height) in sizes)
                document.Page(page =>
                {
                    page.Size(new PageSize(width, height));
                    page.Margin(0);
                    page.PageColor(Colors.Transparent);
                    page.Content().Layers(layers =>
                    {
                        layers.PrimaryLayer();
                        var diagonal = MathF.Sqrt(width * width + height * height);
                        // The longest stretch of the middle line inside the page.
                        var across = MathF.Min(width / MathF.Cos(35 * MathF.PI / 180), height / MathF.Sin(35 * MathF.PI / 180));
                        var size = Fit(line, across, PdfEm, fontSize);
                        var unit = (line.Length + Gap) * size * PdfEm;
                        var rows = (int)MathF.Ceiling(diagonal / 2 / gap);
                        for (var k = -rows; k <= rows; k++)
                        {
                            var copies = Copies(diagonal, unit, odd: k % 2 == 0);
                            // Room for copies up to 0.7 of the size per character. QuestPDF draws nothing in a box
                            // wider than 14,400 points (PDF's limit), so a page so large that its rows need more is
                            // left with bare corners (fine below about 7,000 points a side).
                            while (copies > 2 && copies * unit * 1.4f > 14_000) copies -= 2;
                            var band = copies * unit * 1.4f;
                            // Each copy at its own measured width, the row centred on the page by its real width: an
                            // odd count puts one copy on the centre, an even count the gap between two.
                            layers.Layer()
                                .OffsetX(width / 2).OffsetY(height / 2).Rotate(-35)
                                .OffsetX(-band / 2).OffsetY(k * gap - size / 2)
                                .Unconstrained().Width(band).AlignCenter()
                                .Row(row =>
                                {
                                    row.Spacing(Gap * size * PdfEm);
                                    for (var i = 0; i < copies; i++)
                                        row.AutoItem().Text(line).FontFamily("Liberation Serif").FontSize(size)
                                            .FontColor(Color.FromHex("#4D808080"));
                                });
                        }
                    });
                });
        });
    }

    /// <summary>The space between two copies of the line, in characters.</summary>
    private const int Gap = 10;

    /// <summary>Liberation Serif's average character width, as a share of the font size (measured: 0.47).</summary>
    private const float PdfEm = 0.5f;

    /// <summary>The smallest the watermark gets for a long line; below it a copy runs past the page and is cut.</summary>
    internal const float MinFontSize = 10;

    /// <summary>
    /// <see cref="FontSize"/>, or smaller when a line of <paramref name="text"/> at <paramref name="em"/> of the size per
    /// character would not fit whole in nine tenths of <paramref name="across"/> points; never below <see cref="MinFontSize"/>.
    /// </summary>
    internal static float Fit(string text, double across, float em, float largest = FontSize)
        => (float)Math.Clamp(across * 0.9 / (Math.Max(1, text.Length) * em), MinFontSize, largest);

    /// <summary>
    /// How many copies, <paramref name="unit"/> points each, a line needs to run past both ends of a page
    /// <paramref name="length"/> points across from its centre, with one to spare at each end; odd or even as asked.
    /// </summary>
    internal static int Copies(double length, double unit, bool odd)
    {
        var copies = (int)Math.Ceiling(length / unit) + 2;
        return copies % 2 == 1 == odd ? copies : copies + 1;
    }

    // ---- OOXML packages ----

    private static readonly XNamespace PackageRels = "http://schemas.openxmlformats.org/package/2006/relationships";
    private static readonly XNamespace ContentTypes = "http://schemas.openxmlformats.org/package/2006/content-types";
    private static readonly XNamespace TransitionalW = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
    private static readonly XNamespace TransitionalR = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace StrictR = "http://purl.oclc.org/ooxml/officeDocument/relationships";
    private static readonly XNamespace V = "urn:schemas-microsoft-com:vml";
    private static readonly XNamespace O = "urn:schemas-microsoft-com:office:office";
    private static readonly XNamespace W10 = "urn:schemas-microsoft-com:office:word";

    private static bool StampPackage(string input, string output, Func<ZipArchive, bool> stamp)
    {
        File.Copy(input, output, overwrite: true);
        using var zip = ZipFile.Open(output, ZipArchiveMode.Update);
        return stamp(zip);
    }

    /// <summary>Every header of the file carries the watermark, and the first section gets one where it has none.</summary>
    private static bool StampDocx(ZipArchive zip, string text)
    {
        if (MainPart(zip) is not { } main || Load(zip, main) is not { Root: { } root } document) return false;
        var w = root.Name.Namespace;
        var r = w == TransitionalW ? TransitionalR : StrictR;
        var body = root.Element(w + "body");
        if (body is null) root.Add(body = new XElement(w + "body"));
        var relsPath = RelsOf(main);
        var rels = Load(zip, relsPath) ?? new XDocument(new XElement(PackageRels + "Relationships"));

        // A section break's old version kept by tracked changes is not a section.
        var sections = document.Descendants(w + "sectPr")
            .Where(s => !s.Ancestors().Any(a => a.Name == w + "sectPrChange" || a.Name == w + "pPrChange")).ToList();
        if (sections.Count == 0)
        {
            var added = new XElement(w + "sectPr");
            body.Add(added);
            sections.Add(added);
        }

        // The first section's page size; a later section of another size gets the same lines (ponytail: tiled for the
        // first size only, a landscape section after a portrait one may show a corner bare).
        var size = sections[0].Element(w + "pgSz");
        var pageWidth = Twips(size?.Attribute(w + "w"), 11906);
        var pageHeight = Twips(size?.Attribute(w + "h"), 16838);
        var shapes = 0;
        var headerIds = sections.SelectMany(s => s.Elements(w + "headerReference"))
            .Select(h => (string?)h.Attribute(r + "id")).OfType<string>().Distinct();
        foreach (var id in headerIds)
        {
            if (Relationship(rels, id) is not { } target || Load(zip, Resolve(main, target)) is not { Root: { } header } part)
                continue;
            var paragraph = header.Elements(w + "p").FirstOrDefault();
            var runs = WordWatermark(w, text, pageWidth, pageHeight, ref shapes);
            if (paragraph is null) header.AddFirst(new XElement(w + "p", runs));
            else if (paragraph.Element(w + "pPr") is { } properties) properties.AddAfterSelf(runs);
            else paragraph.AddFirst(runs);
            Save(zip, Resolve(main, target), part);
        }

        // A later section with no header of a kind shows the previous section's, so only the first needs one of its own;
        // a first-page header too when any section shows one, since it falls back on the first section's.
        var first = sections[0];
        var kinds = new List<string> { "default" };
        if (sections.Any(s => IsOn(s.Element(w + "titlePg"), w))) kinds.Add("first");
        if (EvenAndOddHeaders(zip, main, rels, w)) kinds.Add("even");
        var missing = kinds.Where(kind => !first.Elements(w + "headerReference")
            .Any(h => (string?)h.Attribute(w + "type") == kind)).ToList();
        if (missing.Count > 0)
        {
            var directory = main.Contains('/') ? main[..main.LastIndexOf('/')] + "/" : "";
            var name = Unique(n => Find(zip, directory + n) is null, n => $"trustcabinet-watermark{n}.xml");
            var id = Unique(n => rels.Root!.Elements().All(x => (string?)x.Attribute("Id") != n), n => $"rIdTrustCabinetWatermark{n}");
            Save(zip, directory + name, new XDocument(new XDeclaration("1.0", "UTF-8", "yes"), new XElement(w + "hdr",
                new XAttribute(XNamespace.Xmlns + "w", w), new XAttribute(XNamespace.Xmlns + "r", r),
                new XAttribute(XNamespace.Xmlns + "v", V), new XAttribute(XNamespace.Xmlns + "o", O),
                new XAttribute(XNamespace.Xmlns + "w10", W10),
                new XElement(w + "p", WordWatermark(w, text, pageWidth, pageHeight, ref shapes)))));
            rels.Root!.Add(new XElement(PackageRels + "Relationship", new XAttribute("Id", id),
                new XAttribute("Type", r.NamespaceName + "/header"), new XAttribute("Target", name)));
            AddOverride(zip, "/" + directory + name,
                "application/vnd.openxmlformats-officedocument.wordprocessingml.header+xml");
            foreach (var kind in missing)
                first.AddFirst(new XElement(w + "headerReference", new XAttribute(w + "type", kind), new XAttribute(r + "id", id)));
            Save(zip, relsPath, rels);
        }
        Save(zip, main, document);
        return true;
    }

    /// <summary>
    /// The runs Word writes for a text watermark (Design → Watermark): VML WordArt shapes, half-transparent silver, turned 45°
    /// and behind the text; here one per copy of the text, in parallel lines across the whole page like the PDF's, cut by
    /// the page's edges. A shape's box keeps the text's proportions, since the text is stretched to fit:
    /// <see cref="FontSize"/> points high, less for a line too long to fit whole across the page. One shape per copy,
    /// because Word silently skips a WordArt box about 300 times wider than high.
    /// </summary>
    private static List<XElement> WordWatermark(XNamespace w, string text, double pageWidth, double pageHeight, ref int number)
    {
        var diagonal = Math.Sqrt(pageWidth * pageWidth + pageHeight * pageHeight);
        // Arial's letters are wider than half the font size on average: 0.55, as Word's own watermark box is.
        const float em = 0.55f;
        var height = (double)Fit(text, Math.Min(pageWidth, pageHeight) * Math.Sqrt(2), em);
        var width = text.Length * height * em;
        var unit = (text.Length + Gap) * height * em;
        var lines = (int)Math.Ceiling(diagonal / 2 / LineGap);
        var centres = new List<(double X, double Y)>();
        for (var k = -lines; k <= lines; k++)
        {
            // An odd count of copies puts one whole on the page's centre; the lines next to it are offset by half a copy.
            var copies = Copies(diagonal, unit, odd: k % 2 == 0);
            for (var j = 0; j < copies; j++)
            {
                // Line k sits k gaps from the centre, down and right; its copies run up and right, the text's direction.
                var along = (j - (copies - 1) / 2.0) * unit / Math.Sqrt(2);
                var across = k * LineGap / Math.Sqrt(2);
                centres.Add((pageWidth / 2 + across + along, pageHeight / 2 + across - along));
            }
        }
        var runs = new List<XElement>();
        foreach (var (centreX, centreY) in centres)
        {
            var style = string.Create(CultureInfo.InvariantCulture,
                $"position:absolute;margin-left:{centreX - width / 2:0.#}pt;margin-top:{centreY - height / 2:0.#}pt;width:{width:0.#}pt;height:{height:0.#}pt;rotation:315;z-index:-251651072;mso-position-horizontal:absolute;mso-position-horizontal-relative:page;mso-position-vertical:absolute;mso-position-vertical-relative:page");
            var pict = new XElement(w + "pict");
            // The shape type once per header part, before its first shape.
            if (runs.Count == 0) pict.Add(XElement.Parse($"""
                <v:shapetype xmlns:v="{V}" xmlns:o="{O}" id="_x0000_t136" coordsize="21600,21600" o:spt="136" adj="10800" path="m@7,l@8,m@5,21600l@6,21600e">
                  <v:formulas>
                    <v:f eqn="sum #0 0 10800"/><v:f eqn="prod #0 2 1"/><v:f eqn="sum 21600 0 @1"/><v:f eqn="sum 0 0 @2"/>
                    <v:f eqn="sum 21600 0 @3"/><v:f eqn="if @0 @3 0"/><v:f eqn="if @0 21600 @1"/><v:f eqn="if @0 0 @2"/>
                    <v:f eqn="if @0 @4 21600"/><v:f eqn="mid @5 @6"/><v:f eqn="mid @8 @5"/><v:f eqn="mid @7 @8"/>
                    <v:f eqn="mid @6 @7"/><v:f eqn="sum @6 0 @5"/>
                  </v:formulas>
                  <v:path textpathok="t" o:connecttype="custom" o:connectlocs="@9,0;@10,10800;@11,21600;@12,10800" o:connectangles="270,180,90,0"/>
                  <v:textpath on="t" fitshape="t"/>
                  <v:handles><v:h position="#0,bottom" xrange="6629,14971"/></v:handles>
                  <o:lock v:ext="edit" text="t" shapetype="t"/>
                </v:shapetype>
                """));
            pict.Add(new XElement(V + "shape",
                // Declared here so an existing header that lacks them still gets Word's usual prefixes.
                new XAttribute(XNamespace.Xmlns + "v", V), new XAttribute(XNamespace.Xmlns + "o", O),
                new XAttribute(XNamespace.Xmlns + "w10", W10),
                new XAttribute("id", $"TrustCabinetWatermark{++number}"), new XAttribute("type", "#_x0000_t136"),
                new XAttribute("style", style), new XAttribute(O + "allowincell", "f"),
                new XAttribute("fillcolor", "silver"), new XAttribute("stroked", "f"),
                new XElement(V + "fill", new XAttribute("opacity", ".5")),
                new XElement(V + "textpath", new XAttribute("style", "font-family:\"Arial\";font-size:1pt"),
                    new XAttribute("string", text)),
                new XElement(W10 + "wrap", new XAttribute("anchorx", "page"), new XAttribute("anchory", "page"))));
            runs.Add(new XElement(w + "r", new XElement(w + "rPr", new XElement(w + "noProof")), pict));
        }
        return runs;
    }

    /// <summary>A page dimension in twentieths of a point, as points; the fallback when the file does not say.</summary>
    private static double Twips(XAttribute? value, int fallback)
        => (double.TryParse(value?.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var twips) && twips > 0
            ? twips : fallback) / 20;

    private static bool EvenAndOddHeaders(ZipArchive zip, string main, XDocument rels, XNamespace w)
    {
        var settings = rels.Root?.Elements(PackageRels + "Relationship")
            .FirstOrDefault(x => ((string?)x.Attribute("Type"))?.EndsWith("/settings", StringComparison.Ordinal) == true);
        return settings?.Attribute("Target")?.Value is { } target
            && Load(zip, Resolve(main, target))?.Root?.Element(w + "evenAndOddHeaders") is { } flag && IsOn(flag, w);
    }

    /// <summary>
    /// Excel has no watermark; what it prints behind the cells is a picture in the page header, Microsoft's own advice for
    /// one. So the centre of every worksheet's page header (and of the even and first-page headers it uses) becomes a picture
    /// of the PDF's diagonal lines, the size of the printed area. It prints, and shows in Page Layout view; the background,
    /// a tile of the line, shows it on screen in Normal view, where nothing of the header does. A chartsheet, or a worksheet
    /// that already has header pictures, gets the line itself as the header's centre. The header's left and right sections
    /// stay; a background the file had is replaced in the copy.
    /// </summary>
    private static bool StampXlsx(ZipArchive zip, string text)
    {
        if (MainPart(zip) is not { } main || Load(zip, RelsOf(main)) is not { Root: { } rels }) return false;
        var sheets = rels.Elements(PackageRels + "Relationship")
            .Where(x => ((string?)x.Attribute("Type"))?.EndsWith("/worksheet", StringComparison.Ordinal) == true
                || ((string?)x.Attribute("Type"))?.EndsWith("/chartsheet", StringComparison.Ordinal) == true)
            .Where(x => (string?)x.Attribute("TargetMode") != "External")
            .Select(x => Resolve(main, (string)x.Attribute("Target")!)).ToList();
        var stamped = 0;
        string? background = null;
        var pictures = new Dictionary<(int Width, int Height), string>();
        foreach (var path in sheets)
        {
            if (Load(zip, path) is not { Root: { } sheet } part) continue;
            var s = sheet.Name.Namespace;
            if (sheet.Element(s + "headerFooter") is not { } headerFooter)
            {
                headerFooter = new XElement(s + "headerFooter");
                // CT_Worksheet and CT_Chartsheet are sequences: headerFooter comes before these, and before an element
                // of another namespace, which is Excel's mc:AlternateContent around controls or OLE objects.
                var after = sheet.Elements().FirstOrDefault(e => e.Name.Namespace != s || AfterHeaderFooter.Contains(e.Name.LocalName));
                if (after is null) sheet.Add(headerFooter);
                else after.AddBeforeSelf(headerFooter);
            }
            // Excel's names for a header picture's shape: centre header, and its even- and first-page versions.
            var headers = new List<(string Name, string Shape)> { ("oddHeader", "CH") };
            if (IsOn(headerFooter.Attribute("differentOddEven"))) headers.Add(("evenHeader", "CHEVEN"));
            if (IsOn(headerFooter.Attribute("differentFirst"))) headers.Add(("firstHeader", "CHFIRST"));
            var picture = sheet.Name.LocalName == "worksheet" && sheet.Element(s + "legacyDrawingHF") is null;
            if (picture) HeaderPicture(zip, main, path, sheet, [.. headers.Select(h => h.Shape)], pictures, text, 1000 + stamped);
            // "&G" is the code for the header's picture.
            foreach (var (name, _) in headers) SetHeader(headerFooter, name, picture ? "&G" : Escape(text));
            if (sheet.Name.LocalName == "worksheet") SetBackground(zip, main, path, sheet, ref background, text);
            Save(zip, path, part);
            stamped++;
        }
        return stamped > 0;
    }

    /// <summary>
    /// Gives the worksheet a header drawing (<c>legacyDrawingHF</c>): a VML part with one picture shape per header that
    /// shows it, all of one PNG the size of the printed area, written once per size. <paramref name="block"/> numbers the
    /// drawing's shapes apart from the workbook's other drawings.
    /// </summary>
    private static void HeaderPicture(ZipArchive zip, string main, string sheetPath, XElement sheet, string[] shapes,
        Dictionary<(int Width, int Height), string> pictures, string text, int block)
    {
        var s = sheet.Name.Namespace;
        var r = s.NamespaceName.StartsWith("http://purl.oclc.org/", StringComparison.Ordinal) ? StrictR : TransitionalR;
        var directory = main.Contains('/') ? main[..(main.LastIndexOf('/') + 1)] : "";
        var (width, height) = PrintedArea(sheet);
        if (!pictures.TryGetValue((width, height), out var image))
        {
            image = directory + "media/" + Unique(n => Find(zip, directory + "media/" + n) is null, n => $"trustcabinet-print{n}.png");
            using (var stream = zip.CreateEntry(image, CompressionLevel.NoCompression).Open())
                stream.Write(WatermarkDocument(text, [(width, height)])
                    .GenerateImages(new ImageGenerationSettings { ImageFormat = ImageFormat.Png, RasterDpi = 150 }).First());
            AddDefault(zip, "png", "image/png");
            pictures[(width, height)] = image;
        }

        var drawing = directory + "drawings/" + Unique(n => Find(zip, directory + "drawings/" + n) is null,
            n => $"trustcabinet-watermark{n}.vml");
        var shapeXml = string.Concat(shapes.Select((shape, i) => string.Create(CultureInfo.InvariantCulture, $"""
             <v:shape id="{shape}" o:spid="_x0000_s{block * 1024 + i + 1}" type="#_x0000_t75" style="position:absolute;margin-left:0;margin-top:0;width:{width}pt;height:{height}pt;z-index:{i + 1}">
              <v:imagedata o:relid="rId1" o:title="TrustCabinet"/>
              <o:lock v:ext="edit" rotation="t"/>
             </v:shape>
            """)));
        using (var writer = new StreamWriter(zip.CreateEntry(drawing).Open(), new System.Text.UTF8Encoding(false)))
            writer.Write($"""
                <xml xmlns:v="{V}" xmlns:o="{O}" xmlns:x="urn:schemas-microsoft-com:office:excel">
                 <o:shapelayout v:ext="edit"><o:idmap v:ext="edit" data="{block}"/></o:shapelayout>
                 <v:shapetype id="_x0000_t75" coordsize="21600,21600" o:spt="75" o:preferrelative="t" path="m@4@5l@4@11@9@11@9@5xe" filled="f" stroked="f">
                  <v:stroke joinstyle="miter"/>
                  <v:formulas>
                   <v:f eqn="if lineDrawn pixelLineWidth 0"/><v:f eqn="sum @0 1 0"/><v:f eqn="sum 0 0 @1"/><v:f eqn="prod @2 1 2"/>
                   <v:f eqn="prod @3 21600 pixelWidth"/><v:f eqn="prod @3 21600 pixelHeight"/><v:f eqn="sum @0 0 1"/><v:f eqn="prod @6 1 2"/>
                   <v:f eqn="prod @7 21600 pixelWidth"/><v:f eqn="sum @8 21600 0"/><v:f eqn="prod @7 21600 pixelHeight"/><v:f eqn="sum @10 21600 0"/>
                  </v:formulas>
                  <v:path o:extrusionok="f" gradientshapeok="t" o:connecttype="rect"/>
                  <o:lock v:ext="edit" aspectratio="t"/>
                 </v:shapetype>
                {shapeXml} </xml>
                """);
        Save(zip, RelsOf(drawing), new XDocument(new XElement(PackageRels + "Relationships",
            new XElement(PackageRels + "Relationship", new XAttribute("Id", "rId1"), new XAttribute("Type", r.NamespaceName + "/image"),
                new XAttribute("Target", Up(drawing) + image)))));
        AddDefault(zip, "vml", "application/vnd.openxmlformats-officedocument.vmlDrawing");

        var id = AddRelationship(zip, sheetPath, r.NamespaceName + "/vmlDrawing", Up(sheetPath) + drawing);
        DeclareR(sheet, r);
        // CT_Worksheet is a sequence: legacyDrawingHF comes before these, and before Excel's mc:AlternateContent.
        var element = new XElement(s + "legacyDrawingHF", new XAttribute(r + "id", id));
        var after = sheet.Elements().FirstOrDefault(e => e.Name.Namespace != s || AfterLegacyDrawingHF.Contains(e.Name.LocalName));
        if (after is null) sheet.Add(element);
        else after.AddBeforeSelf(element);
    }

    private static readonly string[] AfterLegacyDrawingHF =
        ["drawingHF", "picture", "oleObjects", "controls", "webPublishItems", "tableParts", "extLst"];

    /// <summary>
    /// The part of the sheet's paper inside its left and right margins, from the header down to the bottom margin, in
    /// points: where a header picture prints. Excel's defaults when the sheet does not say; A4 for a paper size not listed.
    /// </summary>
    internal static (int Width, int Height) PrintedArea(XElement sheet)
    {
        var s = sheet.Name.Namespace;
        var setup = sheet.Element(s + "pageSetup");
        var margins = sheet.Element(s + "pageMargins");
        double Margin(string name, double fallback)
            => double.TryParse((string?)margins?.Attribute(name), NumberStyles.Float, CultureInfo.InvariantCulture, out var inches)
                && inches is >= 0 and < 10 ? inches * 72 : fallback * 72;
        var (width, height) = (string?)setup?.Attribute("paperSize") switch
        {
            "1" => (612, 792), "5" => (612, 1008), "8" => (842, 1191), "11" => (420, 595), _ => (595, 842),
        };
        if ((string?)setup?.Attribute("orientation") == "landscape") (width, height) = (height, width);
        return ((int)Math.Max(72, width - Margin("left", 0.7) - Margin("right", 0.7)),
            (int)Math.Max(72, height - Margin("header", 0.3) - Margin("bottom", 0.75)));
    }

    /// <summary>"../" for every folder of <paramref name="part"/>: from beside it back to the package root.</summary>
    private static string Up(string part) => string.Concat(Enumerable.Repeat("../", part.Count(c => c == '/')));

    private static void AddDefault(ZipArchive zip, string extension, string contentType)
    {
        var types = Load(zip, "[Content_Types].xml") ?? throw new InvalidDataException("The package lists no content types.");
        if (types.Root!.Elements(ContentTypes + "Default")
            .Any(d => string.Equals((string?)d.Attribute("Extension"), extension, StringComparison.OrdinalIgnoreCase))) return;
        types.Root.AddFirst(new XElement(ContentTypes + "Default", new XAttribute("Extension", extension),
            new XAttribute("ContentType", contentType)));
        Save(zip, "[Content_Types].xml", types);
    }

    /// <summary>Adds a relationship from <paramref name="source"/> and returns its id.</summary>
    private static string AddRelationship(ZipArchive zip, string source, string type, string target)
    {
        var relsPath = RelsOf(source);
        var rels = Load(zip, relsPath) ?? new XDocument(new XElement(PackageRels + "Relationships"));
        var id = Unique(n => rels.Root!.Elements().All(x => (string?)x.Attribute("Id") != n), n => $"rIdTrustCabinetWatermark{n}");
        rels.Root!.Add(new XElement(PackageRels + "Relationship", new XAttribute("Id", id), new XAttribute("Type", type),
            new XAttribute("Target", target)));
        Save(zip, relsPath, rels);
        return id;
    }

    private static void DeclareR(XElement sheet, XNamespace r)
    {
        if (sheet.Attributes().All(a => !a.IsNamespaceDeclaration || a.Value != r.NamespaceName))
            sheet.SetAttributeValue(XNamespace.Xmlns + "r", r.NamespaceName);
    }

    /// <summary>
    /// Points the worksheet's background picture at the watermark tile, written once into the package beside the
    /// workbook the first time a sheet needs it.
    /// </summary>
    private static void SetBackground(ZipArchive zip, string main, string sheetPath, XElement sheet, ref string? image,
        string text)
    {
        var s = sheet.Name.Namespace;
        var r = s.NamespaceName.StartsWith("http://purl.oclc.org/", StringComparison.Ordinal) ? StrictR : TransitionalR;
        if (image is null)
        {
            var directory = main.Contains('/') ? main[..main.LastIndexOf('/')] + "/media/" : "media/";
            image = directory + Unique(n => Find(zip, directory + n) is null, n => $"trustcabinet-watermark{n}.png");
            using (var stream = zip.CreateEntry(image, CompressionLevel.NoCompression).Open())
                stream.Write(BackgroundTile(text));
            AddDefault(zip, "png", "image/png");
        }
        var id = AddRelationship(zip, sheetPath, r.NamespaceName + "/image", Up(sheetPath) + image);
        DeclareR(sheet, r);
        if (sheet.Element(s + "picture") is { } picture)
        {
            picture.SetAttributeValue(r + "id", id);
            return;
        }
        // CT_Worksheet is a sequence: picture comes before these, and before Excel's mc:AlternateContent around controls.
        picture = new XElement(s + "picture", new XAttribute(r + "id", id));
        var after = sheet.Elements().FirstOrDefault(e => e.Name.Namespace != s || AfterPicture.Contains(e.Name.LocalName));
        if (after is null) sheet.Add(picture);
        else after.AddBeforeSelf(picture);
    }

    private static readonly string[] AfterPicture = ["oleObjects", "controls", "webPublishItems", "tableParts", "extLst"];

    /// <summary>
    /// A white PNG that Excel repeats across the sheet behind the cells, at its pixel size, drawn to repeat without a
    /// seam: lines of the text at about four times the PDF's size (a sheet on screen is read at 100% zoom), parallel to
    /// the tile's diagonal, <see cref="TileLines"/> to a tile. A line leaving the tile at one edge goes on in the next
    /// tile from the opposite edge, so each line runs at the diagonal's slope and repeats its text a whole number of times
    /// along the diagonal; the copies are placed by position, not by measured width, so the joins match. Each line is
    /// drawn again one tile to the left and right, for the letters that cross an edge.
    /// </summary>
    internal static byte[] BackgroundTile(string text)
    {
        var line = MinutesPdf.Clean(text);
        const float width = 2160, height = 1440;
        var diagonal = MathF.Sqrt(width * width + height * height);
        var angle = MathF.Atan2(height, width);
        // Room per copy: up to 0.6 of the size per character, plus a gap.
        var size = MathF.Min(FontSize * 2.2f, diagonal * 0.9f / (Math.Max(1, line.Length) * 0.6f));
        var copies = Math.Max(1, (int)(diagonal / ((line.Length * 0.6f + Gap) * size)));
        var slot = diagonal / copies;
        var (dx, dy) = (MathF.Cos(angle), -MathF.Sin(angle));
        return QuestPDF.Fluent.Document.Create(document => document.Page(page =>
        {
            page.Size(new PageSize(width, height));
            page.Margin(0);
            page.PageColor(Colors.White);
            page.Content().Layers(layers =>
            {
                layers.PrimaryLayer();
                for (var k = 0; k < TileLines; k++)
                    for (var shift = -1; shift <= 1; shift++)
                    {
                        // The line through (x, height) going up and right, staggered by half a copy from its neighbour.
                        var x = (k * width / TileLines) + shift * width;
                        var stagger = k % 2 * slot / 2;
                        for (var j = -1; j <= copies; j++)
                        {
                            var along = (j + 0.5f) * slot + stagger;
                            // The copy's centre, from the tile's centre, along the line (u) and across it (w).
                            var (cx, cy) = (x + along * dx - width / 2, height + along * dy - height / 2);
                            var u = cx * dx + cy * dy;
                            var w = cx * -dy + cy * dx;
                            layers.Layer()
                                .OffsetX(width / 2).OffsetY(height / 2)
                                .Rotate(-angle * 180 / MathF.PI)
                                .OffsetX(u - slot / 2).OffsetY(w - size / 2)
                                .Unconstrained().Width(slot).AlignCenter()
                                .Text(line).FontFamily("Liberation Serif").FontSize(size).FontColor(Color.FromHex("#4D808080"));
                        }
                    }
            });
        })).GenerateImages(new ImageGenerationSettings { ImageFormat = ImageFormat.Png, RasterDpi = 96 }).First();
    }

    /// <summary>
    /// How many parallel lines one background tile holds; at 2,160 × 1,440 points, about 300 points apart. Even, so every
    /// line, the last of a tile and the first of the next included, is staggered against both its neighbours.
    /// </summary>
    private const int TileLines = 4;

    /// <summary>
    /// A header with <paramref name="text"/> as its centre section: the left and right sections of <paramref name="header"/>
    /// stay while they fit beside it in Excel's 255 characters, else the line wins. "&amp;" starts a code in a header, so the
    /// line's own are doubled, and a cut never leaves half of a doubled one.
    /// </summary>
    internal static string Header(string? header, string text) => Compose(header, Escape(text));

    /// <summary>The text with its ampersands doubled, as a header shows them literally.</summary>
    private static string Escape(string text) => text.Replace("&", "&&", StringComparison.Ordinal);

    /// <summary>A header with <paramref name="escaped"/>, header codes and all, as its centre section; as <see cref="Header"/>.</summary>
    private static string Compose(string? header, string escaped)
    {
        var (left, right) = Sides(header ?? "");
        if (left.Length > 0) left = "&L" + left;
        if (right.Length > 0) right = "&R" + right;
        // The sides go when keeping them would cut the line below 120 characters.
        if (253 - left.Length - right.Length < Math.Min(escaped.Length, 120)) left = right = "";
        var room = 253 - left.Length - right.Length;
        if (escaped.Length > room)
        {
            escaped = escaped[..room];
            if ((escaped.Length - escaped.TrimEnd('&').Length) % 2 == 1) escaped = escaped[..^1];
        }
        return left + "&C" + escaped + right;
    }

    /// <summary>
    /// The left and right sections of a header, codes and all: "&amp;L", "&amp;C" and "&amp;R" start a section, "&amp;&amp;" is
    /// a literal ampersand, and text before any section code is the centre.
    /// </summary>
    private static (string Left, string Right) Sides(string header)
    {
        var sections = new Dictionary<char, System.Text.StringBuilder> { ['L'] = new(), ['C'] = new(), ['R'] = new() };
        var current = 'C';
        for (var i = 0; i < header.Length; i++)
        {
            if (header[i] == '&' && i + 1 < header.Length && header[i + 1] is 'L' or 'C' or 'R')
            {
                current = header[++i];
                continue;
            }
            sections[current].Append(header[i]);
            // An escaped ampersand and the character after a code belong to the section as they are.
            if (header[i] == '&' && i + 1 < header.Length) sections[current].Append(header[++i]);
        }
        return (sections['L'].ToString(), sections['R'].ToString());
    }

    private static readonly string[] AfterHeaderFooter =
    [
        "rowBreaks", "colBreaks", "customProperties", "cellWatches", "ignoredErrors", "smartTags", "drawing",
        "legacyDrawing", "legacyDrawingHF", "drawingHF", "picture", "oleObjects", "controls", "webPublishItems",
        "tableParts", "extLst",
    ];

    private static readonly string[] HeaderFooterOrder =
        ["oddHeader", "oddFooter", "evenHeader", "evenFooter", "firstHeader", "firstFooter"];

    /// <summary>
    /// Makes <paramref name="centre"/> (header codes, already escaped) the centre of that header of the sheet's (the stored
    /// file keeps its own), in the order the schema wants.
    /// </summary>
    private static void SetHeader(XElement headerFooter, string name, string centre)
    {
        var s = headerFooter.Name.Namespace;
        if (headerFooter.Element(s + name) is { } existing)
        {
            existing.Value = Compose(existing.Value, centre);
            return;
        }
        var order = Array.IndexOf(HeaderFooterOrder, name);
        var next = headerFooter.Elements().FirstOrDefault(e => Array.IndexOf(HeaderFooterOrder, e.Name.LocalName) > order);
        var element = new XElement(s + name, Compose(null, centre));
        if (next is null) headerFooter.Add(element);
        else next.AddBeforeSelf(element);
    }

    // ---- package plumbing ----

    /// <summary>The part the package's <c>_rels/.rels</c> names as its office document.</summary>
    private static string? MainPart(ZipArchive zip)
        => Load(zip, "_rels/.rels")?.Root?.Elements(PackageRels + "Relationship")
            .FirstOrDefault(x => ((string?)x.Attribute("Type"))?.EndsWith("/officeDocument", StringComparison.Ordinal) == true)
            ?.Attribute("Target")?.Value.TrimStart('/');

    private static string RelsOf(string part)
    {
        var slash = part.LastIndexOf('/');
        return slash < 0 ? $"_rels/{part}.rels" : $"{part[..slash]}/_rels/{part[(slash + 1)..]}.rels";
    }

    private static string? Relationship(XDocument rels, string id)
        => rels.Root?.Elements(PackageRels + "Relationship")
            .FirstOrDefault(x => (string?)x.Attribute("Id") == id && (string?)x.Attribute("TargetMode") != "External")
            ?.Attribute("Target")?.Value;

    /// <summary>A relationship's target as a part name: from the package root when absolute, else beside the source part.</summary>
    private static string Resolve(string source, string target)
    {
        if (target.StartsWith('/')) return target.TrimStart('/');
        var parts = source.Split('/')[..^1].ToList();
        foreach (var segment in target.Split('/'))
        {
            if (segment == "..") { if (parts.Count > 0) parts.RemoveAt(parts.Count - 1); }
            else if (segment is not ("." or "")) parts.Add(segment);
        }
        return string.Join('/', parts);
    }

    private static ZipArchiveEntry? Find(ZipArchive zip, string name)
        => zip.Entries.FirstOrDefault(e => string.Equals(e.FullName.TrimStart('/'), name, StringComparison.OrdinalIgnoreCase));

    private static readonly XmlReaderSettings Safe = new() { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };

    /// <summary>The part as XML, null when absent; one that unpacks past <see cref="MaxPartBytes"/> fails the stamp.</summary>
    private static XDocument? Load(ZipArchive zip, string name)
    {
        if (Find(zip, name) is not { } entry) return null;
        // A part rewritten earlier in this stamp (a relationships or content-types part) has no length to ask; the read
        // below holds the limit either way.
        if (!WrittenHere(entry) && entry.Length > MaxPartBytes) throw new InvalidDataException($"The part {name} is too large to stamp.");
        using var buffer = new MemoryStream();
        using (var stream = entry.Open())
        {
            // Read no further than the limit whatever the entry claims about its size.
            var chunk = new byte[81920];
            int read;
            while ((read = stream.Read(chunk)) > 0)
            {
                buffer.Write(chunk, 0, read);
                if (buffer.Length > MaxPartBytes) throw new InvalidDataException($"The part {name} is too large to stamp.");
            }
        }
        buffer.Position = 0;
        using var reader = XmlReader.Create(buffer, Safe);
        return XDocument.Load(reader, LoadOptions.PreserveWhitespace);
    }

    private static bool WrittenHere(ZipArchiveEntry entry)
    {
        try
        {
            _ = entry.Length;
            return false;
        }
        catch (InvalidOperationException)
        {
            return true;
        }
    }

    private static void Save(ZipArchive zip, string name, XDocument document)
    {
        var existing = Find(zip, name);
        var entryName = existing?.FullName ?? name;
        existing?.Delete();
        using var stream = zip.CreateEntry(entryName, CompressionLevel.Optimal).Open();
        document.Save(stream, SaveOptions.DisableFormatting);
    }

    private static void AddOverride(ZipArchive zip, string partName, string contentType)
    {
        var types = Load(zip, "[Content_Types].xml") ?? throw new InvalidDataException("The package lists no content types.");
        types.Root!.Add(new XElement(ContentTypes + "Override", new XAttribute("PartName", partName),
            new XAttribute("ContentType", contentType)));
        Save(zip, "[Content_Types].xml", types);
    }

    private static string Unique(Func<string, bool> free, Func<string, string> name)
    {
        for (var n = 1; ; n++)
        {
            var candidate = name(n == 1 ? "" : n.ToString(CultureInfo.InvariantCulture));
            if (free(candidate)) return candidate;
        }
    }

    /// <summary>An OOXML on/off flag: present means on unless its value says off.</summary>
    private static bool IsOn(XElement? flag, XNamespace w)
        => flag is not null && IsOn(flag.Attribute(w + "val"), absentIsOn: true);

    private static bool IsOn(XAttribute? value, bool absentIsOn = false)
        => value is null ? absentIsOn : value.Value is "1" or "true" or "on";
}
