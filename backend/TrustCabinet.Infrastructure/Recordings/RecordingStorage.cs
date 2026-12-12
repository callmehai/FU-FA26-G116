using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using TrustCabinet.Application.Recordings;
using TrustCabinet.Infrastructure.Encryption;

namespace TrustCabinet.Infrastructure.Recordings;

/// <summary>
/// Recordings on the local disk. Files are named by a fresh id, never by the uploaded name, so a client cannot
/// choose where its bytes land or overwrite someone else's.
/// <para>
/// A file's light copy (ADR-0094) is <c>playback/&lt;its path&gt;.mp3</c> under the same root, on the same volume.
/// Deleting the file deletes it, and the orphan sweep is shown a copy only once its file is gone.
/// </para>
/// <para>
/// ADR-0105 — every file written here is encrypted (<see cref="CtrFileStream"/>), the light copies and each sentence's
/// audio included; one stored before that is read, and written, as it is until <c>--encrypt-existing</c> rewrites it.
/// </para>
/// </summary>
public sealed class LocalRecordingStorage(IOptions<RecordingOptions> options, AtRestKeyRing keys) : IRecordingStorage, IPlaybackCopyStore
{
    internal const string CopyFolder = "playback";
    private const string CopySuffix = ".mp3";

    private readonly byte[] key = keys.For(AtRestKeyRing.Recordings);

    private string Root => Path.GetFullPath(options.Value.StorageRoot);

    /// <summary>A new file, encrypted from its first byte.</summary>
    private Stream CreateFile(string full)
        => CtrFileStream.Create(new FileStream(full, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 81920, true), key);

    /// <summary>An existing file, decrypted; read access is always taken, the header has to be read.</summary>
    private Stream OpenFile(string full, FileAccess access, FileShare share)
        => CtrFileStream.Open(new FileStream(full, FileMode.Open, access | FileAccess.Read, share, 81920, true), key);

    public async Task<(string StoragePath, long ByteSize)> SaveAsync(Stream content, string extension, long maxBytes,
        CancellationToken ct)
    {
        var relative = Path.Combine(DateTime.UtcNow.ToString("yyyy-MM"), $"{Guid.CreateVersion7():N}{extension}");
        var full = Resolve(relative);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        long total = 0;
        try
        {
            await using var file = CreateFile(full);
            var buffer = new byte[81920];
            int read;
            while ((read = await content.ReadAsync(buffer, ct)) > 0)
            {
                total += read;
                if (total > maxBytes) throw new RecordingTooLargeException();
                await file.WriteAsync(buffer.AsMemory(0, read), ct);
            }
        }
        catch
        {
            File.Delete(full);
            throw;
        }
        return (relative.Replace('\\', '/'), total);
    }

    public string Create(string extension)
    {
        var relative = Path.Combine(DateTime.UtcNow.ToString("yyyy-MM"), $"{Guid.CreateVersion7():N}{extension}");
        var full = Resolve(relative);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        using (CreateFile(full)) { }
        return relative.Replace('\\', '/');
    }

    public async Task<long> WriteAtAsync(string storagePath, long offset, Stream content, long maxBytes, CancellationToken ct)
    {
        await using var file = OpenFile(Resolve(storagePath), FileAccess.Write, FileShare.Read);
        file.Position = offset;
        var buffer = new byte[81920];
        long total = 0;
        int read;
        while ((read = await content.ReadAsync(buffer, ct)) > 0)
        {
            total += read;
            if (total > maxBytes) throw new RecordingTooLargeException();
            await file.WriteAsync(buffer.AsMemory(0, read), ct);
        }
        return total;
    }

    public void Truncate(string storagePath, long length)
    {
        using var file = OpenFile(Resolve(storagePath), FileAccess.Write, FileShare.Read);
        if (file.Length > length) file.SetLength(length);
    }

    public async Task<string> ConcatAsync(string first, string second, long skip, CancellationToken ct)
    {
        var relative = Create(Path.GetExtension(first));
        try
        {
            await using var target = OpenFile(Resolve(relative), FileAccess.Write, FileShare.None);
            await using (var head = OpenRead(first)) await head.CopyToAsync(target, ct);
            await using var tail = OpenRead(second);
            tail.Position = Math.Min(skip, tail.Length);
            await tail.CopyToAsync(target, ct);
        }
        catch
        {
            File.Delete(Resolve(relative));
            throw;
        }
        return relative;
    }

