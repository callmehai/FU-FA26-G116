using System.Buffers.Binary;
using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Xml;
using System.Xml.Linq;
using TrustCabinet.Domain.Entities;
using TrustCabinet.Domain.Enums;
using TrustCabinet.Domain.Meetings;
using TrustCabinet.Domain.Participants;

namespace TrustCabinet.Domain.Documents;

public static class DocumentFileRules
{
    // Meeting decision 19/11/2026 (Khánh): 10 MB a file, 10 files and 100 MB an upload; before, 50 MB and 200 MB.
    public const long MaxFileBytes = 10L * 1024 * 1024;   // UC-36a, UC-39, NFR
    public const int MaxFiles = 10;                       // UC-36a, UC-36b, UC-39
    public const long MaxTotalBytes = 100L * 1024 * 1024; // UC-36a, UC-36b, UC-39
    public const int MaxFileNameLength = 255;
    public const int MaxFolderDepth = 5;                         // UC-37, UC-40b, UC-40c, UC-41a, UC-41b, UC-41c, UC-41d
    public const int MaxFolderNameLength = 400;                  // the column
    public const int MaxCommentLength = 4000;                    // the column

    public const string PdfContentType = "application/pdf";
    public const string DocxContentType = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";
    /// <summary>Excel workbook (SCRUM-285, review council 03/12/2026). Not .xls: a binary workbook can carry macros the
    /// server cannot rule out cheaply.</summary>
    public const string XlsxContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    /// <summary>The main part's declared type for each accepted package; macro-enabled and template types are absent,
    /// so a DOCM, XLSM, DOTX or XLTX is refused.</summary>
    private static readonly Dictionary<string, string> PackageMainContentTypes = new()
    {
        ["application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml"] = DocxContentType,
        ["application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"] = XlsxContentType,
    };
    /// <summary>Transitional, and ISO 29500 Strict (Word's "Strict Open XML Document").</summary>
    private static readonly string[] OfficeDocumentRelationships =
    [
        "http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument",
        "http://purl.oclc.org/ooxml/officeDocument/relationships/officeDocument",
    ];
    private static readonly XNamespace ContentTypesNamespace = "http://schemas.openxmlformats.org/package/2006/content-types";
    private static readonly XNamespace RelationshipsNamespace = "http://schemas.openxmlformats.org/package/2006/relationships";

    private static readonly byte[] PdfHeader = "%PDF-"u8.ToArray();
    /// <summary>How much whitespace may precede "%PDF-": tab, line feed, form feed, carriage return, space (the
    /// white-space characters of PDF 32000-1 §7.2.2 except NUL, which no text writer puts there).</summary>
    private const int MaxPdfLeadingWhitespace = 64;

    private static bool IsPdfWhitespace(byte b) => b is 0x09 or 0x0A or 0x0C or 0x0D or 0x20;
    private static readonly byte[] PdfEndOfFile = "%%EOF"u8.ToArray();
    private static readonly byte[] PdfStartXref = "startxref"u8.ToArray();
    /// <summary>Where a reader looks for the end of a PDF: Acrobat accepts <c>%%EOF</c> anywhere in the last 1024 bytes.</summary>
    private const int PdfTailBytes = 1024;
    private static readonly byte[] ZipHeader = [0x50, 0x4B, 0x03, 0x04];
    private static readonly byte[] EndOfCentralDirectory = [0x50, 0x4B, 0x05, 0x06];

    /// <summary>Plenty for any real [Content_Types].xml or _rels/.rels, small enough that a crafted one cannot balloon.</summary>
    private const int PackageXmlReadLimit = 1024 * 1024;

    /// <summary>
    /// A real DOCX or XLSX has a few dozen entries. ZipArchive loads the whole central directory into
    /// memory, so a crafted one packed with entries would cost many times its size per file.
    /// </summary>
    private const int MaxZipEntries = 5000;
    private const uint MaxCentralDirectoryBytes = 1024 * 1024;

    public static string StorageKey(Guid storedFileId) => $"stored-files/{storedFileId:D}";

