using System.Diagnostics;
using System.Globalization;

namespace TrustCabinet.Web;

/// <summary>
/// ADR-0044: work on a file a user sent runs in a child process of this same app, never in the server's own. A crash
/// there (a stack overflow in a parser, a fault in qpdf's native code), the memory cap or the time limit each end only
/// the child. <see cref="PdfPageCounter"/> and <see cref="DocumentStamper"/> start it; <c>Program</c> reads the argument.
/// </summary>
public static class ChildProcess
{
    /// <summary>How much of the child's stderr the log keeps when it dies: enough to tell a crash from a missing host.</summary>
    private const int StderrLogChars = 1000;

    /// <summary>
    /// Runs this app with <paramref name="arguments"/> and returns its exit code and trimmed standard output, or null when
    /// it ran past <paramref name="limit"/> and was killed. A child that cannot be started throws: a server fault, not
    /// the file's. Exit codes other than 0 and 2 (the child's own "the file is refused") are logged with its stderr.
    /// </summary>
    public static async Task<(int ExitCode, string Output)?> RunAsync(IReadOnlyList<string> arguments, long heapLimitBytes,
        TimeSpan limit, ILogger logger, CancellationToken ct)
    {
        var (host, apphost) = Host();
        var start = new ProcessStartInfo(host)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        // This assembly, run as an app of its own: the same build, so the same libraries and the same rules. The app's own
        // executable needs no assembly path; the dotnet host does.
        if (!apphost) start.ArgumentList.Add(typeof(ChildProcess).Assembly.Location);
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        start.Environment["DOTNET_GCHeapHardLimit"] = "0x" + heapLimitBytes.ToString("X", CultureInfo.InvariantCulture);

        using var child = Process.Start(start) ?? throw new InvalidOperationException($"Could not start {arguments[0]}.");
        var output = child.StandardOutput.ReadToEndAsync(ct);
        var error = child.StandardError.ReadToEndAsync(ct);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(limit);
        try
        {
            await child.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            child.Kill(entireProcessTree: true);
            ct.ThrowIfCancellationRequested();
            logger.LogWarning("{Child} ran past {Limit} and was killed; the file is refused.", arguments[0], limit);
            return null;
        }
        // Anything but 0 and 2 is a crash, the memory cap, or a host that could not run the app at all — which would
        // refuse every file, so it must show in the log.
        if (child.ExitCode is not (0 or 2))
        {
            var stderr = (await error).Trim();
            logger.LogWarning("{Child} exited with code {ExitCode}; the file is refused. stderr: {Stderr}", arguments[0],
                child.ExitCode, stderr.Length > StderrLogChars ? stderr[..StderrLogChars] + "…" : stderr);
        }
        return (child.ExitCode, (await output).Trim());
    }

    /// <summary>
    /// What to start: this app's own executable when it runs as one (<c>dotnet run</c>, a published apphost), else the
    /// dotnet host running us (the container), else the SDK's (tests run under testhost). Only the last needs PATH.
    /// </summary>
    private static (string Host, bool Apphost) Host()
    {
        var running = Environment.ProcessPath;
        var name = running is null ? null : Path.GetFileNameWithoutExtension(running);
        if (string.Equals(name, typeof(ChildProcess).Assembly.GetName().Name, StringComparison.OrdinalIgnoreCase))
            return (running!, true);
        if (string.Equals(name, "dotnet", StringComparison.OrdinalIgnoreCase)) return (running!, false);
        return (Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") is { Length: > 0 } sdk ? sdk : "dotnet", false);
    }
}