    public async Task<string> CutAsync(string source, long from, long length, CancellationToken ct)
    {
        var relative = Create(Path.GetExtension(source));
        try
        {
            await using var target = OpenFile(Resolve(relative), FileAccess.Write, FileShare.None);
            await using var input = OpenRead(source);
            await CopyRangeAsync(input, target, from, ct);
            input.Position = Math.Min(input.Length, from + length);
            await input.CopyToAsync(target, ct);
        }
        catch
        {
            File.Delete(Resolve(relative));
            throw;
        }
        return relative;
    }

    private static async Task CopyRangeAsync(Stream input, Stream target, long count, CancellationToken ct)
    {
        var buffer = new byte[81920];
        while (count > 0)
        {
            var read = await input.ReadAsync(buffer.AsMemory(0, (int)Math.Min(buffer.Length, count)), ct);
            if (read == 0) break;
            await target.WriteAsync(buffer.AsMemory(0, read), ct);
            count -= read;
        }
    }

    public void SealWav(string storagePath)
    {
        using var file = OpenFile(Resolve(storagePath), FileAccess.ReadWrite, FileShare.Read);
        if (file.Length < RecordingRules.WavHeaderBytes) return;
        Span<byte> size = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(size, (uint)Math.Min(uint.MaxValue, file.Length - 8));
        file.Position = 4;
        file.Write(size);
        BinaryPrimitives.WriteUInt32LittleEndian(size, (uint)Math.Min(uint.MaxValue, file.Length - RecordingRules.WavHeaderBytes));
        file.Position = 40;
        file.Write(size);
    }

    public Stream OpenRead(string storagePath) => OpenFile(Resolve(storagePath), FileAccess.Read, FileShare.ReadWrite);

    public void Delete(string storagePath)
    {
        if (string.IsNullOrEmpty(storagePath)) return;
        File.Delete(Resolve(storagePath));
        // File.Delete throws when the folder is missing, as playback/ is until a first copy is made.
        if (!IsCopy(storagePath) && Resolve(CopyOf(storagePath)) is var copy && File.Exists(copy)) File.Delete(copy);
    }

    public Stream? OpenFresh(string storagePath)
    {
        if (!HasFresh(storagePath)) return null;
        try
        {
            return OpenFile(Resolve(CopyOf(storagePath)), FileAccess.Read, FileShare.Read | FileShare.Delete);
        }
        catch (FileNotFoundException)
        {
            return null;
        }
    }

    public bool HasFresh(string storagePath)
    {
        var copy = new FileInfo(Resolve(CopyOf(storagePath)));
        var file = new FileInfo(Resolve(storagePath));
        // A file written after its copy was made (a combined recording rebuilt in place) is played as it is until a new copy is.
        return copy.Exists && file.Exists && copy.Length > 0 && copy.LastWriteTimeUtc >= file.LastWriteTimeUtc;
    }

    public async Task SaveAsync(string storagePath, Stream mp3, CancellationToken ct)
    {
        var target = Resolve(CopyOf(storagePath));
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        // Named so that, left behind by a crash, the orphan sweep finds no file it belongs to and removes it.
        var partial = Resolve(CopyOf($"{storagePath}.{Guid.NewGuid():N}.partial"));
        try
        {
            await using (var file = CreateFile(partial))
                await mp3.CopyToAsync(file, ct);
            File.Move(partial, target, overwrite: true);
        }
        catch
        {
            File.Delete(partial);
            throw;
        }
    }

    private static string CopyOf(string storagePath) => $"{CopyFolder}/{storagePath}{CopySuffix}";

    private static bool IsCopy(string storagePath) => storagePath.StartsWith(CopyFolder + "/", StringComparison.Ordinal);