    /// <summary>
    /// <c>&lt;title&gt; – dd/mm/yyyy</c> from the planned start in Vietnam time (UC-36a, ADR-0020 §7).
    /// Vietnam has no daylight saving, so a fixed +07:00 is exact.
    /// </summary>
    public static string UploadFolderName(Meeting meeting)
        => $"{meeting.Title} – {meeting.PlannedStartTime.ToOffset(TimeSpan.FromHours(7)).ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}";

    /// <summary>
    /// Who may upload right now: the meeting's current Chair or Secretary, until it ends (BR-070, BR-071) or is
    /// cancelled (BR-028).
    /// </summary>
    public static DocumentUploadFailure UploadAccess(Meeting? meeting, Guid actorId, bool actorActive)
    {
        if (!actorActive) return DocumentUploadFailure.Inactive;
        if (meeting is null || !MeetingReadPolicy.CanRead(meeting, actorId)) return DocumentUploadFailure.NotFound;
        if (!ParticipantRules.IsManager(meeting, actorId)) return DocumentUploadFailure.Forbidden;
        return meeting.Status switch
        {
            MeetingStatus.Ended => DocumentUploadFailure.Ended,
            MeetingStatus.Cancelled => DocumentUploadFailure.Cancelled,
            _ => DocumentUploadFailure.None,
        };
    }

    /// <summary>
    /// Checks the submission limits, then every file by its actual bytes (BR-069, UC-36a, UC-39, NFR,
    /// UC-36a, UC-36b, UC-39), and hashes what passes. Reports every bad file, not just the first. Streams must
    /// be seekable — ASP.NET Core buffers form files to disk, so they are. <paramref name="countPdfPages"/> parses a
    /// PDF. It has no default on purpose: the web app must pass one that runs <see cref="CountPdfPagesAsync"/> in a
    /// child process (ADR-0044), since a hostile PDF parsed in the server's own process can end it.
    /// </summary>
    public static async Task<DocumentUploadOutcome> ValidateAsync(IReadOnlyList<DocumentUploadCandidate> candidates,
        Func<Stream, CancellationToken, Task<int?>> countPdfPages, CancellationToken ct)
    {
        if (candidates.Count == 0)
            return new(DocumentUploadFailure.Invalid, Errors: new Dictionary<string, string[]> { ["files"] = ["Chưa chọn tệp nào."] });
        if (candidates.Count > MaxFiles || candidates.Sum(c => c.Length) > MaxTotalBytes)
            return new(DocumentUploadFailure.TooMany);

        var errors = new Dictionary<string, string[]>();
        var files = new List<DocumentUploadFile>();
        for (var index = 0; index < candidates.Count; index++)
        {
            var candidate = candidates[index];
            var name = NormalizeFileName(candidate.FileName);
            var label = name ?? $"Tệp thứ {index + 1}";
            string? problem = null;
            string? contentType = null;
            string? sha256 = null;
            int? pageCount = null;
            if (name is null) problem = "tên tệp không hợp lệ.";
            else if (candidate.Length == 0) problem = "tệp rỗng.";
            else if (candidate.Length > MaxFileBytes) problem = "tệp lớn hơn 10 MB.";
            else if (ExpectedContentType(name) is not { } expected) problem = "chỉ nhận tệp .pdf, .docx hoặc .xlsx.";
            else
            {
                await using var stream = candidate.OpenRead();
                contentType = await DetectContentTypeAsync(stream, ct);
                // The name must agree with the bytes: the file is downloaded under this name later,
                // and a PDF-looking HTML page must not come back as "x.html" from our origin.
                if (contentType != expected) problem = "không phải tệp PDF, DOCX hoặc XLSX hợp lệ.";
                else if (contentType == PdfContentType && (pageCount = await countPdfPages(stream, ct)) is null)
                    problem = "không phải tệp PDF, DOCX hoặc XLSX hợp lệ.";
                else
                {
                    stream.Position = 0;
                    sha256 = Convert.ToHexStringLower(await SHA256.HashDataAsync(stream, ct));
                }
            }

            if (problem is not null)
            {
                errors[$"files[{index}]"] = [$"{label}: {problem}"];
                continue;
            }

            files.Add(new(name!, contentType!, candidate.Length, sha256!, pageCount, candidate.OpenRead));
        }

        return errors.Count > 0 ? new(DocumentUploadFailure.Invalid, Errors: errors) : new(Files: files);
    }

