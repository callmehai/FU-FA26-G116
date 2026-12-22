using System.Globalization;
using System.Text.RegularExpressions;
using TrustCabinet.Domain.Entities;
using TrustCabinet.Domain.Enums;

namespace TrustCabinet.Domain.Meetings;

/// <summary>Validation and normalization rules for the create/update meeting form.</summary>
public static partial class MeetingRules
{
    private const int MaxTitleLength = 300;
    private const int MaxLocationLength = 300;
    private const int MaxOnlineLinkLength = 1000;
    private const int MaxDescriptionLength = 4000;

    public static bool IsEditable(MeetingStatus status)
        => status is MeetingStatus.Draft or MeetingStatus.Rejected;

    /// <summary>
    /// A meeting left running: still InProgress although both its planned end and its actual start are at or before
    /// <paramref name="cutoff"/> (now minus the grace). A late start gets the whole grace from when it really began.
    /// </summary>
    public static bool IsOverrun(Meeting meeting, DateTimeOffset cutoff)
        => meeting.Status == MeetingStatus.InProgress && meeting.PlannedEndTime <= cutoff
            && (meeting.ActualStartedAt is null || meeting.ActualStartedAt <= cutoff);

    /// <summary>UC-22: only before the meeting starts (BR-028). Started, ended or cancelled meetings are final.</summary>
    public static bool IsCancellable(MeetingStatus status)
        => status is MeetingStatus.Draft or MeetingStatus.WaitingApproval or MeetingStatus.Rejected
            or MeetingStatus.Approved or MeetingStatus.Published;

    public const int MaxCancellationReasonLength = 1000;

    public const string StartTimePassedError = "Thời gian bắt đầu phải sau thời điểm hiện tại.";

    /// <summary>UC-14 AF-1: once Published, only the schedule, place and link may move (BR-014, BR-015).</summary>
    public static bool IsReschedulable(MeetingStatus status)
        => status == MeetingStatus.Published;

    /// <param name="startsAfter">
    /// The planned start must be later than this instant on every save: create (BR-013), reschedule (BR-015) and
    /// editing a Draft or Rejected meeting, so no save can move a meeting into the past.
    /// </param>
    public static bool TryValidate(
        MeetingInput input,
        DateTimeOffset startsAfter,
        out ValidatedMeetingInput? validated,
        out IReadOnlyDictionary<string, string> errors)
    {
        var fieldErrors = new Dictionary<string, string>(StringComparer.Ordinal);
        var title = input.Title?.Trim() ?? string.Empty;
        var location = input.Location?.Trim() ?? string.Empty;
        var onlineLink = string.IsNullOrWhiteSpace(input.OnlineLink) ? null : input.OnlineLink.Trim();
        var description = input.Description ?? string.Empty;
        DateTimeOffset? start = TryParseTimestamp(input.PlannedStartTime, out var parsedStart)
            ? parsedStart.ToUniversalTime()
            : null;
        DateTimeOffset? end = TryParseTimestamp(input.PlannedEndTime, out var parsedEnd)
            ? parsedEnd.ToUniversalTime()
            : null;

        var mode = MeetingMode.InPerson;
        if (input.Mode is not null && !TryParseDefinedEnum(input.Mode, out mode))
        {
            fieldErrors["mode"] = "Hình thức cuộc họp không hợp lệ.";
        }

        var sensitivity = Sensitivity.Normal;
        if (input.Sensitivity is not null && !TryParseDefinedEnum(input.Sensitivity, out sensitivity))
        {
            fieldErrors["sensitivity"] = "Mức độ mật không hợp lệ.";
        }

        MergeErrors(
            fieldErrors,
            ValidateInformation(title, start, end, mode, location, onlineLink, sensitivity, description));

        if (start is { } plannedStart && plannedStart <= startsAfter
            && !fieldErrors.ContainsKey("plannedStartTime"))
        {
            fieldErrors["plannedStartTime"] = StartTimePassedError;
        }

        errors = fieldErrors;
        if (fieldErrors.Count > 0)
        {
            validated = null;
            return false;
        }

        validated = new ValidatedMeetingInput(
            title,
            start!.Value,
            end!.Value,
            mode,
            location,
            onlineLink,
            sensitivity,
            description);
        return true;
    }

