using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using TrustCabinet.Application.Abstractions;
using TrustCabinet.Application.Summaries;
using TrustCabinet.Application.Tests.Fakes;
using TrustCabinet.Domain.Audit;
using TrustCabinet.Domain.Entities;
using TrustCabinet.Domain.Enums;
using TrustCabinet.Domain.Participants;

namespace TrustCabinet.Application.Tests.Summaries;

public sealed class SummaryServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 4, 2, 0, 0, TimeSpan.Zero);

    private readonly FakeMeetingSummaryRepository _summaries = new();
    private readonly FakeSummarySourceQuery _sources = new();
    private readonly FakeMeetingTranscriptQuery _transcript = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeAuditLog _audit = new();
    private readonly FakeMeetingRepository _meetings = new();
    private readonly FakeLanguageModel _local = new("qwen-local");
    private readonly Guid _secretary = Guid.CreateVersion7();
    private readonly Guid _member = Guid.CreateVersion7();
    private readonly Guid _meeting = Guid.CreateVersion7();

    public SummaryServiceTests()
    {
        MeetingParticipant Participant(Guid userId, MeetingRole role) => new()
        {
            MeetingId = _meeting, UserId = userId, Role = role, AssignmentStatus = AssignmentStatus.Current,
            Response = InvitationResponse.Accepted,
            User = new User { Id = userId, FullName = role.ToString(), Email = "u@trustcabinet.local", IsActive = true },
        };
        _meetings.Meetings.Add(new Meeting
        {
            Id = _meeting, Title = "Họp giao ban", Status = MeetingStatus.Ended, Sensitivity = Sensitivity.Normal,
            PlannedStartTime = Now.AddHours(-2), PlannedEndTime = Now.AddHours(-1), CreatedAt = Now, UpdatedAt = Now,
            Participants = [Participant(_secretary, MeetingRole.Secretary), Participant(_member, MeetingRole.Member)],
        });
        _meetings.ActiveUsers.UnionWith([_secretary, _member]);
    }

    private SummaryService Service(DateTimeOffset? at = null) => new(_summaries, _sources, _unitOfWork, _meetings, _local,
        new MeetingTranscriptReader(_transcript), new FixedClock(at ?? Now), NullLogger<SummaryService>.Instance, _audit);

    private AuditLogEntry Requested() => Assert.Single(_audit.Rows, a => a.Action == AuditActions.SummaryRequested);

    [Fact]
    public async Task The_secretary_queues_a_draft_and_reads_it_back_as_queued()
    {
        var outcome = await Service().RequestAsync(_meeting, _secretary);

        Assert.Equal(SummaryFailure.None, outcome.Failure);
        var row = Assert.Single(_summaries.Rows);
        Assert.Equal(SummaryStatus.Queued, row.Status);
        Assert.Equal(_secretary, row.RequestedById);
        Assert.Equal("Queued", Assert.IsType<SummaryState>(outcome.Data).Summary!.Status);
        Assert.Equal(1, _unitOfWork.Saves);
        Assert.All(_unitOfWork.Modes, mode => Assert.Equal(TransactionMode.None, mode));
    }

    [Fact]
    public async Task A_member_who_is_neither_officer_may_not_ask_for_a_draft()
    {
        var outcome = await Service().RequestAsync(_meeting, _member);

        Assert.Equal(SummaryFailure.Forbidden, outcome.Failure);
        Assert.Empty(_summaries.Rows);
    }

    [Fact]
    public async Task A_meeting_still_running_has_no_draft_yet()
    {
        // Khánh 19/11/2026: a draft summarises the whole meeting, so only once it has ended.
        _meetings.Meetings[0].Status = MeetingStatus.InProgress;

        var outcome = await Service().RequestAsync(_meeting, _secretary);

        Assert.Equal(SummaryFailure.WrongMeetingStatus, outcome.Failure);
        Assert.Empty(_summaries.Rows);
    }

    [Fact]
    public async Task A_meeting_where_nothing_was_said_has_nothing_to_summarise()
    {
        _sources.Sentences = 0;

        var outcome = await Service().RequestAsync(_meeting, _secretary);

        Assert.Equal(SummaryFailure.NothingSaid, outcome.Failure);
        Assert.Empty(_summaries.Rows);
    }

    [Fact]
    public async Task Two_requests_at_once_answer_the_loser_as_busy()
    {
        _unitOfWork.FailNextSave = new UniqueConflictException(UniqueConflict.Unknown);

        var outcome = await Service().RequestAsync(_meeting, _secretary);

        Assert.Equal(SummaryFailure.Busy, outcome.Failure);
    }

    [Fact]
    public async Task Any_other_storage_failure_while_queueing_is_a_failed_save()
    {
        _unitOfWork.FailNextSave = new PersistenceUnavailableException();

        var outcome = await Service().RequestAsync(_meeting, _secretary);

        Assert.Equal(SummaryFailure.SaveFailed, outcome.Failure);
    }

    [Fact]
    public async Task A_storage_failure_while_reading_is_a_failed_read()
    {
        _summaries.Fail = new PersistenceUnavailableException();

        var outcome = await Service().GetAsync(_meeting, _secretary);

        Assert.Equal(SummaryFailure.ReadFailed, outcome.Failure);
    }

    [Fact]
    public async Task The_worker_writes_the_draft_with_the_in_house_model()
    {
        await Service().RequestAsync(_meeting, _secretary);

        Assert.True(await Service().ProcessNextAsync());

        var row = Assert.Single(_summaries.Rows);
        Assert.Equal(SummaryStatus.Ready, row.Status);
        Assert.Equal("qwen-local", row.Model);
        Assert.Contains("Rà soát tiến độ.", row.Content);
        Assert.False(await Service().ProcessNextAsync());
    }

    [Fact]
    public async Task A_request_is_logged_with_who_asked_and_for_which_draft()
    {
        // Lộc 12/12/2026: asking the AI for a draft leaves a row in the audit log.
        await Service().RequestAsync(_meeting, _secretary);

        var entry = Requested();
        Assert.Equal(_secretary, entry.ActorId);
        Assert.Equal(_meeting, entry.ObjectId);
        Assert.Equal(AuditActions.MeetingObjectType, entry.ObjectType);
        Assert.Equal(Now, entry.OccurredAt);
        var details = JsonDocument.Parse(entry.Details).RootElement;
        Assert.Equal(Assert.Single(_summaries.Rows).Id, details.GetProperty("summaryId").GetGuid());
        Assert.Equal("Secretary", details.GetProperty("role").GetString());
        Assert.False(details.GetProperty("regenerated").GetBoolean());
    }

    [Fact]
    public async Task A_refused_request_is_not_logged()
    {
        await Service().RequestAsync(_meeting, _member);

        Assert.DoesNotContain(_audit.Rows, a => a.Action == AuditActions.SummaryRequested);
    }

    [Fact]
    public async Task The_worker_keeps_what_the_ai_was_given_and_the_request_entry_reads_it_back()
    {
        // ADR-0109: the rules, each prompt and each answer are kept with the draft they wrote; the log reads them back
        // from the entry of the request (Lộc 12/12/2026).
        await Service().RequestAsync(_meeting, _secretary);
        var pending = Assert.IsType<SummaryInputState>((await Service().GetInputForAuditAsync(Requested().Id)).Data);
        Assert.Equal(SummaryInputStates.Pending, pending.State);
        Assert.Null(pending.Input);

        await Service().ProcessNextAsync();
        var state = Assert.IsType<SummaryInputState>((await Service().GetInputForAuditAsync(Requested().Id)).Data);

        Assert.Equal(SummaryInputStates.Ready, state.State);
        Assert.Equal(_meeting, state.MeetingId);
        Assert.Equal("qwen-local", state.Model);
        var input = Assert.IsType<SummaryInput>(state.Input);
        Assert.Equal(_local.Systems[0], input.Rules);
        Assert.Equal(_local.Systems.Count, input.Calls.Count);
        Assert.Equal(SummaryWriter.OverviewStep, input.Calls[^1].Step);
        Assert.Contains("TÊN CUỘC HỌP: Họp giao ban", input.Calls[^1].Prompt);
        Assert.Equal(_local.Answer, input.Calls[^1].Answer);
        Assert.Equal("Họp giao ban", input.Facts.Title);
    }

    [Fact]
    public async Task A_later_request_replaces_the_input_the_earlier_entry_pointed_to()
    {
        await Service().RequestAsync(_meeting, _secretary);
        await Service().ProcessNextAsync();
        var first = Requested().Id;

        await Service(Now.AddMinutes(5)).RequestAsync(_meeting, _secretary);
        await Service(Now.AddMinutes(5)).ProcessNextAsync();

        var earlier = Assert.IsType<SummaryInputState>((await Service().GetInputForAuditAsync(first)).Data);
        Assert.Equal(SummaryInputStates.Replaced, earlier.State);
        Assert.Null(earlier.Input);
        var later = _audit.Rows.Single(a => a.Action == AuditActions.SummaryRequested && a.Id != first);
        Assert.True(JsonDocument.Parse(later.Details).RootElement.GetProperty("regenerated").GetBoolean());
        Assert.Equal(SummaryInputStates.Ready,
            Assert.IsType<SummaryInputState>((await Service().GetInputForAuditAsync(later.Id)).Data).State);
    }

    [Fact]
    public async Task A_failed_run_has_no_input_and_a_secret_meeting_shows_none()
    {
        await Service().RequestAsync(_meeting, _secretary);
        _local.Fail = new LanguageModelException("Máy AI không trả lời.");
        await Service().ProcessNextAsync();
        Assert.Equal(SummaryInputStates.Failed,
            Assert.IsType<SummaryInputState>((await Service().GetInputForAuditAsync(Requested().Id)).Data).State);

        // Hải 20/11/2026: the log shows nothing of what was said in a Mật meeting.
        _meetings.Meetings.Single().Sensitivity = Sensitivity.Secret;
        var secret = Assert.IsType<SummaryInputState>((await Service().GetInputForAuditAsync(Requested().Id)).Data);
        Assert.Equal(SummaryInputStates.Secret, secret.State);
        Assert.Null(secret.Input);
    }

    [Fact]
    public async Task Only_a_request_entry_has_an_input()
    {
        _audit.Rows.Add(new AuditLogEntry
        {
            Action = AuditActions.SummaryReviewed, ObjectType = AuditActions.MeetingObjectType, ObjectId = _meeting,
            OccurredAt = Now, Details = "{}",
        });

        Assert.Equal(SummaryFailure.NotFound, (await Service().GetInputForAuditAsync(_audit.Rows[0].Id)).Failure);
        Assert.Equal(SummaryFailure.NotFound, (await Service().GetInputForAuditAsync(Guid.CreateVersion7())).Failure);
    }

    [Fact]
    public async Task A_draft_written_without_its_input_has_none_to_show()
    {
        _summaries.Rows.Add(new MeetingSummary
        {
            MeetingId = _meeting, Status = SummaryStatus.Ready, Content = "{}", Model = "old", RequestedById = _secretary,
            RequestedAt = Now,
        });
        _audit.Rows.Add(new AuditLogEntry
        {
            ActorId = _secretary, Action = AuditActions.SummaryRequested, ObjectType = AuditActions.MeetingObjectType,
            ObjectId = _meeting, OccurredAt = Now, Details = "{}",
        });

        var state = Assert.IsType<SummaryInputState>((await Service().GetInputForAuditAsync(Requested().Id)).Data);

        Assert.Equal(SummaryInputStates.NotKept, state.State);
        Assert.Null(state.Input);
    }

    [Fact]
    public async Task A_model_that_cannot_answer_leaves_the_draft_failed_with_its_message()
    {
        await Service().RequestAsync(_meeting, _secretary);
        _local.Fail = new LanguageModelException("Máy AI không trả lời.");

        Assert.True(await Service().ProcessNextAsync());

        var row = Assert.Single(_summaries.Rows);
        Assert.Equal(SummaryStatus.Failed, row.Status);
        Assert.Equal("Máy AI không trả lời.", row.ErrorMessage);
    }

    [Fact]
    public async Task A_restart_puts_an_interrupted_draft_back_in_the_queue()
    {
        _summaries.Rows.Add(new MeetingSummary { MeetingId = _meeting, Status = SummaryStatus.Running });

        Assert.Equal(1, await Service().RequeueInterruptedAsync());
        Assert.Equal(SummaryStatus.Queued, _summaries.Rows[0].Status);
    }

    private MeetingSummary Drafted(SummaryStatus status = SummaryStatus.Ready)
    {
        var row = new MeetingSummary
        {
            MeetingId = _meeting, Status = status, RequestedById = _secretary, RequestedAt = Now, Model = "qwen-local",
            GeneratedAt = Now, Content = System.Text.Json.JsonSerializer.Serialize(
                new SummaryDraft("Mục tiêu.", "Thảo luận.", "Kết luận.", []), SummaryService.Json),
        };
        _summaries.Rows.Add(row);
        return row;
    }

    [Fact]
    public async Task Reviewing_the_draft_records_who_reviewed_which_text_in_the_same_transaction()
    {
        // Lộc 30/11/2026: the approval of the AI draft leaves an audit row, saved with the mark itself.
        var row = Drafted();

        var outcome = await Service().ReviewAsync(_meeting, _secretary, confirmed: true);

        Assert.Equal(SummaryFailure.None, outcome.Failure);
        Assert.Equal(_secretary, row.ReviewedById);
        var entry = Assert.Single(_audit.Rows);
        Assert.Equal(TrustCabinet.Domain.Audit.AuditActions.SummaryReviewed, entry.Action);
        Assert.Equal(TrustCabinet.Domain.Audit.AuditActions.MeetingObjectType, entry.ObjectType);
        Assert.Equal((_secretary, _meeting, Now), (entry.ActorId, entry.ObjectId, entry.OccurredAt));
        using var details = System.Text.Json.JsonDocument.Parse(entry.Details!);
        Assert.Equal(row.Id, details.RootElement.GetProperty("summaryId").GetGuid());
        Assert.Equal("Secretary", details.RootElement.GetProperty("role").GetString());
        Assert.True(details.RootElement.GetProperty("confirmed").GetBoolean());
        Assert.Equal(64, details.RootElement.GetProperty("contentSha256").GetString()!.Length);
        Assert.DoesNotContain("Thảo luận", entry.Details);
        Assert.Equal((1, 1, 0), (_unitOfWork.Commits, _unitOfWork.Saves, _unitOfWork.Rollbacks));
        Assert.Contains(TransactionMode.ReadCommitted, _unitOfWork.Modes);
    }

    [Fact]
    public async Task Reviewing_without_confirming_the_draft_was_read_marks_nothing_and_logs_nothing()
    {
        var row = Drafted();

        var outcome = await Service().ReviewAsync(_meeting, _secretary, confirmed: false);

        Assert.Equal(SummaryFailure.NotConfirmed, outcome.Failure);
        Assert.Null(row.ReviewedById);
        Assert.Empty(_audit.Rows);
        Assert.Equal(0, _unitOfWork.Saves);
    }

    [Fact]
    public async Task A_member_is_refused_before_the_confirmation_is_considered()
    {
        Drafted();

        var outcome = await Service().ReviewAsync(_meeting, _member, confirmed: false);

        Assert.Equal(SummaryFailure.Forbidden, outcome.Failure);
        Assert.Empty(_audit.Rows);
    }

    [Fact]
    public async Task A_review_whose_audit_row_cannot_be_saved_is_rolled_back_and_reported()
    {
        Drafted();
        _unitOfWork.FailNextSave = new PersistenceUnavailableException();

        var outcome = await Service().ReviewAsync(_meeting, _secretary, confirmed: true);

        Assert.Equal(SummaryFailure.SaveFailed, outcome.Failure);
        Assert.Equal((0, 1), (_unitOfWork.Commits, _unitOfWork.Rollbacks));
    }
}