    /// <summary>PDF, DOCX or XLSX from the bytes alone; null for anything else, including macro-enabled
    /// documents and templates that share their zip layout, and zips too large to inspect safely.</summary>
    public static async Task<string?> DetectContentTypeAsync(Stream stream, CancellationToken ct)
    {
        if (!stream.CanSeek) throw new ArgumentException("The file stream must be seekable.", nameof(stream));
        stream.Position = 0;
        var head = new byte[MaxPdfLeadingWhitespace + PdfHeader.Length];
        var read = await stream.ReadAtLeastAsync(head, head.Length, throwOnEndOfStream: false, ct);
        // "%PDF-" at the start, after whitespace at most: some writers (CV builders, a few exporters) put a line break
        // first, and Acrobat, pdf.js and PdfPig all open those (Hải 20/11/2026). Anything else before it is still
        // refused — the spec tolerates junk there, but then any HTML page with "%PDF-" in a comment would pass as a PDF.
        var start = 0;
        while (start < read && start < MaxPdfLeadingWhitespace && IsPdfWhitespace(head[start])) start++;
        if (head.AsSpan(start, read - start).StartsWith(PdfHeader)) return PdfContentType;
        if (!head.AsSpan(0, read).StartsWith(ZipHeader) || !await CentralDirectoryIsSmallAsync(stream, ct)) return null;

        stream.Position = 0;
        try
        {
            // Opening a zip reads only its central directory; just the two package XML parts are inflated.
            using var zip = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
            // The main part is whichever the package relationship names (OPC), not always word/document.xml.
            var target = (string?)(await ReadPackageXmlAsync(zip, "_rels/.rels", ct))?.Root?
                .Elements(RelationshipsNamespace + "Relationship")
                .FirstOrDefault(e => e.Attribute("Type")?.Value is { } type && OfficeDocumentRelationships.Contains(type))?
                .Attribute("Target");
            if (target is null) return null;
            var partName = "/" + target.TrimStart('/');
            if (zip.GetEntry(partName[1..]) is null) return null;
            var types = (await ReadPackageXmlAsync(zip, "[Content_Types].xml", ct))?.Root;
            if (types is null) return null;
            // The main part's own declaration, not any mention: a DOCM or XLSM declares a macro-enabled type here.
            // An Override for the part wins, else the Default for its extension — which is all
            // System.IO.Packaging writes.
            var extension = Path.GetExtension(partName).TrimStart('.');
            var declared = types.Elements(ContentTypesNamespace + "Override")
                    .FirstOrDefault(e => string.Equals((string?)e.Attribute("PartName"), partName, StringComparison.OrdinalIgnoreCase))
                ?? types.Elements(ContentTypesNamespace + "Default")
                    .FirstOrDefault(e => string.Equals((string?)e.Attribute("Extension"), extension, StringComparison.OrdinalIgnoreCase));
            return (string?)declared?.Attribute("ContentType") is { } main ? PackageMainContentTypes.GetValueOrDefault(main) : null;
        }
        catch (Exception ex) when (ex is InvalidDataException or XmlException)
        {
            return null;
        }
    }

