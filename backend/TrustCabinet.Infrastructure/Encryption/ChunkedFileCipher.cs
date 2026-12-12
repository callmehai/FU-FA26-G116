using System.Buffers.Binary;
using System.Security.Cryptography;

namespace TrustCabinet.Infrastructure.Encryption;

/// <summary>
/// ADR-0105 — the header every file encrypted at rest starts with: eight bytes no stored format begins with (PDF
/// <c>%PDF</c>, DOCX/XLSX <c>PK</c>, WAV <c>RIFF</c>, MP3 <c>ID3</c> or a frame sync, WebM <c>1A45DFA3</c>, Ogg
/// <c>OggS</c>), then the format and the key id. A file without it was stored before encryption and is read as it is.
/// </summary>
public static class FileCipherHeader
{
    public static ReadOnlySpan<byte> Magic => [0x89, (byte)'T', (byte)'C', (byte)'E', (byte)'N', (byte)'C', 0x0D, 0x0A];

    public const int MagicLength = 8;
    public const byte ChunkedGcm = 1;
    public const byte Ctr = 2;

    public static bool StartsWithMagic(ReadOnlySpan<byte> head) => head.Length >= MagicLength && head[..MagicLength].SequenceEqual(Magic);
}

/// <summary>
/// ADR-0105 — a document file in the store: AES-256-GCM in 64 KiB chunks, so a file of any size streams through in both
/// directions and every chunk is authenticated. Layout: magic, format, key id, chunk size, plaintext length, an 8-byte
/// random nonce prefix; then each chunk's ciphertext and tag. A chunk's nonce is the prefix and its index, and every
/// chunk authenticates the whole header, so chunks cannot be reordered, dropped or cut off, nor the length changed.
/// An empty file still has one (empty) chunk, so even it is authenticated.
/// </summary>
public static class ChunkedFileCipher
{
    public const int ChunkSize = 64 * 1024;
    public const int TagSize = 16;
    public const int HeaderSize = FileCipherHeader.MagicLength + 1 + 1 + 4 + 8 + 8;

    public static long Chunks(long plainLength) => Math.Max(1, (plainLength + ChunkSize - 1) / ChunkSize);

    public static long CipherLength(long plainLength) => HeaderSize + plainLength + Chunks(plainLength) * TagSize;

    /// <summary>
    /// Opens a stored object for reading: decrypted when it carries the header, as it is otherwise. The returned stream
    /// owns <paramref name="stored"/>.
    /// </summary>
    public static async Task<Stream> OpenReadAsync(Stream stored, byte[] key, CancellationToken ct)
    {
        var head = new byte[FileCipherHeader.MagicLength];
        var read = await stored.ReadAtLeastAsync(head, head.Length, throwOnEndOfStream: false, ct);
        if (read == head.Length && FileCipherHeader.StartsWithMagic(head)) return new DecryptingStream(stored, key);
        return new PrefixedStream(head.AsMemory(0, read), stored);
    }

    internal static void Nonce(Span<byte> nonce, ReadOnlySpan<byte> prefix, long index)
    {
        prefix.CopyTo(nonce);
        BinaryPrimitives.WriteUInt32BigEndian(nonce[8..], checked((uint)index));
    }

    /// <summary>
    /// The ciphertext of <paramref name="plain"/>, produced as it is read. Seekable when the source is, so a client
    /// that reads the body twice (to sign it, then to send it) gets the same bytes both times.
    /// </summary>
    public sealed class EncryptingStream : Stream
    {
        private readonly Stream plain;
        private readonly long plainLength;
        private readonly long plainStart;
        private readonly byte[] header = new byte[HeaderSize];
        private readonly AesGcm gcm;
        private readonly bool ownsSource;
        private readonly byte[] chunk = new byte[ChunkSize + TagSize];
        private long chunkIndex = -1;
        private int chunkLength;
        private long position;

        public EncryptingStream(Stream plain, long plainLength, byte[] key, bool ownsSource = false)
        {
            this.plain = plain;
            this.plainLength = plainLength;
            this.ownsSource = ownsSource;
            plainStart = plain.CanSeek ? plain.Position : 0;
            gcm = new AesGcm(key, TagSize);
            FileCipherHeader.Magic.CopyTo(header);
            header[8] = FileCipherHeader.ChunkedGcm;
            header[9] = AtRestKeyRing.KeyId;
            BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(10), ChunkSize);
            BinaryPrimitives.WriteInt64LittleEndian(header.AsSpan(14), plainLength);
            RandomNumberGenerator.Fill(header.AsSpan(22, 8));
        }

        public override bool CanRead => true;
        public override bool CanSeek => plain.CanSeek;
        public override bool CanWrite => false;
        public override long Length => CipherLength(plainLength);

        public override long Position
        {
            get => position;
            set => position = value is >= 0 ? value : throw new ArgumentOutOfRangeException(nameof(value));
        }

        public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

