using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using Microsoft.Extensions.Logging;
using TrustCabinet.Application.Abstractions;
using TrustCabinet.Application.Audit;
using TrustCabinet.Application.Meetings;
using TrustCabinet.Domain.Audit;
using TrustCabinet.Domain.Entities;
using TrustCabinet.Domain.Enums;
using TrustCabinet.Domain.Meetings;
using TrustCabinet.Domain.Participants;
using TrustCabinet.Domain.Summaries;

namespace TrustCabinet.Application.Summaries;

/// <summary>
/// SCRUM-36 — the AI draft of a meeting. The current Chair or Secretary asks for it once the meeting has started, reads
/// and corrects it, and reviews it; only then do the other participants see it. The AI writes nothing else: the minutes
/// (SCRUM-32) take the draft as their starting point, and a person is answerable for what they say.
/// </summary>
public sealed class SummaryService(IMeetingSummaryRepository summaries, ISummarySourceQuery sources, IUnitOfWork unitOfWork,
    IMeetingRepository meetings, ILanguageModel model, MeetingTranscriptReader transcript, TimeProvider clock,
    ILogger<SummaryService> logger, IAuditLogRepository auditLog, IMeetingChangePublisher? changes = null,
    IAiPromptRepository? prompts = null)
    : ISummaryService
{
    /// <summary>
    /// The other officer's open Biên bản tab, and the readers' once the draft is reviewed, re-read (minutesChanged): a
    /// draft asked for, started, written, failed, corrected or reviewed. Called after the write; the publisher logs its
    /// own failures.
    /// </summary>
    private async Task AnnounceAsync(Guid meetingId)
    {
        if (changes is not null) await changes.MinutesChangedAsync(meetingId);
    }

    /// <summary>Announces a successful request, edit or review once its write has committed.</summary>
    private async Task<SummaryOutcome> AnnounceAsync(Guid meetingId, SummaryOutcome outcome)
    {
        if (outcome.Failure == SummaryFailure.None) await AnnounceAsync(meetingId);
        return outcome;
    }

    /// <summary>
    /// Vietnamese letters are stored as they are: the default encoder writes each one as a six-character <c>\uXXXX</c>,
    /// which more than doubles the text and overflows the column well inside the documented limits.
    /// </summary>
    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
    };

    public async Task<SummaryOutcome> GetAsync(Guid meetingId, Guid actorId, CancellationToken ct = default)
    {
        try
        {
            return await ReadAsync(async token =>
            {
                var (meeting, failure) = await ReadableAsync(meetingId, actorId, token);
                if (meeting is null) return new SummaryOutcome(failure);
                var manages = Manages(meeting, actorId);
                var row = await summaries.FindWithPeopleAsync(meetingId, token);
                var visible = row is not null && (manages || row.ReviewedAt is not null);
                // Every meeting is written by the team's own model (ADR-0088), so readiness is that model's configuration.
                var ready = model.IsConfigured;
                return new(Data: new SummaryState(visible ? View(row!) : null, manages, ready,
                    manages ? await sources.ReadinessAsync(meetingId, token) : null,
                    manages && row is not null ? ReadInput(row)?.Facts : null));
            }, ct);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            logger.LogError((error as PersistenceException)?.InnerException ?? error, "Could not read the summary of meeting {MeetingId}", meetingId);
            return new(SummaryFailure.ReadFailed);
        }
    }

    public async Task<SummaryOutcome> GetInputForAuditAsync(Guid entryId, CancellationToken ct = default)
    {
        try
        {
            return await ReadAsync(async token =>
            {
                var entry = await auditLog.FindAsync(entryId, token);
                if (entry is not { Action: AuditActions.SummaryRequested, ObjectId: { } meetingId }) return new SummaryOutcome(SummaryFailure.NotFound);
                var meeting = await meetings.FindWorkflowAsync(meetingId, false, token);
                if (meeting is null) return new(SummaryFailure.NotFound);
                // The prompts hold what was said word for word: nothing of a Mật meeting reaches the log (Hải 20/11/2026).
                if (meeting.Sensitivity == Sensitivity.Secret) return new(Data: State(SummaryInputStates.Secret));
                var row = await summaries.FindByMeetingAsync(meetingId, false, token);
                // One draft a meeting, rewritten by each request: the entry's draft is the row's only while the row still
                // answers this request. The stored times are both cut to PostgreSQL's microsecond, so they match exactly;
                // the tolerance only absorbs a clock that keeps finer ticks.
                if (row is null || (row.RequestedAt - entry.OccurredAt).Duration() >= TimeSpan.FromMilliseconds(1))
                    return new(Data: State(SummaryInputStates.Replaced));
                if (row.Status is SummaryStatus.Queued or SummaryStatus.Running) return new(Data: State(SummaryInputStates.Pending));
                if (row.Status == SummaryStatus.Failed) return new(Data: State(SummaryInputStates.Failed));
                return ReadInput(row) is { } input
                    ? new(Data: new SummaryInputState(SummaryInputStates.Ready, meetingId, input, row.Model, row.GeneratedAt))
                    : new(Data: State(SummaryInputStates.NotKept));

                SummaryInputState State(string state) => new(state, meetingId, null, "", null);
            }, ct);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            logger.LogError((error as PersistenceException)?.InnerException ?? error, "Could not read the AI input of audit entry {EntryId}", entryId);
            return new(SummaryFailure.ReadFailed);
        }
    }

    public async Task<SummaryOutcome> RequestAsync(Guid meetingId, Guid actorId, CancellationToken ct = default)
    {
        try
        {
            return await AnnounceAsync(meetingId, await ReadAsync(async token =>
            {
                var (meeting, failure) = await ReadableAsync(meetingId, actorId, token);
                if (meeting is null) return new SummaryOutcome(failure);
                if (!Manages(meeting, actorId)) return new(SummaryFailure.Forbidden);
                // A draft summarises the whole meeting, so only once it has ended, and only from something said in it: from
                // the agenda and the votes alone the model has nothing to summarise and fills the gap itself (Khánh 19/11/2026).
                if (meeting.Status != MeetingStatus.Ended) return new(SummaryFailure.WrongMeetingStatus);
                if (await sources.CountSentencesAsync(meetingId, token) == 0) return new(SummaryFailure.NothingSaid);
                if (!model.IsConfigured) return new(SummaryFailure.AiUnavailable);
                var row = await summaries.FindByMeetingAsync(meetingId, true, token);
                if (row is { Status: SummaryStatus.Queued or SummaryStatus.Running }) return new(SummaryFailure.Busy);
                var now = clock.GetUtcNow();
                if (row is null)
                {
                    row = new MeetingSummary { MeetingId = meetingId };
                    summaries.Add(row);
                }
                row.Status = SummaryStatus.Queued;
                row.ErrorMessage = "";
                row.RequestedById = actorId;
                row.RequestedAt = now;
                row.UpdatedAt = now;
                // Who asked the AI, when, for which draft (Lộc 12/12/2026); the time is the key the log reads the draft's
                // input back by (ADR-0109). Saved with the request, so neither is kept without the other.
                auditLog.Add(new AuditLogEntry
                {
                    ActorId = actorId, Action = AuditActions.SummaryRequested, ObjectType = AuditActions.MeetingObjectType,
                    ObjectId = meetingId, OccurredAt = now, CreatedAt = now, UpdatedAt = now,
                    Details = JsonSerializer.Serialize(new
                    {
                        meetingId, summaryId = row.Id, role = HoldsChair(meeting, actorId) ? "Chair" : "Secretary",
                        regenerated = !string.IsNullOrEmpty(row.Content),
                    }),
                });
                await unitOfWork.SaveChangesAsync(token);
                return await GetAsync(meetingId, actorId, token);
            }, ct));
        }
        catch (UniqueConflictException error)
        {
            // Two requests at once: the unique meeting index lets one through, the other reads as busy.
            logger.LogWarning(error.InnerException ?? error, "Concurrent summary request for meeting {MeetingId}", meetingId);
            return new(SummaryFailure.Busy);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            logger.LogError((error as PersistenceException)?.InnerException ?? error, "Could not queue the summary of meeting {MeetingId}", meetingId);
            return new(SummaryFailure.SaveFailed);
        }
    }

    public async Task<SummaryOutcome> EditAsync(Guid meetingId, Guid actorId, SummaryEdit edit, CancellationToken ct = default)
    {
        try
        {
            return await AnnounceAsync(meetingId, await ReadAsync(async token =>
            {
                var (meeting, failure) = await ReadableAsync(meetingId, actorId, token);
                if (meeting is null) return new SummaryOutcome(failure);
                if (!Manages(meeting, actorId)) return new(SummaryFailure.Forbidden);
                var row = await summaries.FindByMeetingAsync(meetingId, true, token);
                var draft = row is null ? null : Read(row);
                if (row is null || draft is null) return new(SummaryFailure.NotDrafted);
                if (row.Status is SummaryStatus.Queued or SummaryStatus.Running) return new(SummaryFailure.Busy);
                var errors = Validate(edit);
                if (errors.Count > 0) return new(SummaryFailure.Invalid, Errors: errors);
                var content = JsonSerializer.Serialize(draft with
                {
                    Objectives = SummaryWriter.Tidy(edit.Objectives!), Discussion = SummaryWriter.Tidy(edit.Discussion!),
                    Conclusions = SummaryWriter.Tidy(edit.Conclusions!),
                }, Json);
                var now = clock.GetUtcNow();
                // Not while the AI writes it again: its draft would replace this edit unannounced, and minutes built from the
                // edit would date from after the new draft's reading and never read as behind. Checked in the write itself,
                // so a request queued since the read above still wins.
                var saved = await summaries.SaveEditAsync(row.Id, content, actorId, now, token);
                if (saved == 0) return new(SummaryFailure.Busy);
                return await GetAsync(meetingId, actorId, token);
            }, ct));
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            logger.LogError((error as PersistenceException)?.InnerException ?? error, "Could not save the summary of meeting {MeetingId}", meetingId);
            return new(SummaryFailure.SaveFailed);
        }
    }

    public async Task<SummaryOutcome> ReviewAsync(Guid meetingId, Guid actorId, bool confirmed, CancellationToken ct = default)
    {
        try
        {
            // One transaction: a review is never saved without the audit row that says who vouched for which text.
            var outcome = await unitOfWork.ExecuteAsync(async token =>
            {
                var (meeting, failure) = await ReadableAsync(meetingId, actorId, token);
                if (meeting is null) return new SummaryOutcome(failure);
                if (!Manages(meeting, actorId)) return new(SummaryFailure.Forbidden);
                var row = await summaries.FindByMeetingAsync(meetingId, true, token);
                if (row is null || Read(row) is null) return new(SummaryFailure.NotDrafted);
                // Nor reviewed while the AI writes it again: the mark would end up on a text nobody has read.
                if (row.Status is SummaryStatus.Queued or SummaryStatus.Running) return new(SummaryFailure.Busy);
                // The reviewer states they read the AI's text (Lộc 30/11/2026); the statement travels in the audit row.
                if (!confirmed) return new(SummaryFailure.NotConfirmed);
                var now = clock.GetUtcNow();
                var saved = await summaries.MarkReviewedAsync(row.Id, actorId, now, token);
                if (saved == 0) return new(SummaryFailure.Busy);
                auditLog.Add(new AuditLogEntry
                {
                    ActorId = actorId, Action = AuditActions.SummaryReviewed, ObjectType = AuditActions.MeetingObjectType,
                    ObjectId = meetingId, OccurredAt = now, CreatedAt = now, UpdatedAt = now,
                    Details = JsonSerializer.Serialize(new
                    {
                        meetingId, summaryId = row.Id, role = HoldsChair(meeting, actorId) ? "Chair" : "Secretary",
                        model = row.Model, generatedAt = row.GeneratedAt, editedAt = row.EditedAt,
                        // Which text was vouched for, without copying the meeting's content into the log.
                        contentSha256 = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(row.Content ?? ""))),
                        confirmed = true,
                    }),
                });
                await unitOfWork.SaveChangesAsync(token);
                return new SummaryOutcome();
            }, result => result.Failure == SummaryFailure.None, TransactionMode.ReadCommitted, ct);
            if (outcome.Failure != SummaryFailure.None) return outcome;
            await AnnounceAsync(meetingId);
            return await GetAsync(meetingId, actorId, ct);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            logger.LogError((error as PersistenceException)?.InnerException ?? error, "Could not review the summary of meeting {MeetingId}", meetingId);
            return new(SummaryFailure.SaveFailed);
        }
    }

    public async Task<bool> ProcessNextAsync(CancellationToken ct = default)
    {
        var next = await ReadAsync(summaries.FindNextQueuedAsync, ct);
        if (next is null) return false;
        // Claim it: only one worker turns Queued into Running.
        var claimed = await ReadAsync(token => summaries.ClaimAsync(next.Id, clock.GetUtcNow(), token), ct);
        if (claimed == 0) return true;
        await AnnounceAsync(next.MeetingId);

        string? content = null;
        var input = "";
        var error = "";
        // The draft is of the record as it stood now, when it is read: a line corrected while the model writes (minutes
        // on a laptop) is not in it, so the draft must read as behind that correction (readiness.transcriptChangedAt).
        var readAt = clock.GetUtcNow();
        try
        {
            var facts = await ReadAsync(token => FactsAsync(next.MeetingId, token), ct);
            // The administrator's wording of each instruction as it stands now (ADR-0115), the default for the rest.
            var said = prompts is null ? PromptSet.Default : AiPromptCatalog.Compose(await ReadAsync(prompts.ListAsync, ct));
            var writer = new SummaryWriter(model, clock, said);
            var draft = await writer.WriteAsync(facts, ct);
            content = JsonSerializer.Serialize(draft, Json);
            input = JsonSerializer.Serialize(writer.Input(facts), Json);
        }
        catch (LanguageModelException failure)
        {
            logger.LogWarning(failure, "The AI could not draft meeting {MeetingId}", next.MeetingId);
            error = failure.Message;
        }
        catch (Exception failure) when (failure is not OperationCanceledException)
        {
            logger.LogError((failure as PersistenceException)?.InnerException ?? failure, "Drafting meeting {MeetingId} failed", next.MeetingId);
            error = "Không viết được dự thảo. Vui lòng thử lại.";
        }

        var now = clock.GetUtcNow();
        if (content is not null)
        {
            try
            {
                // A new draft replaces the old one whole: what was reviewed or corrected was the old text.
                await ReadAsync(token => summaries.StoreDraftAsync(next.Id, content, input, model.Model, readAt, now, token), ct);
                await AnnounceAsync(next.MeetingId);
                return true;
            }
            catch (Exception failure) when (failure is not OperationCanceledException)
            {
                // Left Running, the job would block every later request and come back after each restart.
                logger.LogError((failure as PersistenceException)?.InnerException ?? failure, "Could not store the draft of meeting {MeetingId}", next.MeetingId);
                error = "Không lưu được dự thảo. Vui lòng thử lại.";
            }
        }
        await ReadAsync(token => summaries.MarkFailedAsync(next.Id, error, now, token), ct);
        await AnnounceAsync(next.MeetingId);
        return true;
    }

    public Task<int> RequeueInterruptedAsync(CancellationToken ct = default)
        => ReadAsync(summaries.RequeueRunningAsync, ct);

    private async Task<MeetingFacts> FactsAsync(Guid meetingId, CancellationToken ct)
    {
        var title = await sources.FindTitleAsync(meetingId, ct);
        var agenda = await sources.ListAgendaAsync(meetingId, ct);
        return new(title, agenda, await VoteLinesAsync(sources, meetingId, ct), await transcript.ReadAsync(meetingId, ct));
    }

    /// <summary>
    /// Each closed vote as one line, straight from the data and never through the model (as AI-eCabinet re-inserts its
    /// ballot lines): counts per option and the Chair's conclusion. Never who voted for what.
    /// </summary>
    internal static async Task<IReadOnlyList<string>> VoteLinesAsync(ISummarySourceQuery sources, Guid meetingId, CancellationToken ct)
    {
        var votes = await sources.ListClosedVotesAsync(meetingId, ct);
        return [.. votes.Select(v =>
        {
            var counts = v.Options.Sum(o => o.BallotCount) == 0
                ? "chưa có kết quả kiểm phiếu"
                : string.Join(", ", v.Options.Select(o => $"{o.Label} {o.BallotCount} phiếu"));
            var outcome = v.Conclusion switch
            {
                VoteConclusion.Passed => "Thông qua",
                VoteConclusion.NotPassed => "Không thông qua",
                VoteConclusion.Deferred => "Hoãn",
                _ => "chưa ghi nhận",
            };
            var note = string.IsNullOrWhiteSpace(v.ConclusionNote) ? "" : $" ({v.ConclusionNote.Trim()})";
            return $"{v.Title}{(v.IsAnonymous ? " (bỏ phiếu kín)" : "")}: {counts}. Kết luận: {outcome}{note}.";
        })];
    }

    private static Dictionary<string, string[]> Validate(SummaryEdit edit)
    {
        var errors = new Dictionary<string, string[]>();
        void Check(string field, string? text, int max)
        {
            if (string.IsNullOrWhiteSpace(text) || text.Length > max) errors[field] = [$"Nhập nội dung, tối đa {max:N0} ký tự."];
        }
        Check("objectives", edit.Objectives, SummaryLimits.Objectives);
        Check("discussion", edit.Discussion, SummaryLimits.Discussion);
        Check("conclusions", edit.Conclusions, SummaryLimits.Conclusions);
        return errors;
    }

    internal static SummaryDraft? Read(MeetingSummary row)
    {
        // A rerun keeps the last draft readable until the new one lands.
        if (string.IsNullOrEmpty(row.Content)) return null;
        try
        {
            return JsonSerializer.Deserialize<SummaryDraft>(row.Content, Json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>The input kept with the draft; null for a draft written before it was kept (ADR-0109).</summary>
    internal static SummaryInput? ReadInput(MeetingSummary row)
    {
        if (string.IsNullOrEmpty(row.AiInput)) return null;
        try
        {
            return JsonSerializer.Deserialize<SummaryInput>(row.AiInput, Json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static SummaryView View(MeetingSummary row) => new(row.Status.ToString(), Read(row), row.Model,
        string.IsNullOrEmpty(row.Content) ? null : row.GeneratedAt, row.RequestedAt, Person(row.RequestedBy), row.ErrorMessage,
        Person(row.ReviewedBy), row.ReviewedAt, Person(row.EditedBy), row.EditedAt);

    private static SummaryPerson? Person(User? user) => user is null ? null : new(user.Id, user.FullName);

    /// <summary>The current Chair or Secretary (BR-114, BR-115's pair): they own the record of the meeting.</summary>
    internal static bool Manages(Meeting meeting, Guid actor) => meeting.Participants.Any(p => p.MeetingId == meeting.Id
        && p.UserId == actor && (p.Role == MeetingRole.Chair || p.Role == MeetingRole.Secretary) && ParticipantRules.Active(p));

    private static bool HoldsChair(Meeting meeting, Guid actor) => meeting.Participants.Any(p => p.MeetingId == meeting.Id
        && p.UserId == actor && p.Role == MeetingRole.Chair && ParticipantRules.Active(p));

    private async Task<(Meeting? Meeting, SummaryFailure Failure)> ReadableAsync(Guid meetingId, Guid actorId, CancellationToken ct)
    {
        if (!await meetings.IsUserActiveAsync(actorId, ct)) return (null, SummaryFailure.Inactive);
        var meeting = await meetings.FindWorkflowAsync(meetingId, false, ct);
        if (meeting is null || !MeetingReadPolicy.CanRead(meeting, actorId)) return (null, SummaryFailure.NotFound);
        return (meeting, SummaryFailure.None);
    }

    /// <summary>Repository calls with no transaction of their own, a few conditional writes among them, as before.</summary>
    private Task<T> ReadAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken ct)
        => unitOfWork.ExecuteAsync(work, TransactionMode.None, ct);
}