    private static async Task<XDocument?> ReadPackageXmlAsync(ZipArchive zip, string entryName, CancellationToken ct)
    {
        if (zip.GetEntry(entryName) is not { } entry) return null;
        await using var content = entry.Open();
        var buffer = new byte[PackageXmlReadLimit];
        var length = await content.ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false, ct);
        // From the bytes, not a decoded string, so a BOM and the declared encoding are honoured
        // (Open XML SDK and System.IO.Packaging start these parts with a UTF-8 BOM). No DTDs: no
        // real package has one, and entity expansion is the classic way to balloon a parser.
        using var reader = XmlReader.Create(new MemoryStream(buffer, 0, length),
            new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit });
        return XDocument.Load(reader);
    }

    /// <summary>
    /// Reads the end-of-central-directory record (the last 22 bytes plus a comment of at most
    /// 64 KB) and refuses a directory too large to load. ZIP64 (0xFFFF entries) is refused too.
    /// </summary>
    private static async Task<bool> CentralDirectoryIsSmallAsync(Stream stream, CancellationToken ct)
    {
        const int recordLength = 22;
        var tail = (int)Math.Min(stream.Length, recordLength + ushort.MaxValue);
        if (tail < recordLength) return false;
        stream.Position = stream.Length - tail;
        var buffer = new byte[tail];
        await stream.ReadExactlyAsync(buffer, ct);
        var at = buffer.AsSpan(0, tail - recordLength + EndOfCentralDirectory.Length).LastIndexOf(EndOfCentralDirectory);
        if (at < 0) return false;
        var entries = BinaryPrimitives.ReadUInt16LittleEndian(buffer.AsSpan(at + 10));
        var size = BinaryPrimitives.ReadUInt32LittleEndian(buffer.AsSpan(at + 12));
        return entries <= MaxZipEntries && size <= MaxCentralDirectoryBytes;
    }

    /// <summary>Whether a name keeps the extension of the bytes it stands for: a rename must not turn
    /// a PDF into "x.html", since the file is downloaded under that name (UC-40b).</summary>
    public static bool MatchesContentType(string fileName, string contentType) => ExpectedContentType(fileName) == contentType;

    private static string? ExpectedContentType(string fileName)
        => fileName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) ? PdfContentType
            : fileName.EndsWith(".docx", StringComparison.OrdinalIgnoreCase) ? DocxContentType
            : fileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase) ? XlsxContentType : null;

    /// <summary>The last path segment, trimmed; null when nothing usable is left.</summary>
    public static string? NormalizeFileName(string? fileName)
    {
        var name = fileName?.Split('/', '\\')[^1].Trim();
        return string.IsNullOrEmpty(name) || name.Length > MaxFileNameLength || name.Any(IsInvisible) ? null : name;
    }

    /// <summary>Control and format characters: a right-to-left override (U+202E) before "xcod.pdf" shows the name as "fdp.docx".</summary>
    public static bool IsInvisible(char c)
        => char.IsControl(c) || CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.Format;

    /// <summary>
    /// The pages of a PDF whose structure reads end to end, or null for one that does not: a header with nothing behind
    /// it, a broken cross-reference table, no page at all, or a password needed to open it. The server counts, so a
    /// client cannot store any page count it likes (ADR-0044). The tail is checked first: a file with megabytes of junk
    /// after its last <c>%%EOF</c> sends the parser on a byte-by-byte search for <c>startxref</c> that takes minutes,
    /// while one whose tail is in place but whose body is junk fails in well under a second. The parser recurses down the
    /// page tree and inflates streams without a cap, so a hostile file can overflow the stack or exhaust memory: call this
    /// only where that ends nothing but the caller (the web app's child process, or a test).
    /// </summary>
    public static async Task<int?> CountPdfPagesAsync(Stream stream, IPdfInspector inspector, CancellationToken ct)
    {
        if (!stream.CanSeek) throw new ArgumentException("The file stream must be seekable.", nameof(stream));
        var tail = new byte[(int)Math.Min(stream.Length, PdfTailBytes)];
        stream.Position = stream.Length - tail.Length;
        await stream.ReadExactlyAsync(tail, ct);
        if (tail.AsSpan().LastIndexOf(PdfEndOfFile) < 0 || tail.AsSpan().LastIndexOf(PdfStartXref) < 0) return null;

        stream.Position = 0;
        try
        {
            var pages = inspector.CountPages(stream);
            return pages > 0 ? pages : null;
        }
        catch (Exception ex) when (ex is not (OperationCanceledException or OutOfMemoryException))
        {
            // The parser's own exceptions and whatever else a malformed file shakes out of it: not a PDF we can show.
            return null;
        }
    }
}
