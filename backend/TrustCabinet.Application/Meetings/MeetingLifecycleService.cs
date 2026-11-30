using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TrustCabinet.Application.Abstractions;
using TrustCabinet.Application.Agenda;
using TrustCabinet.Application.Calls;
using TrustCabinet.Application.Email;
using TrustCabinet.Application.Notifications;
using TrustCabinet.Application.Speaking;
using TrustCabinet.Application.Votes;
using TrustCabinet.Domain.Agenda;
using TrustCabinet.Domain.Entities;
using TrustCabinet.Domain.Enums;
using TrustCabinet.Domain.Meetings;
using TrustCabinet.Domain.Participants;

namespace TrustCabinet.Application.Meetings;

/// <summary>
/// Serializes Chair lifecycle commands with roster, scheduling and agenda mutations, and ends meetings left running as the
/// system (ADR-0062).
/// </summary>
public sealed class MeetingLifecycleService(
    IMeetingRepository meetings,
    IUnitOfWork unitOfWork,
    IAgendaMeetingEnd agendaEnd,
    ISpeakingMeetingEnd speakingEnd,
    IAgendaChangePublisher publisher,
    IVoteMeetingEnd voteEnd,
    IVoteChangePublisher votePublisher,
    INotificationService notifications,
    ICallRoomService rooms,
    TimeProvider clock,
    ILogger<MeetingLifecycleService> logger,
    IMeetingChangePublisher? changes = null,
    IEmailMessageRepository? emails = null,
    IOptions<EmailDeliveryOptions>? emailOptions = null) : IMeetingLifecycleService
{
    public async Task<MeetingWorkflowResult> TransitionAsync(
        Guid meetingId, MeetingTransitionCommand command, Guid actorId, CancellationToken ct = default)
    {
        if (command.Action is not (MeetingTransitionAction.Start or MeetingTransitionAction.End)
            || command.Reason is not null || command.AssignedApproverId is not null || command.OrganizerId is not null)
            return MeetingWorkflowResult.Failure(MeetingWorkflowOutcome.InvalidRequest);

        var starting = command.Action == MeetingTransitionAction.Start;
        EndEffects? end = null;
        Guid[] recipients = [];
        MeetingWorkflowResult result;
        try
        {
            result = await unitOfWork.ExecuteAsync(async token =>
            {
                var meeting = await meetings.FindWorkflowAsync(meetingId, forUpdate: true, token);
                if (meeting is null || !MeetingReadPolicy.CanRead(meeting, actorId))
                    return MeetingWorkflowResult.Failure(MeetingWorkflowOutcome.NotFound);

                var active = meeting.Participants.Where(ParticipantRules.Active).ToArray();
                // The Chair or the Secretary starts it (PO 20/11/2026: the Secretary often opens the meeting while
                // the Chair is on the way); only the Chair ends it.
                var actor = active.FirstOrDefault(p => p.UserId == actorId
                    && (p.Role == MeetingRole.Chair || (starting && p.Role == MeetingRole.Secretary)));
                if (actor is null)
                    return MeetingWorkflowResult.Failure(MeetingWorkflowOutcome.Forbidden);

                var from = starting ? MeetingStatus.Published : MeetingStatus.InProgress;
                if (meeting.Status != from || (starting &&
                    (active.Count(p => p.Role == MeetingRole.Chair) != 1 || !active.Any(p => p.Role == MeetingRole.Secretary))))
                    return MeetingWorkflowResult.Failure(MeetingWorkflowOutcome.StatusConflict);

                var now = AgendaExecution.UtcMicroseconds(clock.GetUtcNow());
                if (starting)
                {
                    meeting.ActualStartedAt = now;
                    // Whoever just started it is not told (as for Publish).
                    var told = MeetingInvitationRecipientPolicy.SelectSnapshot(meeting.Participants)
                        .Where(p => p.UserId != actorId).ToArray();
                    recipients = told.Select(p => p.UserId).ToArray();
                    QueueStartedEmails(meeting, told, now);
                }
                else
                {
                    end = await PrepareEndAsync(meeting, actorId, now, token);
                }

                meeting.Status = starting ? MeetingStatus.InProgress : MeetingStatus.Ended;
                meeting.UpdatedAt = now;
                var history = new MeetingStatusHistory
                {
                    Id = Guid.CreateVersion7(), MeetingId = meetingId, ActorId = actorId,
                    Action = starting ? MeetingHistoryAction.Start : MeetingHistoryAction.End,
                    FromStatus = from, ToStatus = meeting.Status, Reason = string.Empty,
                    OccurredAt = now, CreatedAt = now, UpdatedAt = now,
                };
                meeting.StatusHistory.Add(history);
                await meetings.AddHistoryAsync(history, token);
                await unitOfWork.SaveChangesAsync(token);
                var actorName = actor.User.FullName;
                return MeetingWorkflowResult.Success(MeetingDetails.From(meeting, actorId),
                    new MeetingHistoryRecord(history.Id, meetingId, history.Action, from, meeting.Status,
                        actorId, actorName, now, null, null));
            }, TransactionMode.ReadCommitted, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception error) when (error is PersistenceException or InvalidAgendaExecutionException)
        {
            logger.LogError(error.InnerException ?? error, "Could not perform {Action} for meeting {MeetingId}.", command.Action, meetingId);
            return MeetingWorkflowResult.Failure(MeetingWorkflowOutcome.SaveFailed);
        }

        // Commit is complete. Each awaited effect gets its own budget, independent of RequestAborted.
        // Effect failures are logged without changing the committed transition result.
        if (!result.Succeeded) return result;
        var record = result.History!;
        if (starting)
        {
            await AfterCommitAsync("notification", meetingId, record.Id, NotificationBudget, token =>
                notifications.QueueMeetingStartedAsync(meetingId, result.Meeting!.Title,
                    record.Id, record.OccurredAt, recipients, token));
        }
        else
        {
            await AfterEndAsync(meetingId, record.Id, end!);
        }
        return result;
    }

    /// <summary>
    /// Emails each member that the meeting has started, with the way in, beside the bell (Lộc, 30/11/2026: members not
    /// in the app missed the start). Staged in the start's own transaction, so a failed start sends nothing; the key
    /// holds the start's time, so a retry queues nothing twice. Guests keep the reminder email, which carries their link.
    /// </summary>
    private void QueueStartedEmails(Meeting meeting, IReadOnlyList<MeetingParticipant> told, DateTimeOffset now)
    {
        if (emails is null || told.Count == 0) return;
        var baseUrl = (emailOptions?.Value.ApplicationBaseUrl ?? "").TrimEnd('/');
        var inRoom = meeting.Mode != MeetingMode.InPerson && meeting.OnlineLink is null;
        var button = inRoom
            ? new EmailButton("Vào phòng họp", $"{baseUrl}/mgmt/meetings/{meeting.Id:D}/room")
            : new EmailButton("Xem cuộc họp", $"{baseUrl}/mgmt/meetings/{meeting.Id:D}");
        var place = MeetingInvitationEvents.PlaceOf(meeting);
        var subject = $"Cuộc họp đã bắt đầu: {meeting.Title}".Replace('\r', ' ').Replace('\n', ' ');
        if (subject.Length > 300) subject = subject[..(char.IsHighSurrogate(subject[299]) ? 299 : 300)];
        foreach (var p in told)
        {
            emails.Add(new EmailMessage
            {
                DeduplicationKey = $"{StartedKeyPrefix}{meeting.Id:D}:{now.ToUnixTimeSeconds()}:{p.UserId:D}",
                ToAddress = p.User.Email, Subject = subject,
                Body = $"Xin chào {p.User.FullName},\n\nCuộc họp \"{meeting.Title}\" đã bắt đầu lúc {EmailLayout.At(now)}.\n"
                    + (place.Length > 0 ? $"Địa điểm: {place}\n" : "") + $"\n{button.Label}: {button.Url}\n",
                HtmlBody = EmailTemplates.Started(p.User.FullName, meeting.Title, now, meeting.Mode.ToString(), place, button),
                MeetingId = meeting.Id, CreatedAt = now, UpdatedAt = now,
            });
        }
    }

    /// <summary>The start of every "meeting started" email's deduplication key.</summary>
    public const string StartedKeyPrefix = "email-started:";

    public async Task<bool> EndOverrunAsync(Guid meetingId, DateTimeOffset cutoff, string reason, CancellationToken ct = default)
    {
        EndEffects? end = null;
        var historyId = Guid.Empty;
        try
        {
            var ended = await unitOfWork.ExecuteAsync(async token =>
            {
                var meeting = await meetings.FindWorkflowAsync(meetingId, forUpdate: true, token);
                if (meeting is null || !MeetingRules.IsOverrun(meeting, cutoff)) return false;

                var now = AgendaExecution.UtcMicroseconds(clock.GetUtcNow());
                end = await PrepareEndAsync(meeting, null, now, token);
                meeting.Status = MeetingStatus.Ended;
                meeting.UpdatedAt = now;
                var history = new MeetingStatusHistory
                {
                    Id = Guid.CreateVersion7(), MeetingId = meetingId, ActorId = null,
                    Action = MeetingHistoryAction.AutoEnd, FromStatus = MeetingStatus.InProgress, ToStatus = MeetingStatus.Ended,
                    Reason = reason, OccurredAt = now, CreatedAt = now, UpdatedAt = now,
                };
                meeting.StatusHistory.Add(history);
                await meetings.AddHistoryAsync(history, token);
                await unitOfWork.SaveChangesAsync(token);
                historyId = history.Id;
                return true;
            }, TransactionMode.ReadCommitted, ct);
            if (!ended) return false;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception error) when (error is PersistenceException or InvalidAgendaExecutionException)
        {
            logger.LogError(error.InnerException ?? error, "Could not end overrunning meeting {MeetingId}.", meetingId);
            // The sweep ends every meeting through one shared change tracker, and the rollback leaves this meeting's
            // queued end there (rule R7); without this the next meeting's save would write it after all.
            unitOfWork.DiscardChanges();
            return false;
        }

        logger.LogInformation("Ended meeting {MeetingId} left running past its planned end.", meetingId);
        await AfterEndAsync(meetingId, historyId, end!);
        // The Chair's End is published by the transition endpoint; the system's has no request to do it.
        if (changes is not null) await changes.MeetingChangedAsync(meetingId);
        return true;
    }

    /// <summary>What ending does inside the meeting's transaction; the Chair's End and the system's share it.</summary>
    private sealed record EndEffects(AgendaChange Change, IReadOnlyList<VoteChange> DeletedDrafts, bool CloseRoom);

    private async Task<EndEffects> PrepareEndAsync(Meeting meeting, Guid? actorId, DateTimeOffset now, CancellationToken token)
    {
        var change = await agendaEnd.PrepareAsync(meeting.Id, now, token)
            ?? new AgendaChange(Guid.CreateVersion7(), meeting.Id, "MeetingEnded", null, null, now);
        // Readers refetch the queue on "MeetingEnded", so no speaking event of its own is needed.
        await speakingEnd.PrepareAsync(meeting.Id, now, token);
        meeting.ActualEndedAt = now;
        // A draft can only be opened while InProgress (BR-090), so none survives the end (PO 08/11/2026).
        var deletedDrafts = await voteEnd.DeleteDraftsAsync(meeting.Id, actorId, now, token);
        return new(change, deletedDrafts, meeting.Mode is MeetingMode.Online or MeetingMode.Hybrid);
    }

    private async Task AfterEndAsync(Guid meetingId, Guid historyId, EndEffects end)
    {
        await AfterCommitAsync("agenda event", meetingId, historyId, EffectBudget,
            token => publisher.PublishAsync(end.Change, token));
        // Drafts were seen by the Chair and Secretary only (BR-086, BR-087), so only they are told.
        foreach (var deleted in end.DeletedDrafts)
            await AfterCommitAsync("vote draft deletion", meetingId, historyId, EffectBudget,
                token => votePublisher.PublishAsync(deleted, managersOnly: true, token));
        if (end.CloseRoom)
            await AfterCommitAsync("room closure", meetingId, historyId, EffectBudget,
                token => rooms.CloseMeetingRoomAsync(meetingId, token));
    }

    /// <summary>A hub push or a LiveKit call: a stalled one must not hold the Chair's response for long.</summary>
    private static readonly TimeSpan EffectBudget = TimeSpan.FromSeconds(2);

    /// <summary>
    /// One insert into our own database. Under load (twenty Start requests released at once on a CI runner) it took
    /// past two seconds and was cancelled, so the attendees silently got no "Cuộc họp đã bắt đầu"; it gets more room.
    /// </summary>
    private static readonly TimeSpan NotificationBudget = TimeSpan.FromSeconds(10);

    private async Task AfterCommitAsync(string effect, Guid meetingId, Guid historyId, TimeSpan budget,
        Func<CancellationToken, Task> operation)
    {
        using var timeout = new CancellationTokenSource(budget);
        try { await operation(timeout.Token); }
        catch (Exception error)
        {
            logger.LogWarning(error, "Post-commit {Effect} failed for meeting {MeetingId}, history {HistoryId}.",
                effect, meetingId, historyId);
        }
    }
}
