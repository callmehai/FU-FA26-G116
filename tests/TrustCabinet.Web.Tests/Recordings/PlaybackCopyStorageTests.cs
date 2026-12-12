using Microsoft.Extensions.Options;
using TrustCabinet.Application.Recordings;
using TrustCabinet.Infrastructure.Recordings;

namespace TrustCabinet.Web.Tests.Recordings;

/// <summary>ADR-0094: a light copy on disk lives and goes with the file it was made from.</summary>
public sealed class PlaybackCopyStorageTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"tc-copies-{Guid.NewGuid():N}");
    private readonly LocalRecordingStorage _storage;

    public PlaybackCopyStorageTests()
    {
        _storage = new LocalRecordingStorage(Options.Create(new RecordingOptions { StorageRoot = _root }), TestEncryption.Keys);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    private async Task<string> Wav()
    {
        var (path, _) = await _storage.SaveAsync(new MemoryStream([.. "RIFF"u8, 0, 0, 0, 0]), ".wav", 1000, CancellationToken.None);
        return path;
    }

    private static DateTimeOffset Later => DateTimeOffset.UtcNow.AddHours(1);

    [Fact]
    public async Task A_copy_opens_only_while_it_is_newer_than_its_file()
    {
        var wav = await Wav();
        Assert.Null(_storage.OpenFresh(wav));

        await _storage.SaveAsync(wav, new MemoryStream("ID3"u8.ToArray()), CancellationToken.None);
        await using (var copy = _storage.OpenFresh(wav))
            Assert.Equal("ID3"u8.ToArray(), ReadAll(copy!));

        // Rewritten in place after the copy was made (a combined recording rebuilt): the copy is stale.
        File.SetLastWriteTimeUtc(Path.Combine(_root, wav), DateTime.UtcNow.AddMinutes(5));
        Assert.False(_storage.HasFresh(wav));
        Assert.Null(_storage.OpenFresh(wav));
    }

    [Fact]
    public async Task Deleting_a_file_deletes_its_copy()
    {
        var wav = await Wav();
        await _storage.SaveAsync(wav, new MemoryStream("ID3"u8.ToArray()), CancellationToken.None);
        Assert.Equal(2, Directory.GetFiles(_root, "*", SearchOption.AllDirectories).Length);

        _storage.Delete(wav);
        Assert.Empty(Directory.GetFiles(_root, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task The_orphan_sweep_is_shown_a_copy_only_once_its_file_is_gone()
    {
        var kept = await Wav();
        var gone = await Wav();
        await _storage.SaveAsync(kept, new MemoryStream("ID3"u8.ToArray()), CancellationToken.None);
        await _storage.SaveAsync(gone, new MemoryStream("ID3"u8.ToArray()), CancellationToken.None);
        File.Delete(Path.Combine(_root, gone)); // as if removed outside the app: its copy is an orphan

        var listed = _storage.ListWrittenBefore(Later).Select(f => f.StoragePath).ToList();
        Assert.Contains(kept, listed);
        Assert.Contains($"playback/{gone}.mp3", listed);
        Assert.DoesNotContain($"playback/{kept}.mp3", listed);

        // The sweep deletes what no row names: the orphan copy alone, not the kept file's.
        _storage.Delete($"playback/{gone}.mp3");
        Assert.True(_storage.HasFresh(kept));
    }

    private static byte[] ReadAll(Stream stream)
    {
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }
}
