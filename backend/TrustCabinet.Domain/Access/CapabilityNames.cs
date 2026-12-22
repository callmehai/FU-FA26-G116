using TrustCabinet.Domain.Enums;

namespace TrustCabinet.Domain.Access;

/// <summary>
/// Reads a capability from the name the API speaks — the enum member's name, case aside.
///
/// Not <see cref="Enum.TryParse{TEnum}(string?, bool, out TEnum)"/>: that also accepts "0", "1" or "99" and turns
/// them into a capability — a real grant the administrator never named, or a value no capability has, stored as
/// a grant nothing ever checks. Only the names of defined members match here, and null matches nothing.
/// </summary>
public static class CapabilityNames
{
    private static readonly Dictionary<string, Capability> Known = Enum.GetValues<Capability>()
        .ToDictionary(c => c.ToString(), StringComparer.OrdinalIgnoreCase);

    public static bool TryParse(string? name, out Capability capability)
    {
        if (name is not null && Known.TryGetValue(name, out capability))
        {
            return true;
        }

        capability = default;
        return false;
    }

    /// <summary>The names in <paramref name="requested"/> that are no capability, as an error message shows them.</summary>
    public static string[] Unknown(IEnumerable<string?> requested)
        => [.. requested.Where(name => !TryParse(name, out _)).Select(name => name ?? "null")];
}
