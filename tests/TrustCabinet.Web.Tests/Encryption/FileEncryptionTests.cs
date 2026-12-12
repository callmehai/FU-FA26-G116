using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using TrustCabinet.Application.Recordings;
using TrustCabinet.Infrastructure.Encryption;
using TrustCabinet.Infrastructure.Recordings;

namespace TrustCabinet.Web.Tests.Encryption;

/// <summary>ADR-0105 — files encrypted at rest: documents (chunked GCM), recordings (CTR), and the key itself.</summary>
public sealed class FileEncryptionTests : IDisposable
{
    private static readonly byte[] DocumentKey = TestEncryption.Keys.For(AtRestKeyRing.Documents);
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"tc-encryption-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    private static byte[] Bytes(int length)
    {
        var bytes = new byte[length];
        new Random(length).NextBytes(bytes);
        return bytes;
    }

    private static byte[] Encrypt(byte[] plain)
    {
        using var encrypted = new ChunkedFileCipher.EncryptingStream(new MemoryStream(plain), plain.Length, DocumentKey);
        using var output = new MemoryStream();
        encrypted.CopyTo(output);
        return output.ToArray();
    }

    private static async Task<byte[]> DecryptAsync(byte[] stored)
    {
        await using var plain = await ChunkedFileCipher.OpenReadAsync(new MemoryStream(stored), DocumentKey, CancellationToken.None);
        using var output = new MemoryStream();
        await plain.CopyToAsync(output);
        return output.ToArray();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(ChunkedFileCipher.ChunkSize - 1)]
    [InlineData(ChunkedFileCipher.ChunkSize)]
    [InlineData(ChunkedFileCipher.ChunkSize + 1)]
    [InlineData(3 * ChunkedFileCipher.ChunkSize + 777)]
    public async Task A_document_comes_back_whole_and_is_stored_unreadable(int length)
    {
        var plain = Bytes(length);
        var stored = Encrypt(plain);

        Assert.Equal(ChunkedFileCipher.CipherLength(length), stored.Length);
        Assert.True(FileCipherHeader.StartsWithMagic(stored));
        if (length >= 64) Assert.Equal(-1, stored.AsSpan().IndexOf(plain.AsSpan(0, 64)));
        Assert.Equal(plain, await DecryptAsync(stored));
    }

    [Fact]
    public async Task A_document_stored_before_encryption_is_read_as_it_is()
    {
        var pdf = Encoding.ASCII.GetBytes("%PDF-1.7 a document stored before ADR-0105");
        Assert.Equal(pdf, await DecryptAsync(pdf));
        Assert.Equal("%PD"u8.ToArray(), await DecryptAsync("%PD"u8.ToArray()));
    }

    [Fact]
    public async Task A_changed_dropped_or_reordered_chunk_does_not_decrypt()
    {
        var stored = Encrypt(Bytes(2 * ChunkedFileCipher.ChunkSize + 10));
        var chunk = ChunkedFileCipher.ChunkSize + ChunkedFileCipher.TagSize;

        var flipped = stored.ToArray();
        flipped[ChunkedFileCipher.HeaderSize + 5] ^= 1;
        await Assert.ThrowsAnyAsync<CryptographicException>(() => DecryptAsync(flipped));

        var cut = stored[..^(10 + ChunkedFileCipher.TagSize)];
        await Assert.ThrowsAnyAsync<EndOfStreamException>(() => DecryptAsync(cut));

        var swapped = stored.ToArray();
        stored.AsSpan(ChunkedFileCipher.HeaderSize, chunk).CopyTo(swapped.AsSpan(ChunkedFileCipher.HeaderSize + chunk));
        stored.AsSpan(ChunkedFileCipher.HeaderSize + chunk, chunk).CopyTo(swapped.AsSpan(ChunkedFileCipher.HeaderSize));
        await Assert.ThrowsAnyAsync<CryptographicException>(() => DecryptAsync(swapped));

        var longer = stored.ToArray();
        longer[14] ^= 1; // the plaintext length in the header
        await Assert.ThrowsAnyAsync<Exception>(() => DecryptAsync(longer));
    }

