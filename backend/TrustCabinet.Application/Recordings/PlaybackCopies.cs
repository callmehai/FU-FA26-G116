using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace TrustCabinet.Application.Recordings;

/// <summary>
/// ADR-0094 — the light copies recordings are played from: asked for when someone opens a recording to listen, made one at
/// a time by <c>PlaybackCopyWorker</c>, so ffmpeg never runs inside a request.
/// </summary>
public interface IPlaybackCopies
{
    /// <summary>Whether <paramref name="file"/> plays from a copy that is ready; when it needs one that is not, asks for it.</summary>
    PlaybackCopyState Check(StoredRecordingFile file);

    /// <summary>Makes the oldest copy asked for; false when none is waiting.</summary>
    Task<bool> MakeNextAsync(CancellationToken ct);
}

public enum PlaybackCopyState
{
    /// <summary>The file is played as it is stored (already compressed, or no converter).</summary>
    NotNeeded,
    Ready,
    Preparing,
}

/// <summary>
/// One for the whole server: the queue lives in memory. A copy lost with a restart is asked for again the next time someone
/// opens the recording, and a copy already made is found on disk.
/// </summary>
public sealed class PlaybackCopies(IPlaybackCopyStore copies, IRecordingStorage storage, IAudioTranscoder transcoder,
    TimeProvider clock, IOptions<RecordingOptions> options, ILogger<PlaybackCopies> logger) : IPlaybackCopies
{
    /// <summary>A file that could not be converted is not tried again before this: it is played as stored meanwhile.</summary>
    internal static readonly TimeSpan RetryAfter = TimeSpan.FromHours(1);

    private readonly ConcurrentQueue<string> _waiting = new();
    private readonly ConcurrentDictionary<string, byte> _queued = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, DateTimeOffset> _failed = new(StringComparer.Ordinal);

    public PlaybackCopyState Check(StoredRecordingFile file)
    {
        if (!RecordingRules.NeedsPlaybackCopy(file.ContentType)) return PlaybackCopyState.NotNeeded;
        if (copies.HasFresh(file.StoragePath)) return PlaybackCopyState.Ready;
        if (_failed.TryGetValue(file.StoragePath, out var at) && clock.GetUtcNow() - at < RetryAfter)
            return PlaybackCopyState.NotNeeded;
        if (_queued.TryAdd(file.StoragePath, 0)) _waiting.Enqueue(file.StoragePath);
        return PlaybackCopyState.Preparing;
    }

    public async Task<bool> MakeNextAsync(CancellationToken ct)
    {
        if (!_waiting.TryDequeue(out var path)) return false;
        try
        {
            if (copies.HasFresh(path)) return true;
            if (!await transcoder.IsAvailableAsync(ct))
            {
                _failed[path] = clock.GetUtcNow();
                return true;
            }
            Stream source;
            try
            {
                source = storage.OpenRead(path);
            }
            catch (IOException)
            {
                return true; // replaced (a take appended, a take erased) or erased since it was asked for
            }
            await using var mp3 = await transcoder.OpenMp3Async(source, ct, options.Value.PlaybackKbps);
            await copies.SaveAsync(path, mp3, ct);
            _failed.TryRemove(path, out _);
        }
        catch (Exception ex) when (ex is AudioTranscodeException or IOException)
        {
            logger.LogError(ex, "Could not make the playback copy of {Path}", path);
            _failed[path] = clock.GetUtcNow();
        }
        finally
        {
            _queued.TryRemove(path, out _);
        }
        return true;
    }
}
