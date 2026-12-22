using TrustCabinet.Domain.Enums;

namespace TrustCabinet.Application.Meetings;

public sealed record MeetingTransitionCommand(
    MeetingTransitionAction Action,
    Guid? AssignedApproverId = null,
    string? Reason = null,
    Guid? OrganizerId = null);

/// <param name="ActorId">Null when the system acted on its own (BR-029); <paramref name="ActorName"/> then says so.</param>
/// <param name="CancellationReason">Shown to everyone who may read the meeting, unlike a rejection reason (UC-22).</param>
public sealed record MeetingHistoryRecord(
    Guid Id,
    Guid MeetingId,
    MeetingHistoryAction Action,
    MeetingStatus? FromStatus,
    MeetingStatus ResultingStatus,
    Guid? ActorId,
    string ActorName,
    DateTimeOffset OccurredAt,
    string? RejectionReason,
    Guid? AssignedApproverId,
    Guid? PreviousOrganizerId = null,
    Guid? NewOrganizerId = null,
    string? CancellationReason = null)
{
    public const string SystemActorName = "Hệ thống";
}

public sealed record MeetingHistoryPage(
    IReadOnlyList<MeetingHistoryRecord> Items,
    int Page,
    int PageSize,
    long TotalCount);

public sealed record MeetingWorkflowResult(
    MeetingWorkflowOutcome Outcome,
    MeetingDetails? Meeting = null,
    MeetingHistoryRecord? History = null,
    IReadOnlyDictionary<string, string>? Errors = null)
{
    public bool Succeeded => Outcome == MeetingWorkflowOutcome.Success;

    public static MeetingWorkflowResult Success(MeetingDetails meeting, MeetingHistoryRecord? history = null)
        => new(MeetingWorkflowOutcome.Success, meeting, history);

    public static MeetingWorkflowResult OrganizerTransferred(MeetingHistoryRecord history)
        => new(MeetingWorkflowOutcome.Success, History: history);

    public static MeetingWorkflowResult Failure(MeetingWorkflowOutcome outcome) => new(outcome);

    public static MeetingWorkflowResult Invalid(
        MeetingWorkflowOutcome outcome, IReadOnlyDictionary<string, string> errors)
        => new(outcome, Errors: errors);
}

public enum MeetingWorkflowOutcome
{
    Success,
    NotFound,
    Forbidden,
    InvalidRequest,
    SubmissionNotReady,
    InvalidApprover,
    InvalidOrganizer,
    RejectionReasonRequired,
    RejectionReasonTooLong,
    CancellationReasonRequired,
    CancellationReasonTooLong,
    PublicationRosterNotReady,
    // The organizer still reads the meeting but no longer holds MeetingCreator (403 MSG46).
    // A caller who is not the organizer gets Forbidden instead (403 MSG85).
    PublisherLostCapability,
    // Approve or Publish of a meeting whose planned start has already passed (409 MSG496).
    StartTimePassed,
    StatusConflict,
    ReadFailed,
    SaveFailed,
}

public sealed record MeetingSubmissionReadiness(
    MeetingWorkflowOutcome Outcome,
    Guid MeetingId,
    MeetingStatus Status,
    IReadOnlyDictionary<string, string> Errors)
{
    public bool Ready => Outcome == MeetingWorkflowOutcome.Success && Errors.Count == 0;
}

public sealed record MeetingHistoryResult(
    MeetingWorkflowOutcome Outcome,
    MeetingHistoryPage? Page = null)
{
    public static MeetingHistoryResult Success(MeetingHistoryPage page)
        => new(MeetingWorkflowOutcome.Success, page);

    public static MeetingHistoryResult Failure(MeetingWorkflowOutcome outcome) => new(outcome);
}
