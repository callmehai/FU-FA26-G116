using System.Buffers;
using System.Buffers.Binary;
using System.Numerics;
using System.Security.Cryptography;

namespace TrustCabinet.Infrastructure.Encryption;

/// <summary>
/// ADR-0105 — a recording file on disk, encrypted with AES-256-CTR under a random IV in its header (magic, format, key
/// id, IV). Counter mode reads and writes any byte at any offset on its own, so everything the recording store does in
/// place keeps working through it: playing from a seek (HTTP Range), writing a part at its offset, cutting the tail, and
/// sealing a WAV header after the fact.
/// <para>
/// CTR does not authenticate: a flipped bit on disk flips the same bit of the sound. The aim here is that a copied
/// volume or backup cannot be listened to, which it gives; ADR-0105 records the trade. Rewriting the same offset with
/// other bytes reuses its keystream, which only the WAV header and a part sent again do, with the same or near-same
/// bytes.
/// </para>
/// </summary>
public sealed class CtrFileStream : Stream
{
    public const int HeaderSize = FileCipherHeader.MagicLength + 1 + 1 + 16;
    private const int Block = 16;
    private const int Window = 64 * 1024;

    private readonly FileStream inner;
    private readonly Aes aes;
    private readonly ulong ivHigh;
    private readonly ulong ivLow;

    private CtrFileStream(FileStream inner, byte[] key, ReadOnlySpan<byte> iv)
    {
        this.inner = inner;
        aes = Aes.Create();
        aes.Key = key;
        ivHigh = BinaryPrimitives.ReadUInt64BigEndian(iv);
        ivLow = BinaryPrimitives.ReadUInt64BigEndian(iv[8..]);
        inner.Position = HeaderSize;
    }

    /// <summary>Writes a fresh header to an empty file and returns it encrypted.</summary>
    public static Stream Create(FileStream file, byte[] key)
    {
        Span<byte> header = stackalloc byte[HeaderSize];
        FileCipherHeader.Magic.CopyTo(header);
        header[8] = FileCipherHeader.Ctr;
        header[9] = AtRestKeyRing.KeyId;
        RandomNumberGenerator.Fill(header[10..]);
        file.Position = 0;
        file.Write(header);
        return new CtrFileStream(file, key, header[10..]);
    }

    /// <summary>
    /// The file decrypted when it carries the header; as it is otherwise, a file stored before encryption, which is then
    /// also written as it is. The file must be open for reading. The returned stream owns it.
    /// </summary>
    public static Stream Open(FileStream file, byte[] key)
    {
        if (file.Length >= HeaderSize)
        {
            Span<byte> header = stackalloc byte[HeaderSize];
            file.Position = 0;
            file.ReadExactly(header);
            if (FileCipherHeader.StartsWithMagic(header))
            {
                if (header[8] != FileCipherHeader.Ctr || header[9] != AtRestKeyRing.KeyId)
                {
                    file.Dispose();
                    throw new CryptographicException("Unknown encrypted recording format or key.");
                }
                return new CtrFileStream(file, key, header[10..]);
            }
        }
        file.Position = 0;
        return file;
    }

    public static bool IsEncrypted(string path)
    {
        Span<byte> head = stackalloc byte[FileCipherHeader.MagicLength];
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        return file.Read(head) == head.Length && FileCipherHeader.StartsWithMagic(head);
    }

    public override bool CanRead => inner.CanRead;
    public override bool CanSeek => true;
    public override bool CanWrite => inner.CanWrite;
    public override long Length => inner.Length - HeaderSize;

    public override long Position
    {
        get => inner.Position - HeaderSize;
        set => inner.Position = (value >= 0 ? value : throw new ArgumentOutOfRangeException(nameof(value))) + HeaderSize;
    }

    public override long Seek(long offset, SeekOrigin origin) => origin switch
    {
        SeekOrigin.Begin => inner.Seek(offset + HeaderSize, SeekOrigin.Begin) - HeaderSize,
        SeekOrigin.Current => inner.Seek(offset, SeekOrigin.Current) - HeaderSize,
        _ => inner.Seek(offset, SeekOrigin.End) - HeaderSize,
    };

    public override void SetLength(long value)
    {
        if (value > Length) FillGap(value);
        else inner.SetLength(value + HeaderSize);
    }

