using TrustCabinet.Application.Recordings;
using TrustCabinet.Domain.Enums;

namespace TrustCabinet.Application.Tests.Recordings;

/// <summary>What an uploaded file must be before it is kept: its container, its name and its length.</summary>
public sealed class RecordingRulesTests
{
    private static byte[] Head(params object[] parts)
    {
        var bytes = new List<byte>();
        foreach (var part in parts)
            bytes.AddRange(part switch
            {
                string text => System.Text.Encoding.ASCII.GetBytes(text),
                byte[] raw => raw,
                _ => throw new ArgumentException("Unexpected part", nameof(parts)),
            });
        while (bytes.Count < RecordingRules.SignatureBytes) bytes.Add(0);
        return [.. bytes];
    }

    public static TheoryData<string, byte[]> Matching => new()
    {
        { "audio/mpeg", Head("ID3", new byte[] { 4, 0 }) },
        { "audio/mpeg", Head(new byte[] { 0xFF, 0xFB, 0x90 }) },
        { "audio/mp3", Head(new byte[] { 0xFF, 0xF3 }) },
        { "audio/aac", Head(new byte[] { 0xFF, 0xF1, 0x50 }) },
        { "audio/aac", Head("ADIF") },
        { "audio/mp4", Head(new byte[] { 0, 0, 0, 0x20 }, "ftypM4A ") },
        { "audio/x-m4a", Head(new byte[] { 0, 0, 0, 0x1C }, "ftypisom") },
        { "audio/wav", Head("RIFF", new byte[] { 0x24, 0, 0, 0 }, "WAVE") },
        { "audio/x-wav", Head("RIFF", new byte[4], "WAVE") },
        { "audio/webm", Head(new byte[] { 0x1A, 0x45, 0xDF, 0xA3 }) },
        { "video/webm", Head(new byte[] { 0x1A, 0x45, 0xDF, 0xA3 }) },
        { "audio/ogg", Head("OggS", new byte[] { 0, 2 }) },
    };

    [Theory]
    [MemberData(nameof(Matching))]
    public void A_file_that_opens_as_its_declared_container_passes(string contentType, byte[] header)
        => Assert.True(RecordingRules.HasAudioSignature(contentType, header));

    public static TheoryData<string, byte[]> Mismatched => new()
    {
        // A PDF renamed to .mp3, a text file renamed to .wav, an Ogg file sent as WebM, a WAV without its WAVE form.
        { "audio/mpeg", Head("%PDF-1.7") },
        { "audio/wav", Head("hello world") },
        { "audio/webm", Head("OggS") },
        { "audio/wav", Head("RIFF", new byte[4], "AVI ") },
        { "audio/mp4", Head("ID3") },
        { "audio/ogg", Head(new byte[] { 0x1A, 0x45, 0xDF, 0xA3 }) },
        // A type the upload does not take at all, whatever its bytes.
        { "text/plain", Head("OggS") },
        // Cut short before the signature ends.
        { "audio/wav", System.Text.Encoding.ASCII.GetBytes("RIF") },
    };

    [Theory]
    [MemberData(nameof(Mismatched))]
    public void A_file_whose_bytes_are_not_its_declared_container_is_refused(string contentType, byte[] header)
        => Assert.False(RecordingRules.HasAudioSignature(contentType, header));

    private static RecordingUpload Upload(string fileName = "phien-hop.wav", long? durationMs = 65_000)
        => new(fileName, "audio/wav", "2026-12/x.wav", 2048, RecordingSource.Upload, true, null, durationMs);

    [Theory]
    [InlineData("hop\u202Ewav.mp3")]
    [InlineData("hop\u200B.wav")]
    [InlineData("hop\n.wav")]
    [InlineData("hop\u0000.wav")]
    public void A_file_name_with_a_control_or_invisible_character_is_refused(string fileName)
        => Assert.True(RecordingRules.Validate(Upload(fileName)).ContainsKey("file"));

    [Fact]
    public void A_plain_vietnamese_file_name_passes()
        => Assert.Empty(RecordingRules.Validate(Upload("Phiên họp giao ban tháng 12.wav")));

    [Theory]
    [InlineData(0L)]
    [InlineData(-1L)]
    [InlineData(RecordingRules.MaxDurationMs + 1)]
    public void A_duration_outside_one_millisecond_to_a_day_is_refused(long durationMs)
        => Assert.Equal(["Thời lượng phải lớn hơn 0 và không quá 24 giờ."], RecordingRules.Validate(Upload(durationMs: durationMs))["durationMs"]);

    [Theory]
    [InlineData(1L)]
    [InlineData(RecordingRules.MaxDurationMs)]
    [InlineData(null)]
    public void A_duration_within_a_day_or_none_at_all_passes(long? durationMs)
        => Assert.Empty(RecordingRules.Validate(Upload(durationMs: durationMs)));
}
