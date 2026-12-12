using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;

namespace TrustCabinet.Infrastructure.Encryption;

/// <summary>
/// ADR-0105 — the key that encrypts meeting data at rest: document files, recordings, and the summary, minutes and vote
/// columns. It lives outside the database and the file store (<c>Encryption:Key</c>, base64 of 32 bytes; on the server
/// <c>ENCRYPTION_KEY</c> in <c>deploy/.env</c>), so a leaked backup, volume or dump cannot be read without it.
/// <para>
/// Each kind of data gets its own subkey (HKDF, a label of its own). <see cref="KeyId"/> is written next to every
/// ciphertext so that a later key can be told apart from this one.
/// </para>
/// </summary>
public sealed class AtRestKeyRing
{
    public const string SectionName = "Encryption";
    public const string KeySetting = SectionName + ":Key";

    /// <summary>The id written into every ciphertext. A new key gets the next one.</summary>
    public const byte KeyId = 1;

    public const string Documents = "documents";
    public const string Recordings = "recordings";
    public const string Summaries = "summaries";
    public const string Minutes = "minutes";
    public const string Votes = "votes";

    private readonly byte[] master;
    private readonly Dictionary<string, byte[]> subkeys = new(StringComparer.Ordinal);

    public AtRestKeyRing(byte[] master)
    {
        if (master.Length != 32) throw new InvalidOperationException($"{KeySetting} must be 32 bytes, base64-encoded.");
        this.master = master.ToArray();
    }

    /// <summary>The subkey of one kind of data.</summary>
    public byte[] For(string purpose)
    {
        lock (subkeys)
        {
            if (!subkeys.TryGetValue(purpose, out var key))
                subkeys[purpose] = key = HKDF.DeriveKey(HashAlgorithmName.SHA256, master, 32,
                    info: Encoding.UTF8.GetBytes($"trustcabinet/at-rest/{purpose}/v1"));
            return key;
        }
    }

    internal bool SameAs(AtRestKeyRing other) => CryptographicOperations.FixedTimeEquals(master, other.master);

    /// <summary>
    /// The configured key. Only in Development may it be left out: it is then derived from the token signing key with a
    /// label of its own. Anywhere else a missing key stops the app: a key nobody set would encrypt with one nobody kept,
    /// and changing the signing key later would make every encrypted file unreadable.
    /// </summary>
    public static AtRestKeyRing FromConfiguration(IConfiguration configuration, bool development)
    {
        var configured = configuration[KeySetting];
        if (!string.IsNullOrWhiteSpace(configured))
        {
            byte[] key;
            try
            {
                key = Convert.FromBase64String(configured.Trim());
            }
            catch (FormatException)
            {
                throw new InvalidOperationException($"{KeySetting} is not base64. Generate one with: openssl rand -base64 32");
            }
            return new(key);
        }
        if (!development)
            throw new InvalidOperationException(
                $"{KeySetting} is not set, so meeting documents, recordings, summaries, minutes and votes cannot be encrypted. "
                + "On the server it is ENCRYPTION_KEY in deploy/.env (see deploy/README.md); generate one with: "
                + "openssl rand -base64 32");
        var signing = configuration["Authentication:SigningKey"] ?? "";
        return new(HKDF.DeriveKey(HashAlgorithmName.SHA256, Encoding.UTF8.GetBytes(signing), 32,
            info: Encoding.UTF8.GetBytes("trustcabinet/at-rest/development/v1")));
    }
}
