namespace TrustCabinet.Application.VoiceId;

/// <summary>Dates in Voice ID notifications, as the people reading them count days: in Vietnam's time zone.</summary>
internal static class VoiceIdDates
{
    private static readonly TimeZoneInfo Vietnam = TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh");

    public static string Day(DateTimeOffset at) => TimeZoneInfo.ConvertTime(at, Vietnam).ToString("dd/MM/yyyy");
}