    public static IReadOnlyDictionary<string, string> ValidatePersistedMeetingInformation(Meeting meeting)
        => ValidateInformation(
            meeting.Title,
            meeting.PlannedStartTime == default ? null : meeting.PlannedStartTime,
            meeting.PlannedEndTime == default ? null : meeting.PlannedEndTime,
            meeting.Mode,
            meeting.Location,
            meeting.OnlineLink,
            meeting.Sensitivity,
            meeting.Description);

    private static IReadOnlyDictionary<string, string> ValidateInformation(
        string? title,
        DateTimeOffset? plannedStartTime,
        DateTimeOffset? plannedEndTime,
        MeetingMode mode,
        string? location,
        string? onlineLink,
        Sensitivity sensitivity,
        string? description)
    {
        var errors = new Dictionary<string, string>(StringComparer.Ordinal);
        var normalizedTitle = title?.Trim() ?? string.Empty;
        if (normalizedTitle.Length == 0)
        {
            errors["title"] = "Tên cuộc họp không được để trống.";
        }
        else if (normalizedTitle.Length > MaxTitleLength)
        {
            errors["title"] = "Tên cuộc họp không được vượt quá 300 ký tự.";
        }

        if (plannedStartTime is null)
        {
            errors["plannedStartTime"] = "Thời gian bắt đầu không hợp lệ.";
        }

        if (plannedEndTime is null)
        {
            errors["plannedEndTime"] = "Thời gian kết thúc không hợp lệ.";
        }
        else if (plannedStartTime is { } start && plannedEndTime <= start)
        {
            errors["plannedEndTime"] = "Thời gian kết thúc phải sau thời gian bắt đầu.";
        }

        if (!Enum.IsDefined(mode))
        {
            errors["mode"] = "Hình thức cuộc họp không hợp lệ.";
        }

        if (!Enum.IsDefined(sensitivity))
        {
            errors["sensitivity"] = "Mức độ mật không hợp lệ.";
        }

        if ((location?.Length ?? 0) > MaxLocationLength)
        {
            errors["location"] = "Địa điểm không được vượt quá 300 ký tự.";
        }

        if ((onlineLink?.Length ?? 0) > MaxOnlineLinkLength)
        {
            errors["onlineLink"] = "Link họp trực tuyến không được vượt quá 1.000 ký tự.";
        }
        else if (!string.IsNullOrWhiteSpace(onlineLink) && !IsWebLink(onlineLink))
        {
            errors["onlineLink"] = "Link họp trực tuyến phải là địa chỉ http hoặc https.";
        }

        if ((description?.Length ?? 0) > MaxDescriptionLength)
        {
            errors["description"] = "Mô tả không được vượt quá 4000 ký tự.";
        }

        return errors;
    }

    /// <summary>
    /// An online link is shown as a clickable link, so only an absolute http or https address is kept: a
    /// <c>javascript:</c> or <c>data:</c> link would run in the reader's page when clicked.
    /// </summary>
    public static bool IsWebLink(string? value)
        => Uri.TryCreate(value?.Trim(), UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

    private static void MergeErrors(
        IDictionary<string, string> target,
        IReadOnlyDictionary<string, string> source)
    {
        foreach (var (field, message) in source)
        {
            target[field] = message;
        }
    }

    /// <summary>An ISO 8601 timestamp with an offset; shared with the draft from a slot (UC-81b) so both read times alike.</summary>
    internal static bool TryParseTimestamp(string? value, out DateTimeOffset timestamp)
    {
        timestamp = default;
        return !string.IsNullOrEmpty(value)
            && IsoTimestampPattern().IsMatch(value)
            && DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out timestamp);
    }

    private static bool TryParseDefinedEnum<TEnum>(string? value, out TEnum result)
        where TEnum : struct, Enum
    {
        result = default;
        return !string.IsNullOrEmpty(value)
            && Enum.TryParse(value, ignoreCase: false, out result)
            && Enum.IsDefined(result)
            && string.Equals(value, result.ToString(), StringComparison.Ordinal);
    }

    /// <summary>ISO 8601 with an explicit offset, so a time is never read in the server's zone.</summary>
    [GeneratedRegex(
        @"\A\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(?:\.\d{1,7})?(?:Z|[+-]\d{2}:\d{2})\z",
        RegexOptions.CultureInvariant)]
    private static partial Regex IsoTimestampPattern();
}
