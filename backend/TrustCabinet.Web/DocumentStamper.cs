using TrustCabinet.Application.Documents;

namespace TrustCabinet.Web;

/// <summary>
/// ADR-0103: the stamping of a meeting document's copy runs in a child process (<c>--stamp-document</c>,
/// <see cref="ChildProcess"/>), as the PDF check does (ADR-0044). A PDF is stamped by qpdf, native code inside QuestPDF:
/// a file that passed the upload check but makes qpdf crash would otherwise end the server at every open. In the child
/// a crash, the memory cap or the time limit each read as "cannot be stamped" (MSG487).
/// </summary>
public sealed class DocumentStamper(ILogger<DocumentStamper> logger) : IDocumentWatermarker
{
    public const string ChildArgument = "--stamp-document";

    /// <summary>A 10 MB, 300-page PDF stamps in a few seconds; this only stops a file built to hang qpdf.</summary>
    private static readonly TimeSpan TimeLimit = TimeSpan.FromSeconds(30);

    /// <summary>The child's GC heap cap: a DOCX or XLSX part is rewritten in memory, at most 64 MB unpacked.</summary>
    private const long HeapLimitBytes = 512L * 1024 * 1024;

    /// <summary>
    /// At most two stampings at once, so many readers downloading at once cannot take the server's memory. Only a download
    /// is stamped (ADR-0111): a meeting's readers opening its papers together never queue here.
    /// </summary>
    private static readonly SemaphoreSlim Slots = new(2);

    /// <summary>How long an open waits for a free slot; past this it answers "try again" rather than queue.</summary>
    private static readonly TimeSpan SlotWait = TimeSpan.FromSeconds(30);

    /// <summary>How much of the child's own log the server keeps when it refuses a file.</summary>
    private const int ReasonLogChars = 1000;

    public async Task<Stream?> StampAsync(Stream original, string contentType, string text, CancellationToken ct)
    {
        var input = Path.GetTempFileName();
        var output = Path.GetTempFileName();
        var handedOver = false;
        try
        {
            // A store that fails mid-read throws here: "try again" for the caller, not a file that cannot be stamped.
            await using (var copy = File.Create(input)) await original.CopyToAsync(copy, ct);
            // Thrown, not null: both slots busy is not the file's fault, so the caller answers "try again".
            if (!await Slots.WaitAsync(SlotWait, ct)) throw new TimeoutException("No document stamping slot came free in time.");
            (int ExitCode, string Output)? result;
            try
            {
                result = await ChildProcess.RunAsync([ChildArgument, contentType, input, output, text], HeapLimitBytes,
                    TimeLimit, logger, ct);
            }
            finally
            {
                Slots.Release();
            }
            if (result is (2, var reason))
                logger.LogWarning("Could not stamp a {ContentType} file: {Reason}", contentType,
                    reason.Length > ReasonLogChars ? reason[..ReasonLogChars] + "…" : reason);
            if (result is not (0, _)) return null;
            var stamped = new FileStream(output, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, 81920,
                FileOptions.Asynchronous | FileOptions.DeleteOnClose);
            handedOver = true;
            return stamped;
        }
        finally
        {
            File.Delete(input);
            if (!handedOver) File.Delete(output);
        }
    }

    /// <summary>
    /// The child's side: writes the stamped copy of <paramref name="input"/> to <paramref name="output"/> and exits 0, or
    /// exits 2 for a file that cannot be stamped, its reason in what <paramref name="watermarker"/> logged to stdout.
    /// </summary>
    public static async Task<int> RunAsChildAsync(string contentType, string input, string output, string text,
        IDocumentWatermarker watermarker)
    {
        await using var original = new FileStream(input, FileMode.Open, FileAccess.Read, FileShare.Read);
        await using var stamped = await watermarker.StampAsync(original, contentType, text, CancellationToken.None);
        if (stamped is null) return 2;
        await using var file = File.Create(output);
        await stamped.CopyToAsync(file);
        return 0;
    }
}
