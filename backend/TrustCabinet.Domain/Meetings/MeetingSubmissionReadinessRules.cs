using TrustCabinet.Domain.Entities;

namespace TrustCabinet.Domain.Meetings;

/// <summary>One persisted-data readiness policy shared by the readiness endpoint and submit action.</summary>
public static class MeetingSubmissionReadinessRules
{
    /// <param name="now">
    /// A meeting whose start has already passed cannot be sent for approval: every save already requires a start
    /// after the current time (BR-013), and a stored Draft or Rejected meeting can fall behind the clock while it waits.
    /// </param>
    public static IReadOnlyDictionary<string, string> Validate(Meeting meeting, DateTimeOffset now)
    {
        var errors = MeetingRules.ValidatePersistedMeetingInformation(meeting)
            .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);

        if (!errors.ContainsKey("plannedStartTime") && meeting.PlannedStartTime <= now)
        {
            errors["plannedStartTime"] = MeetingRules.StartTimePassedError;
        }

        if (meeting.CreatedById == Guid.Empty)
        {
            errors["createdById"] = "Chưa xác định được người tổ chức cuộc họp.";
        }

        return errors;
    }
}
