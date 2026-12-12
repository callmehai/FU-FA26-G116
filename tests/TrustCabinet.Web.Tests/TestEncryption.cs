using System.Runtime.CompilerServices;
using TrustCabinet.Infrastructure.Encryption;

namespace TrustCabinet.Web.Tests;

/// <summary>
/// ADR-0105 — the at-rest key of every test host (<see cref="TrustCabinetApiFactory"/> sets it) and of the contexts tests
/// build themselves to seed and check rows: one key, since the encrypted columns read it from one place per process.
/// </summary>
internal static class TestEncryption
{
    internal const string Key = "Y2hpLWR1bmctdHJvbmctdGVzdC1raG9hLTMyLWJ5dGU=";

    internal static readonly AtRestKeyRing Keys = new(Convert.FromBase64String(Key));

    // A test assembly, not a library others load: setting the key before any test runs is what it is for.
#pragma warning disable CA2255
    [ModuleInitializer]
#pragma warning restore CA2255
    internal static void Configure() => ColumnEncryption.Use(Keys);

    /// <summary>What a recording file on disk holds once opened, as the app reads it (encrypted or legacy).</summary>
    internal static byte[] ReadRecording(string fullPath)
    {
        using var stream = CtrFileStream.Open(File.OpenRead(fullPath), Keys.For(AtRestKeyRing.Recordings));
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }
}
