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

namespace TrustCabinet.Infrastructure.Documents;

/// <summary>
/// Stamps a downloaded copy with who took it (SCRUM-286, ADR-0103), from libraries the backend already has:
/// <list type="bullet">
/// <item>PDF: QuestPDF draws one page of diagonal lines, and its qpdf (<see cref="DocumentOperation"/>) lays that page
/// over every page of the file, scaled to fit.</item>
/// <item>DOCX: Word's own kind of watermark, a VML text shape behind the page, in every header the file uses, plus a
/// header of its own for the first section when that section has none.</item>
/// <item>XLSX: Excel has no watermark, so the line goes in the page header of every sheet, where it prints.</item>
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

    /// <summary>The side of the square watermark page; square, so a portrait and a landscape page get the same size.</summary>
    private const float Side = 600;

    private static bool StampPdf(string input, string output, string text)
    {
        var layer = Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(layer, WatermarkPage(text));
            DocumentOperation.LoadFile(input)
                // Page 1 only: a very long name wraps and can spill onto a second page of the layer.
                .OverlayFile(new DocumentOperation.LayerConfiguration { FilePath = layer, SourcePages = "1", RepeatSourcePages = "1" })
                .Save(output);
            return true;
        }
        finally
        {
            File.Delete(layer);
        }
    }

    /// <summary>Seven lines of <paramref name="text"/> across a transparent square, turned 35° about its centre.</summary>
    internal static byte[] WatermarkPage(string text)
    {
        // Also registers the embedded Liberation Serif, which covers Vietnamese, and turns system fonts off.
        var line = MinutesPdf.Clean(text);
        const float band = 900;
        return QuestPDF.Fluent.Document.Create(document => document.Page(page =>
        {
            page.Size(new PageSize(Side, Side));
            page.Margin(0);
            page.PageColor(Colors.Transparent);
            page.Content()
                .OffsetX(Side / 2).OffsetY(Side / 2).Rotate(-35)
                .OffsetX(-band / 2).OffsetY(-band / 2)
                .Unconstrained().Width(band).Height(band)
                .AlignMiddle()
                .Column(column =>
                {
                    column.Spacing(90);
                    for (var i = 0; i < 7; i++)
                        column.Item().AlignCenter().Text(line).FontFamily("Liberation Serif").FontSize(18)
                            .FontColor(Color.FromHex("#4D808080"));
                });
        })).GeneratePdf();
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

        var shapes = 0;
        var headerIds = sections.SelectMany(s => s.Elements(w + "headerReference"))
            .Select(h => (string?)h.Attribute(r + "id")).OfType<string>().Distinct();
        foreach (var id in headerIds)
        {
            if (Relationship(rels, id) is not { } target || Load(zip, Resolve(main, target)) is not { Root: { } header } part)
                continue;
            var paragraph = header.Elements(w + "p").FirstOrDefault();
            var shape = WordWatermark(w, text, ++shapes);
            if (paragraph is null) header.AddFirst(new XElement(w + "p", shape));
            else if (paragraph.Element(w + "pPr") is { } properties) properties.AddAfterSelf(shape);
            else paragraph.AddFirst(shape);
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
                new XElement(w + "p", WordWatermark(w, text, ++shapes)))));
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
    /// The run Word writes for a text watermark (Design → Watermark): a VML WordArt shape, half-transparent silver, turned
    /// 45° and centred on the page, behind the text. Its box keeps the line's proportions, since the text is stretched to fit.
    /// </summary>
    private static XElement WordWatermark(XNamespace w, string text, int number)
    {
        const double width = 560;
        var height = Math.Clamp(width / Math.Max(1, text.Length * 0.55), 12, 60);
        var style = string.Create(CultureInfo.InvariantCulture,
            $"position:absolute;margin-left:0;margin-top:0;width:{width}pt;height:{height:0.#}pt;rotation:315;z-index:-251651072;mso-position-horizontal:center;mso-position-horizontal-relative:margin;mso-position-vertical:center;mso-position-vertical-relative:margin");
        return new XElement(w + "r",
            new XElement(w + "rPr", new XElement(w + "noProof")),
            new XElement(w + "pict",
                XElement.Parse($"""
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
                    """),
                new XElement(V + "shape",
                    // Declared here so an existing header that lacks them still gets Word's usual prefixes.
                    new XAttribute(XNamespace.Xmlns + "v", V), new XAttribute(XNamespace.Xmlns + "o", O),
                    new XAttribute(XNamespace.Xmlns + "w10", W10),
                    new XAttribute("id", $"TrustCabinetWatermark{number}"), new XAttribute("type", "#_x0000_t136"),
                    new XAttribute("style", style), new XAttribute(O + "allowincell", "f"),
                    new XAttribute("fillcolor", "silver"), new XAttribute("stroked", "f"),
                    new XElement(V + "fill", new XAttribute("opacity", ".5")),
                    new XElement(V + "textpath", new XAttribute("style", "font-family:\"Arial\";font-size:1pt"),
                        new XAttribute("string", text)),
                    new XElement(W10 + "wrap", new XAttribute("anchorx", "margin"), new XAttribute("anchory", "margin")))));
    }

    private static bool EvenAndOddHeaders(ZipArchive zip, string main, XDocument rels, XNamespace w)
    {
        var settings = rels.Root?.Elements(PackageRels + "Relationship")
            .FirstOrDefault(x => ((string?)x.Attribute("Type"))?.EndsWith("/settings", StringComparison.Ordinal) == true);
        return settings?.Attribute("Target")?.Value is { } target
            && Load(zip, Resolve(main, target))?.Root?.Element(w + "evenAndOddHeaders") is { } flag && IsOn(flag, w);
    }

    /// <summary>
    /// The line is the centre of the page header of every worksheet and chartsheet (and of the even and first-page headers
    /// it uses); the header's left and right sections stay.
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
            SetHeader(headerFooter, "oddHeader", text);
            if (IsOn(headerFooter.Attribute("differentOddEven"))) SetHeader(headerFooter, "evenHeader", text);
            if (IsOn(headerFooter.Attribute("differentFirst"))) SetHeader(headerFooter, "firstHeader", text);
            Save(zip, path, part);
            stamped++;
        }
        return stamped > 0;
    }

    /// <summary>
    /// A header with <paramref name="text"/> as its centre section: the left and right sections of <paramref name="header"/>
    /// stay while they fit beside it in Excel's 255 characters, else the line wins. "&amp;" starts a code in a header, so the
    /// line's own are doubled, and a cut never leaves half of a doubled one.
    /// </summary>
    internal static string Header(string? header, string text)
    {
        var (left, right) = Sides(header ?? "");
        if (left.Length > 0) left = "&L" + left;
        if (right.Length > 0) right = "&R" + right;
        var escaped = text.Replace("&", "&&", StringComparison.Ordinal);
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

    /// <summary>Puts the line in that header of the sheet's (the stored file keeps its own), in the order the schema wants.</summary>
    private static void SetHeader(XElement headerFooter, string name, string text)
    {
        var s = headerFooter.Name.Namespace;
        if (headerFooter.Element(s + name) is { } existing)
        {
            existing.Value = Header(existing.Value, text);
            return;
        }
        var order = Array.IndexOf(HeaderFooterOrder, name);
        var next = headerFooter.Elements().FirstOrDefault(e => Array.IndexOf(HeaderFooterOrder, e.Name.LocalName) > order);
        var element = new XElement(s + name, Header(null, text));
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
        if (entry.Length > MaxPartBytes) throw new InvalidDataException($"The part {name} is too large to stamp.");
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
