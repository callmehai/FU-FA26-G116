using System.Net;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.Options;
using TrustCabinet.Application.Documents;
using TrustCabinet.Infrastructure.Encryption;

namespace TrustCabinet.Infrastructure.Documents;

/// <summary>
/// Any S3-compatible store; SeaweedFS on the app server and in development (ADR-0084).
/// <para>
/// ADR-0105 — every object is written encrypted (<see cref="ChunkedFileCipher"/>) and read back decrypted, so the store,
/// its volume and its backups hold no readable document. An object written before that is read as it is until
/// <c>--encrypt-existing</c> rewrites it. Lengths stay the original file's: <c>stored_files.byte_size</c>, not the
/// object's size, is what a response announces.
/// </para>
/// </summary>
public sealed class S3FileStorage : IFileStorage, IDisposable
{
    private readonly FileStorageOptions _options;
    private readonly AmazonS3Client? _client;
    private readonly byte[] _key;

    public S3FileStorage(IOptions<FileStorageOptions> options, AtRestKeyRing keys)
    {
        _options = options.Value;
        _key = keys.For(AtRestKeyRing.Documents);
        if (!_options.IsConfigured) return;
        _client = new AmazonS3Client(new BasicAWSCredentials(_options.AccessKeyId, _options.SecretAccessKey),
            new AmazonS3Config
            {
                ServiceURL = _options.ServiceUrl,
                // SeaweedFS ignores the region; the SDK still needs one to sign requests.
                AuthenticationRegion = "us-east-1",
                ForcePathStyle = true,
                // Some S3-compatible stores reject the CRC trailers the SDK would otherwise add to every request.
                RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
                ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED,
            });
    }

    public bool IsConfigured => _client is not null;

    private AmazonS3Client Client => _client
        ?? throw new InvalidOperationException("FileStorage is not configured. See docs/02-design/03-co-so-du-lieu.md.");

    public async Task WriteAsync(string key, Stream content, long length, string contentType, CancellationToken ct)
    {
        await using var encrypted = new ChunkedFileCipher.EncryptingStream(content, length, _key);
        await PutAsync(key, encrypted, contentType, ct);
    }

    private async Task PutAsync(string key, Stream body, string contentType, CancellationToken ct)
    {
        var request = new PutObjectRequest
        {
            BucketName = _options.BucketName,
            Key = key,
            InputStream = body,
            AutoCloseStream = false,
            ContentType = contentType,
            UseChunkEncoding = false,
            // Over HTTPS, TLS already protects the body, and signing it would make the SDK read the
            // whole file once more just to hash it. The SDK refuses unsigned payloads over HTTP.
            DisablePayloadSigning = _options.ServiceUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase),
        };
        request.Headers.ContentLength = body.Length;
        await Client.PutObjectAsync(request, ct);
    }

    public async Task<Stream> OpenReadAsync(string key, CancellationToken ct)
        => await ChunkedFileCipher.OpenReadAsync(await OpenStoredAsync(key, ct), _key, ct);

    /// <summary>The object's bytes as stored.</summary>
    private async Task<Stream> OpenStoredAsync(string key, CancellationToken ct)
    {
        try
        {
            var response = await Client.GetObjectAsync(_options.BucketName, key, ct);
            return response.ResponseStream;
        }
        // Only a missing key: a missing bucket is misconfiguration and must not read as "file gone".
        catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.NotFound && ex.ErrorCode == "NoSuchKey")
        {
            throw new FileNotFoundException($"Object {key} does not exist.", key, ex);
        }
    }

    public Task DeleteAsync(string key, CancellationToken ct)
        => Client.DeleteObjectAsync(_options.BucketName, key, ct);

    /// <summary>
    /// <c>--encrypt-existing</c>: rewrites an object stored before encryption, encrypted. False when it already was. The
    /// object is replaced by one put, so a run stopped halfway leaves it whole, as it was or encrypted.
    /// </summary>
    internal async Task<bool> EncryptInPlaceAsync(string key, string contentType, CancellationToken ct)
    {
        using var plain = new MemoryStream();
        await using (var stored = await OpenStoredAsync(key, ct))
        {
            var head = new byte[FileCipherHeader.MagicLength];
            var read = await stored.ReadAtLeastAsync(head, head.Length, throwOnEndOfStream: false, ct);
            if (read == head.Length && FileCipherHeader.StartsWithMagic(head)) return false;
            plain.Write(head, 0, read);
            // Documents are 10 MB at most (DocumentFileRules.MaxFileBytes): held in memory rather than spilled to disk.
            await stored.CopyToAsync(plain, ct);
        }
        plain.Position = 0;
        await using var encrypted = new ChunkedFileCipher.EncryptingStream(plain, plain.Length, _key);
        await PutAsync(key, encrypted, contentType, ct);
        return true;
    }

    public void Dispose() => _client?.Dispose();
}
