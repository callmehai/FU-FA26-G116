using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using TrustCabinet.Application.Recordings;
using TrustCabinet.Application.Tests.Fakes;

namespace TrustCabinet.Application.Tests.Recordings;

/// <summary>ADR-0094: the light copies a WAV is played from, asked for on opening and made one at a time.</summary>
public sealed class PlaybackCopiesTests
{
    private readonly FakePlaybackCopyStore _copies = new();
    private readonly FakeRecordingStorage _storage = new();
    private readonly FakeAudioTranscoder _transcoder = new();
    private readonly Clock _clock = new();

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now = new(2026, 11, 29, 20, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private PlaybackCopies Copies() => new(_copies, _storage, _transcoder, _clock, Options.Create(new RecordingOptions()),
        NullLogger<PlaybackCopies>.Instance);

    private StoredRecordingFile Wav()
    {
        var path = _storage.Create(".wav");
        _storage.Files[path] = [1, 2, 3, 4];
        return new(path, "audio/wav", "ghi-am-phong.wav");
    }

    [Fact]
    public async Task A_wav_is_asked_for_once_made_at_the_playback_bitrate_then_ready()
    {
        var copies = Copies();
        var wav = Wav();

        Assert.Equal(PlaybackCopyState.Preparing, copies.Check(wav));
        Assert.Equal(PlaybackCopyState.Preparing, copies.Check(wav));

        Assert.True(await copies.MakeNextAsync(CancellationToken.None));
        Assert.False(await copies.MakeNextAsync(CancellationToken.None)); // asked twice, made once
        Assert.Equal([1, 2, 3, 4], _copies.Copies[wav.StoragePath]);
        Assert.Equal(new RecordingOptions().PlaybackKbps, _transcoder.LastKbps);
        Assert.Equal(PlaybackCopyState.Ready, copies.Check(wav));
    }

    [Fact]
    public void A_compressed_upload_is_played_as_it_is()
    {
        var copies = Copies();
        Assert.Equal(PlaybackCopyState.NotNeeded, copies.Check(new("a.mp3", "audio/mpeg", "a.mp3")));
        Assert.Equal(PlaybackCopyState.NotNeeded, copies.Check(new("a.m4a", "audio/mp4", "a.m4a")));
    }

    [Fact]
    public async Task Without_a_converter_the_file_is_played_as_stored_and_tried_again_an_hour_later()
    {
        var copies = Copies();
        var wav = Wav();
        _transcoder.Available = false;
        copies.Check(wav);
        await copies.MakeNextAsync(CancellationToken.None);

        Assert.Empty(_copies.Copies);
        Assert.Equal(PlaybackCopyState.NotNeeded, copies.Check(wav));

        _transcoder.Available = true;
        _clock.Now += PlaybackCopies.RetryAfter;
        Assert.Equal(PlaybackCopyState.Preparing, copies.Check(wav));
        await copies.MakeNextAsync(CancellationToken.None);
        Assert.Equal(PlaybackCopyState.Ready, copies.Check(wav));
    }

    [Fact]
    public async Task A_file_replaced_before_its_turn_is_skipped()
    {
        // A take appended moves the recording to a new file and deletes the old one.
        var copies = Copies();
        var wav = Wav();
        copies.Check(wav);
        _storage.Files.Remove(wav.StoragePath);

        Assert.True(await copies.MakeNextAsync(CancellationToken.None));
        Assert.Empty(_copies.Copies);
    }
}