    /// <summary>
    /// A plain file reads the gap left by writing or growing past its end as zeros; here those bytes on disk would decrypt to
    /// keystream, so the zeros are written encrypted first. No caller leaves a gap today (parts are taken in order): this keeps the
    /// stream's contract the one of a file.
    /// </summary>
    private void FillGap(long until)
    {
        var end = Length;
        if (until <= end) return;
        var resume = inner.Position;
        inner.Position = end + HeaderSize;
        var zeros = new byte[Math.Min(until - end, Window)];
        for (var left = until - end; left > 0; left -= zeros.Length)
            Write(zeros.AsSpan(0, (int)Math.Min(left, zeros.Length)));
        inner.Position = resume;
    }

    public override void Flush() => inner.Flush();

    public override Task FlushAsync(CancellationToken ct) => inner.FlushAsync(ct);

    public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

    public override int Read(Span<byte> buffer)
    {
        var at = Position;
        var read = inner.Read(buffer);
        Apply(buffer[..read], at);
        return read;
    }

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken ct)
        => ReadAsync(buffer.AsMemory(offset, count), ct).AsTask();

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default)
    {
        var at = Position;
        var read = await inner.ReadAsync(buffer, ct);
        Apply(buffer.Span[..read], at);
        return read;
    }

    public override void Write(byte[] buffer, int offset, int count) => Write(buffer.AsSpan(offset, count));

    public override void Write(ReadOnlySpan<byte> buffer)
    {
        FillGap(Position);
        var rented = ArrayPool<byte>.Shared.Rent(Math.Min(buffer.Length, Window));
        try
        {
            while (!buffer.IsEmpty)
            {
                var n = Math.Min(buffer.Length, rented.Length);
                buffer[..n].CopyTo(rented);
                Apply(rented.AsSpan(0, n), Position);
                inner.Write(rented, 0, n);
                buffer = buffer[n..];
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(rented, clearArray: true);
        }
    }

    public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken ct)
        => WriteAsync(buffer.AsMemory(offset, count), ct).AsTask();

    public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken ct = default)
    {
        FillGap(Position);
        var rented = ArrayPool<byte>.Shared.Rent(Math.Min(buffer.Length, Window));
        try
        {
            while (!buffer.IsEmpty)
            {
                var n = Math.Min(buffer.Length, rented.Length);
                buffer.Span[..n].CopyTo(rented);
                Apply(rented.AsSpan(0, n), Position);
                await inner.WriteAsync(rented.AsMemory(0, n), ct);
                buffer = buffer[n..];
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(rented, clearArray: true);
        }
    }

    /// <summary>XORs <paramref name="data"/>, which sits at <paramref name="at"/> in the plaintext, with the keystream.</summary>
    private void Apply(Span<byte> data, long at)
    {
        if (data.IsEmpty) return;
        var counters = ArrayPool<byte>.Shared.Rent(Window + Block);
        var stream = ArrayPool<byte>.Shared.Rent(Window + Block);
        try
        {
            while (!data.IsEmpty)
            {
                var skip = (int)(at % Block);
                var n = Math.Min(data.Length, Window);
                var blocks = (skip + n + Block - 1) / Block;
                var first = (ulong)(at / Block);
                for (var i = 0; i < blocks; i++)
                {
                    var low = ivLow + first + (ulong)i;
                    // Carry into the high half when the low one wraps.
                    var high = ivHigh + (low < ivLow ? 1UL : 0UL);
                    BinaryPrimitives.WriteUInt64BigEndian(counters.AsSpan(i * Block), high);
                    BinaryPrimitives.WriteUInt64BigEndian(counters.AsSpan(i * Block + 8), low);
                }
                aes.EncryptEcb(counters.AsSpan(0, blocks * Block), stream.AsSpan(0, blocks * Block), PaddingMode.None);
                Xor(data[..n], stream.AsSpan(skip, n));
                data = data[n..];
                at += n;
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(counters);
            ArrayPool<byte>.Shared.Return(stream, clearArray: true);
        }
    }

    private static void Xor(Span<byte> data, ReadOnlySpan<byte> key)
    {
        var i = 0;
        if (Vector.IsHardwareAccelerated)
            for (; i <= data.Length - Vector<byte>.Count; i += Vector<byte>.Count)
                (new Vector<byte>(data[i..]) ^ new Vector<byte>(key[i..])).CopyTo(data[i..]);
        for (; i < data.Length; i++) data[i] ^= key[i];
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            aes.Dispose();
            inner.Dispose();
        }
        base.Dispose(disposing);
    }

    public override async ValueTask DisposeAsync()
    {
        aes.Dispose();
        await inner.DisposeAsync();
        await base.DisposeAsync();
    }
}