        public override int Read(Span<byte> buffer)
        {
            if (position >= Length || buffer.IsEmpty) return 0;
            if (position < HeaderSize)
            {
                var n = (int)Math.Min(buffer.Length, HeaderSize - position);
                header.AsSpan((int)position, n).CopyTo(buffer);
                position += n;
                return n;
            }
            var index = (position - HeaderSize) / (ChunkSize + TagSize);
            var within = (int)((position - HeaderSize) % (ChunkSize + TagSize));
            if (index != chunkIndex) Fill(index);
            var count = Math.Min(buffer.Length, chunkLength - within);
            chunk.AsSpan(within, count).CopyTo(buffer);
            position += count;
            return count;
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken ct)
            => Task.FromResult(Read(buffer.AsSpan(offset, count)));

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default)
            => ValueTask.FromResult(Read(buffer.Span));

        private void Fill(long index)
        {
            var size = (int)Math.Min(ChunkSize, plainLength - index * ChunkSize);
            if (plain.CanSeek) plain.Position = plainStart + index * ChunkSize;
            else if (index != chunkIndex + 1) throw new NotSupportedException("The source cannot seek.");
            var data = chunk.AsSpan(0, size);
            plain.ReadExactly(data);
            Span<byte> nonce = stackalloc byte[12];
            Nonce(nonce, header.AsSpan(22, 8), index);
            gcm.Encrypt(nonce, data, data, chunk.AsSpan(size, TagSize), header);
            chunkIndex = index;
            chunkLength = size + TagSize;
        }

        public override long Seek(long offset, SeekOrigin origin)
            => Position = origin switch
            {
                SeekOrigin.Begin => offset,
                SeekOrigin.Current => position + offset,
                _ => Length + offset,
            };

        public override void Flush() { }
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                gcm.Dispose();
                if (ownsSource) plain.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    /// <summary>The plaintext of a stored object whose magic has been read; forward only.</summary>
    private sealed class DecryptingStream(Stream stored, byte[] key) : Stream
    {
        private readonly byte[] header = new byte[HeaderSize];
        private readonly byte[] chunk = new byte[ChunkSize + TagSize];
        private AesGcm? gcm;
        private long plainLength = -1;
        private long next;
        private int offset;
        private int available;
        private long delivered;

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => delivered; set => throw new NotSupportedException(); }

        public override int Read(byte[] buffer, int offset, int count) => ReadAsync(buffer.AsMemory(offset, count)).AsTask().GetAwaiter().GetResult();

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken ct)
            => ReadAsync(buffer.AsMemory(offset, count), ct).AsTask();

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default)
        {
            if (buffer.IsEmpty) return 0;
            if (plainLength < 0) await ReadHeaderAsync(ct);
            if (available == 0)
            {
                if (next == Chunks(plainLength))
                {
                    // Nothing may follow the last chunk.
                    if (await stored.ReadAsync(chunk.AsMemory(0, 1), ct) != 0) throw new CryptographicException("Trailing data after the last chunk.");
                    return 0;
                }
                await NextChunkAsync(ct);
                if (available == 0) return 0;
            }
            var count = Math.Min(buffer.Length, available);
            chunk.AsMemory(offset, count).CopyTo(buffer);
            offset += count;
            available -= count;
            delivered += count;
            return count;
        }

        private async Task ReadHeaderAsync(CancellationToken ct)
        {
            FileCipherHeader.Magic.CopyTo(header);
            await stored.ReadExactlyAsync(header.AsMemory(FileCipherHeader.MagicLength), ct);
            if (header[8] != FileCipherHeader.ChunkedGcm || header[9] != AtRestKeyRing.KeyId
                || BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(10)) != ChunkSize)
                throw new CryptographicException("Unknown encrypted file format or key.");
            plainLength = BinaryPrimitives.ReadInt64LittleEndian(header.AsSpan(14));
            if (plainLength < 0) throw new CryptographicException("Malformed encrypted file header.");
            gcm = new AesGcm(key, TagSize);
        }

        private async Task NextChunkAsync(CancellationToken ct)
        {
            var size = (int)Math.Min(ChunkSize, plainLength - next * ChunkSize);
            await stored.ReadExactlyAsync(chunk.AsMemory(0, size + TagSize), ct);
            var nonce = new byte[12];
            Nonce(nonce, header.AsSpan(22, 8), next);
            gcm!.Decrypt(nonce, chunk.AsSpan(0, size), chunk.AsSpan(size, TagSize), chunk.AsSpan(0, size), header);
            next++;
            offset = 0;
            available = size;
        }

        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                gcm?.Dispose();
                stored.Dispose();
            }
            base.Dispose(disposing);
        }

        public override async ValueTask DisposeAsync()
        {
            gcm?.Dispose();
            await stored.DisposeAsync();
            await base.DisposeAsync();
        }
    }

    /// <summary>A file stored before encryption: the bytes read to look for the header, then the rest.</summary>
    private sealed class PrefixedStream(ReadOnlyMemory<byte> head, Stream rest) : Stream
    {
        private ReadOnlyMemory<byte> head = head;
        private long position;

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => position; set => throw new NotSupportedException(); }

        public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

        public override int Read(Span<byte> buffer)
        {
            if (head.IsEmpty)
            {
                var n = rest.Read(buffer);
                position += n;
                return n;
            }
            var count = Math.Min(buffer.Length, head.Length);
            head.Span[..count].CopyTo(buffer);
            head = head[count..];
            position += count;
            return count;
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken ct)
            => ReadAsync(buffer.AsMemory(offset, count), ct).AsTask();

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default)
        {
            if (head.IsEmpty)
            {
                var n = await rest.ReadAsync(buffer, ct);
                position += n;
                return n;
            }
            return Read(buffer.Span);
        }

        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing) rest.Dispose();
            base.Dispose(disposing);
        }

        public override async ValueTask DisposeAsync()
        {
            await rest.DisposeAsync();
            await base.DisposeAsync();
        }
    }
}
