namespace TrustCabinet.Domain.Access;

/// <summary>
/// What a password must be, wherever one is set — an administrator creating an account (UC-06a) or someone
/// resetting theirs through the emailed link (UC-07) — and what sign-in (UC-01) bothers to hash.
///
/// Long rather than complicated: length is what makes a password hard to guess, while a character-class rule
/// mostly produces "Password@1". Not blank: sign-in refuses a password of only spaces before looking at the
/// account, so one accepted here would set a password nobody can ever use. Capped at 128 characters because every
/// sign-in runs it through PBKDF2-HMAC-SHA512 at 210 000 iterations; an unbounded one lets a single request buy
/// seconds of CPU. 128 is far beyond any passphrase a person types or a manager generates.
/// </summary>
public static class PasswordRules
{
    public const int MinimumLength = 12;

    public const int MaximumLength = 128;

    /// <summary>Null when <paramref name="password"/> may be set; otherwise why not, in Vietnamese, for the form field.</summary>
    public static string? Problem(string? password)
    {
        password ??= "";

        if (password.Length > 0 && string.IsNullOrWhiteSpace(password))
        {
            return "Mật khẩu không được chỉ gồm khoảng trắng.";
        }

        if (password.Length < MinimumLength)
        {
            return $"Mật khẩu phải có ít nhất {MinimumLength} ký tự.";
        }

        if (password.Length > MaximumLength)
        {
            return $"Mật khẩu không được vượt quá {MaximumLength} ký tự.";
        }

        return null;
    }

    /// <summary>
    /// Whether sign-in should hash <paramref name="password"/> at all. One that could never have been set is
    /// refused unhashed; sign-in then answers exactly as for a wrong password, so this reveals nothing about the
    /// account. Only blank and the upper bound: an account may predate today's minimum.
    /// </summary>
    public static bool IsWorthVerifying(string? password)
        => !string.IsNullOrWhiteSpace(password) && password.Length <= MaximumLength;
}
