using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using TrustCabinet.Domain.Enums;

namespace TrustCabinet.Infrastructure.Encryption;

/// <summary>
/// ADR-0105 — a column encrypted at rest: AES-256-GCM, stored as <c>enc:v1:</c> + base64 of key id, nonce, ciphertext
/// and tag. The column's own label is the associated data, so a value copied into another column does not decrypt.
/// A value without the prefix was written before encryption and is read as it is, until <c>--encrypt-existing</c>
/// rewrites it.
/// <para>
/// Static because EF Core builds the model, value converters included, once per process and keeps it: the key is read
/// when a value is converted, not when the model is built. <see cref="Use"/> sets it once at startup; a second call
/// with another key throws rather than leave two keys in one process.
/// </para>
/// </summary>
public static class ColumnEncryption
{
    public const string Prefix = "enc:v1:";

    /// <summary>The model annotation that marks a column as encrypted; its value is "purpose|label".</summary>
    public const string Annotation = "TrustCabinet:EncryptedAtRest";

    private const int NonceSize = 12;
    private const int TagSize = 16;
    private static readonly Lock Gate = new();
    private static AtRestKeyRing? keys;

    public static void Use(AtRestKeyRing ring)
    {
        lock (Gate)
        {
            if (keys is not null && !keys.SameAs(ring))
                throw new InvalidOperationException("At-rest encryption is already configured with another key in this process.");
            keys = ring;
        }
    }

    private static AtRestKeyRing Keys
        => keys ?? throw new InvalidOperationException("At-rest encryption is not configured: AddInfrastructure sets it up.");

    public static bool IsProtected(string? stored) => stored is not null && stored.StartsWith(Prefix, StringComparison.Ordinal);

    public static string Protect(string plain, string purpose, string label)
        => Protect(Encoding.UTF8.GetBytes(plain), purpose, Encoding.UTF8.GetBytes(label));

    public static string Unprotect(string stored, string purpose, string label)
        => IsProtected(stored) ? Encoding.UTF8.GetString(Unprotect(stored, purpose, Encoding.UTF8.GetBytes(label))) : stored;

    public static string Protect(ReadOnlySpan<byte> plain, string purpose, ReadOnlySpan<byte> aad)
    {
        var output = new byte[1 + NonceSize + plain.Length + TagSize];
        output[0] = AtRestKeyRing.KeyId;
        var nonce = output.AsSpan(1, NonceSize);
        RandomNumberGenerator.Fill(nonce);
        using var gcm = new AesGcm(Keys.For(purpose), TagSize);
        gcm.Encrypt(nonce, plain, output.AsSpan(1 + NonceSize, plain.Length), output.AsSpan(1 + NonceSize + plain.Length), aad);
        return Prefix + Convert.ToBase64String(output);
    }

    public static byte[] Unprotect(string stored, string purpose, ReadOnlySpan<byte> aad)
    {
        var payload = Convert.FromBase64String(stored[Prefix.Length..]);
        var length = payload.Length - 1 - NonceSize - TagSize;
        if (length < 0 || payload[0] != AtRestKeyRing.KeyId) throw new CryptographicException("Malformed or unknown encrypted value.");
        var plain = new byte[length];
        using var gcm = new AesGcm(Keys.For(purpose), TagSize);
        gcm.Decrypt(payload.AsSpan(1, NonceSize), payload.AsSpan(1 + NonceSize, length), payload.AsSpan(1 + NonceSize + length),
            plain, aad);
        return plain;
    }

    // GCM keeps the length of what it encrypts, so a value out of a short list is padded to one width: otherwise the
    // ciphertext's length alone would tell a conclusion, or which option of a secret vote just went from 9 to 10.

    public static string ProtectInt(int value, string purpose, string label)
        => Protect(value.ToString("D10", CultureInfo.InvariantCulture), purpose, label);

    public static int UnprotectInt(string stored, string purpose, string label)
        => int.Parse(Unprotect(stored, purpose, label), NumberStyles.Integer, CultureInfo.InvariantCulture);

    public static string ProtectConclusion(VoteConclusion value, string purpose, string label)
        => Protect(value.ToString().PadRight(16), purpose, label);

    public static VoteConclusion UnprotectConclusion(string stored, string purpose, string label)
        => Enum.Parse<VoteConclusion>(Unprotect(stored, purpose, label).TrimEnd());

    /// <summary>
    /// A public vote's choice, bound to its vote and its voter: a value copied to another row, or another voter's, does
    /// not decrypt.
    /// </summary>
    public static string ProtectChoice(Guid optionId, Guid voteId, Guid voterId)
    {
        Span<byte> plain = stackalloc byte[16];
        optionId.TryWriteBytes(plain);
        return Protect(plain, AtRestKeyRing.Votes, ChoiceAad(voteId, voterId));
    }

    /// <summary>The option of a choice, encrypted or, written before encryption, the option id itself.</summary>
    public static Guid UnprotectChoice(string stored, Guid voteId, Guid voterId)
        => IsProtected(stored)
            ? new Guid(Unprotect(stored, AtRestKeyRing.Votes, ChoiceAad(voteId, voterId)))
            : Guid.Parse(stored);

    private static byte[] ChoiceAad(Guid voteId, Guid voterId)
        => Encoding.UTF8.GetBytes($"vote_choices.voting_option|{voteId:N}|{voterId:N}");

    // EF Core value converters; each call site names its column's label, which is also its annotation.

    public static PropertyBuilder<string> IsEncryptedAtRest(this PropertyBuilder<string> property, string purpose, string label)
        => property.HasConversion(new ValueConverter<string, string>(
                v => Protect(v, purpose, label), v => Unprotect(v, purpose, label)))
            .HasColumnType("text").HasAnnotation(Annotation, $"{purpose}|{label}");

    public static PropertyBuilder<int> IsEncryptedAtRest(this PropertyBuilder<int> property, string purpose, string label)
        => property.HasConversion(new ValueConverter<int, string>(
                v => ProtectInt(v, purpose, label), v => UnprotectInt(v, purpose, label)))
            .HasColumnType("text").HasAnnotation(Annotation, $"{purpose}|{label}");

    public static PropertyBuilder<VoteConclusion?> IsEncryptedAtRest(this PropertyBuilder<VoteConclusion?> property,
        string purpose, string label)
        => property.HasConversion(new ValueConverter<VoteConclusion, string>(
                v => ProtectConclusion(v, purpose, label), v => UnprotectConclusion(v, purpose, label)))
            .HasColumnType("text").HasAnnotation(Annotation, $"{purpose}|{label}");

    internal static (string Purpose, string Label) ParseAnnotation(string value)
    {
        var bar = value.IndexOf('|', StringComparison.Ordinal);
        return (value[..bar], value[(bar + 1)..]);
    }
}