    [Fact]
    public void The_encrypting_stream_gives_the_same_bytes_when_read_again_from_anywhere()
    {
        // The S3 client reads a body once to sign it and again to send it.
        var plain = Bytes(ChunkedFileCipher.ChunkSize * 2 + 3);
        using var encrypted = new ChunkedFileCipher.EncryptingStream(new MemoryStream(plain), plain.Length, DocumentKey);
        var first = new byte[encrypted.Length];
        encrypted.ReadExactly(first);
        encrypted.Position = 0;
        var second = new byte[encrypted.Length];
        encrypted.ReadExactly(second);
        Assert.Equal(first, second);

        encrypted.Position = ChunkedFileCipher.HeaderSize + ChunkedFileCipher.ChunkSize + 100;
        var tail = new byte[200];
        encrypted.ReadExactly(tail);
        Assert.Equal(first.AsSpan((int)encrypted.Position - 200, 200).ToArray(), tail);
    }

    [Fact]
    public void A_recording_is_read_and_written_anywhere_like_the_plain_file()
    {
        // CTR: a seek for HTTP Range, a part written at its offset, a cut tail and a WAV header sealed after the fact.
        Directory.CreateDirectory(_root);
        var path = Path.Combine(_root, "take.wav");
        var key = TestEncryption.Keys.For(AtRestKeyRing.Recordings);
        var reference = new MemoryStream();
        var random = new Random(7);
        using (var file = CtrFileStream.Create(new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite), key))
        {
            foreach (var (offset, length) in new[] { (0, 100_000), (5, 3), (99_990, 30), (40_000, 70_000), (16, 16), (130_000, 1) })
            {
                var part = new byte[length];
                random.NextBytes(part);
                file.Position = offset;
                file.Write(part);
                reference.Position = offset;
                reference.Write(part);
            }
            // Cut, then grow: the grown tail reads as zeros, like the gap the write at 130 000 left.
            file.SetLength(120_000);
            reference.SetLength(120_000);
            file.SetLength(125_000);
            reference.SetLength(125_000);
            Assert.Equal(reference.Length, file.Length);
        }

        var onDisk = File.ReadAllBytes(path);
        Assert.Equal(reference.Length + CtrFileStream.HeaderSize, onDisk.Length);
        Assert.True(FileCipherHeader.StartsWithMagic(onDisk));
        Assert.Equal(-1, onDisk.AsSpan().IndexOf(reference.ToArray().AsSpan(1000, 64)));