    public IEnumerable<StoredAudioFile> ListWrittenBefore(DateTimeOffset cutoff)
    {
        var root = Root;
        if (!Directory.Exists(root)) yield break;
        var prefix = Path.EndsInDirectorySeparator(root) ? root : root + Path.DirectorySeparatorChar;
        var before = cutoff.UtcDateTime;
        var walk = new EnumerationOptions
        {
            RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint,
        };
        foreach (var path in Directory.EnumerateFiles(root, "*", walk))
        {
            var full = Path.GetFullPath(path);
            if (!full.StartsWith(prefix, StringComparison.Ordinal)) continue;
            var file = new FileInfo(full);
            if (file.LinkTarget is not null || file.LastWriteTimeUtc >= before) continue;
            var relative = Path.GetRelativePath(root, full).Replace('\\', '/');
            // A copy goes with its file (Delete); shown to the sweep only when that file is gone, as no row names it.
            if (IsCopy(relative) && relative.EndsWith(CopySuffix, StringComparison.Ordinal)
                && File.Exists(Resolve(relative[(CopyFolder.Length + 1)..^CopySuffix.Length]))) continue;
            yield return new(relative, file.Length);
        }
    }

    private string Resolve(string relative)
    {
        var full = Path.GetFullPath(Path.Combine(Root, relative));
        if (!full.StartsWith(Root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            throw new InvalidOperationException("Recording path escapes the storage root.");
        return full;
    }
}

/// <summary>
/// HMAC over "recording id + expiry", plus ".download" for a link that saves the file. The key is derived from the
/// token signing key with its own label, so the two can never be mistaken for each other and no extra secret has to
/// be configured.
/// </summary>
public sealed class RecordingPlaybackSigner(IOptions<RecordingOptions> options, byte[] signingKey) : IRecordingPlaybackSigner
{
    private readonly byte[] key = HKDF.DeriveKey(HashAlgorithmName.SHA256, signingKey, 32,
        info: Encoding.UTF8.GetBytes("trustcabinet/recording-playback/v1"));

    public RecordingPlayback Sign(Guid recordingId, DateTimeOffset now, bool download = false)
    {
        var expiresAt = now.AddMinutes(options.Value.PlaybackUrlMinutes);
        var expires = expiresAt.ToUnixTimeSeconds();
        return new($"/api/recordings/{recordingId:D}/audio?expires={expires}&signature={Mac(recordingId, expires, download)}"
            + (download ? "&download=1" : ""), DateTimeOffset.FromUnixTimeSeconds(expires));
    }

    public bool Verify(Guid recordingId, long expires, string signature, DateTimeOffset now, bool download = false)
    {
        if (expires < now.ToUnixTimeSeconds()) return false;
        var expected = Encoding.ASCII.GetBytes(Mac(recordingId, expires, download));
        return CryptographicOperations.FixedTimeEquals(expected, Encoding.ASCII.GetBytes(signature));
    }

    private string Mac(Guid recordingId, long expires, bool download)
        => Base64Url(HMACSHA256.HashData(key, Encoding.ASCII.GetBytes($"{recordingId:N}.{expires}{(download ? ".download" : "")}")));

    private static string Base64Url(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}

/// <summary>
/// The same kind of link for one sentence's audio from a per-mic meeting (ADR-0039). Its key has a label of its own,
/// so a recording's link can never open a sentence, nor the other way round. A sentence is never downloaded.
/// </summary>
public sealed class SpeechClipAudioSigner(IOptions<RecordingOptions> options, byte[] signingKey) : ISpeechClipAudioSigner
{
    private readonly byte[] key = HKDF.DeriveKey(HashAlgorithmName.SHA256, signingKey, 32,
        info: Encoding.UTF8.GetBytes("trustcabinet/speech-clip-audio/v1"));

    public RecordingPlayback Sign(Guid clipId, DateTimeOffset now)
    {
        var expires = now.AddMinutes(options.Value.PlaybackUrlMinutes).ToUnixTimeSeconds();
        return new($"/api/speech-clips/{clipId:D}/audio?expires={expires}&signature={Mac(clipId, expires)}",
            DateTimeOffset.FromUnixTimeSeconds(expires));
    }

    public bool Verify(Guid clipId, long expires, string signature, DateTimeOffset now)
        => expires >= now.ToUnixTimeSeconds() && CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(Mac(clipId, expires)), Encoding.ASCII.GetBytes(signature));

    private string Mac(Guid clipId, long expires)
        => Convert.ToBase64String(HMACSHA256.HashData(key, Encoding.ASCII.GetBytes($"{clipId:N}.{expires}")))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
