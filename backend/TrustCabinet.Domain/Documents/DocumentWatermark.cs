using System.Globalization;
using TrustCabinet.Domain.CalendarSharing;

namespace TrustCabinet.Domain.Documents;

/// <summary>
/// The line a downloaded meeting document is stamped with (SCRUM-286, ADR-0103): who took it and when, so a copy that
/// leaks names its source. The time is Vietnam's, whatever the server's zone.
/// </summary>
public static class DocumentWatermark
{
    public static string Text(string name, string email, DateTimeOffset at)
        => $"{name.Trim()} · {email.Trim()} · "
            + VietnamTime.ToLocal(at).ToString("HH:mm dd/MM/yyyy", CultureInfo.InvariantCulture);
}
