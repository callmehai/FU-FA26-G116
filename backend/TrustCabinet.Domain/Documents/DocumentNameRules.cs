using System.Text;

namespace TrustCabinet.Domain.Documents;

/// <summary>
/// The name a new file or folder is stored under when a sibling already has it (Lộc 22/12/2026): the upload or the
/// new folder still goes ahead, as <c>name (n)</c> with the smallest free n from 1. A file keeps its extension after
/// the number (<c>bao-cao.pdf</c> → <c>bao-cao (1).pdf</c>); a folder has none (<c>Họp tháng 12</c> →
/// <c>Họp tháng 12 (1)</c>). An existing number is not read back: <c>bao-cao (1).pdf</c> uploaded twice becomes
/// <c>bao-cao (1) (1).pdf</c>, as a browser saves a download. Names are the same when they match ignoring case
/// (and Unicode composition, since macOS sends decomposed Vietnamese file names).
/// </summary>
public static class DocumentNameRules
{
    /// <summary>
    /// The names the files are stored under, in order: each one free among <paramref name="siblings"/> and the files
    /// before it, so two files of the same name in one upload get two names. Names are already normalised
    /// (<see cref="DocumentFileRules.NormalizeFileName"/>).
    /// </summary>
    public static IReadOnlyList<string> UniqueFileNames(IReadOnlyList<string> names, IEnumerable<string> siblings)
    {
        var taken = siblings.Select(Key).ToHashSet();
        return names.Select(name => Claim(name, taken, DocumentFileRules.MaxFileNameLength, withExtension: true)).ToList();
    }

    /// <summary>The name a new folder is stored under among the folders of its parent; already trimmed.</summary>
    public static string UniqueFolderName(string name, IEnumerable<string> siblings)
        => Claim(name, siblings.Select(Key).ToHashSet(), DocumentFileRules.MaxFolderNameLength, withExtension: false);

    private static string Claim(string name, HashSet<string> taken, int maxLength, bool withExtension)
    {
        var chosen = name;
        // Only the last extension: "a.tar.gz" numbers as "a.tar (1).gz".
        var extension = withExtension ? Path.GetExtension(name) : "";
        var stem = name[..^extension.Length];
        for (var n = 1; taken.Contains(Key(chosen)); n++)
        {
            var suffix = $" ({n})";
            // Past the length limit the stem gives way, never the extension or the number.
            var room = Math.Max(0, maxLength - suffix.Length - extension.Length);
            chosen = (Cut(stem, room).TrimEnd() + suffix).TrimStart() + extension;
        }
        taken.Add(Key(chosen));
        return chosen;
    }

    /// <summary>At most <paramref name="length"/> characters, without splitting a surrogate pair.</summary>
    private static string Cut(string value, int length)
    {
        if (value.Length <= length) return value;
        if (length > 0 && char.IsHighSurrogate(value[length - 1])) length--;
        return value[..length];
    }

    private static string Key(string name) => name.Normalize(NormalizationForm.FormC).ToUpperInvariant();
}