        using var read = CtrFileStream.Open(new FileStream(path, FileMode.Open, FileAccess.Read), key);
        foreach (var (offset, length) in new[] { (0, 125_000), (17, 5), (65_535, 2), (119_999, 1), (124_999, 1) })
        {
            read.Position = offset;
            var bytes = new byte[length];
            read.ReadExactly(bytes);
            Assert.Equal(reference.ToArray().AsSpan(offset, length).ToArray(), bytes);
        }
    }

    [Fact]
    public async Task Recordings_are_encrypted_on_disk_and_play_back_through_the_store()
    {
        var storage = new LocalRecordingStorage(Options.Create(new RecordingOptions { StorageRoot = _root }), TestEncryption.Keys);
        var sound = Bytes(10_000);
        var (path, size) = await storage.SaveAsync(new MemoryStream(sound), ".wav", 1_000_000, CancellationToken.None);

        Assert.Equal(sound.Length, size);
        var raw = File.ReadAllBytes(Path.Combine(_root, path));
        Assert.True(FileCipherHeader.StartsWithMagic(raw));
        Assert.Equal(-1, raw.AsSpan().IndexOf(sound.AsSpan(0, 64)));

        await using (var played = storage.OpenRead(path))
        {
            Assert.Equal(sound.Length, played.Length);
            played.Position = 5000;
            var tail = new byte[5000];
            played.ReadExactly(tail);
            Assert.Equal(sound[5000..], tail);
        }

        // A take: written in parts, its tail cut, its header sealed, then cut and joined.
        var take = storage.Create(".wav");
        await storage.WriteAtAsync(take, 0, new MemoryStream(sound), long.MaxValue, CancellationToken.None);
        await storage.WriteAtAsync(take, 10_000, new MemoryStream(sound), long.MaxValue, CancellationToken.None);
        storage.Truncate(take, 15_000);
        storage.SealWav(take);
        await using (var sealedTake = storage.OpenRead(take))
        {
            var all = new byte[sealedTake.Length];
            sealedTake.ReadExactly(all);
            Assert.Equal(15_000, all.Length);
            Assert.Equal(14_992u, BitConverter.ToUInt32(all, 4));
            Assert.Equal(sound[44..], all[44..10_000]);
            Assert.Equal(sound[..5000], all[10_000..]);
        }
        var cut = await storage.CutAsync(take, 1000, 2000, CancellationToken.None);
        var joined = await storage.ConcatAsync(path, cut, 0, CancellationToken.None);
        await using var whole = storage.OpenRead(joined);
        Assert.Equal(10_000 + 13_000, whole.Length);
    }

    [Fact]
    public async Task A_recording_stored_before_encryption_is_read_and_appended_to_as_it_is()
    {
        Directory.CreateDirectory(Path.Combine(_root, "2026-11"));
        var legacy = "2026-11/old.wav";
        var sound = Bytes(4000);
        File.WriteAllBytes(Path.Combine(_root, legacy), sound);
        var storage = new LocalRecordingStorage(Options.Create(new RecordingOptions { StorageRoot = _root }), TestEncryption.Keys);

        await storage.WriteAtAsync(legacy, 4000, new MemoryStream(sound), long.MaxValue, CancellationToken.None);

        Assert.Equal([.. sound, .. sound], File.ReadAllBytes(Path.Combine(_root, legacy)));
        await using var read = storage.OpenRead(legacy);
        Assert.Equal(8000, read.Length);
    }

    [Fact]
    public void The_key_is_required_outside_development_and_derived_only_in_it()
    {
        static IConfiguration Settings(string? key) => new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Authentication:SigningKey"] = "khoa-ky-chi-dung-trong-test-du-32-ky-tu", [AtRestKeyRing.KeySetting] = key,
        }).Build();

        Assert.Contains("ENCRYPTION_KEY", Assert.Throws<InvalidOperationException>(
            () => AtRestKeyRing.FromConfiguration(Settings(null), development: false)).Message);
        Assert.Throws<InvalidOperationException>(() => AtRestKeyRing.FromConfiguration(Settings("không phải base64"), false));
        Assert.Throws<InvalidOperationException>(() => AtRestKeyRing.FromConfiguration(Settings(Convert.ToBase64String(new byte[16])), false));

        var derived = AtRestKeyRing.FromConfiguration(Settings(null), development: true);
        Assert.False(derived.SameAs(TestEncryption.Keys));
        Assert.True(AtRestKeyRing.FromConfiguration(Settings(TestEncryption.Key), false).SameAs(TestEncryption.Keys));
        Assert.NotEqual(TestEncryption.Keys.For(AtRestKeyRing.Documents), TestEncryption.Keys.For(AtRestKeyRing.Recordings));
    }

    [Fact]
    public void The_app_refuses_to_start_outside_development_without_the_key()
    {
        using var factory = new KeylessFactory();
        var error = Assert.ThrowsAny<Exception>(() => factory.Server);
        Assert.Contains(AtRestKeyRing.KeySetting, error.ToString());
    }

    private sealed class KeylessFactory : TrustCabinetApiFactory
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.UseEnvironment("Staging");
            builder.UseSetting(AtRestKeyRing.KeySetting, "");
        }
    }
}
