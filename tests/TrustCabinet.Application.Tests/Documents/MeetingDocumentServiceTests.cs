using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using TrustCabinet.Application.Abstractions;
using TrustCabinet.Application.Documents;
using TrustCabinet.Application.Participants;
using TrustCabinet.Application.Tests.Fakes;
using TrustCabinet.Domain.Enums;
using TrustCabinet.Domain.Participants;
using TrustCabinet.Domain.Documents;
using TrustCabinet.Domain.Entities;

namespace TrustCabinet.Application.Tests.Documents;

public sealed class MeetingDocumentServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 4, 2, 0, 0, TimeSpan.Zero);

    private readonly FakeMeetingRepository _meetings = new();
    private readonly FakeMeetingDocumentRepository _documents = new();
    private readonly FakeMeetingDocumentAttacher _attacher = new();
    private readonly FakeStoredFileRepository _storedFiles = new();
    private readonly FakeFileStorage _storage = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeAuditService _audit = new();
    private readonly FakeAgendaEffects _agenda;
    private readonly FakeDocumentWatermarker _watermarker = new();
    private readonly Guid _secretary = Guid.CreateVersion7();
    private readonly Guid _meeting = Guid.CreateVersion7();

    public MeetingDocumentServiceTests()
    {
        _agenda = new FakeAgendaEffects(_unitOfWork);
    }

    private MeetingDocumentService Service() => new(_meetings, _documents, _attacher,
        new StoredFileWriter(_storedFiles, _storage, _unitOfWork, new FixedClock(Now),
            Options.Create(new FileStorageOptions()), NullLogger<StoredFileWriter>.Instance),
        _storage, _audit, _agenda, _watermarker, _unitOfWork, new FixedClock(Now),
        NullLogger<MeetingDocumentService>.Instance);

    private void SeedManagerMeeting(MeetingStatus status = MeetingStatus.InProgress)
    {
        _meetings.Meetings.Add(new Meeting
        {
            Id = _meeting,
            Title = "Họp giao ban",
            Status = status,
            Sensitivity = Sensitivity.Normal,
            PlannedStartTime = Now.AddHours(-1),
            PlannedEndTime = Now.AddHours(1),
            CreatedAt = Now,
            UpdatedAt = Now,
            Participants =
            [
                new MeetingParticipant
                {
                    MeetingId = _meeting, UserId = _secretary, Role = MeetingRole.Secretary,
                    AssignmentStatus = AssignmentStatus.Current, Response = InvitationResponse.Accepted,
                    User = new User { Id = _secretary, FullName = "Thư ký", Email = "Thư ký@trustcabinet.local", IsActive = true },
                },
            ],
        });
        _meetings.ActiveUsers.Add(_secretary);
    }

    [Fact]
    public async Task Listing_groups_documents_and_votes_in_one_read()
    {
        SeedManagerMeeting();
        var groups = new MeetingDocumentList(_meeting, null, [], [], []);
        _documents.List = groups;
        _documents.VoteGroups.Add(new MeetingDocumentVoteGroup(Guid.CreateVersion7(), "Biểu quyết 1", "Open", true, []));

        var outcome = await Service().ListAsync(_meeting, new ParticipantActor(_secretary));

        Assert.Equal(DocumentReadFailure.None, outcome.Failure);
        Assert.NotNull(outcome.List);
        Assert.Single(outcome.List.Votes);
        Assert.Equal([TransactionMode.None], _unitOfWork.Modes);
        Assert.Equal(["list", "vote-groups"], _documents.Calls);
        Assert.Equal(0, _unitOfWork.Commits);
    }

    [Fact]
    public async Task Listing_answers_NotFound_for_a_meeting_the_reader_cannot_see()
    {
        SeedManagerMeeting();
        var outsider = Guid.CreateVersion7();

        var outcome = await Service().ListAsync(_meeting, new ParticipantActor(outsider));

        Assert.Equal(DocumentReadFailure.NotFound, outcome.Failure);
        Assert.Null(outcome.List);
        Assert.Empty(_documents.Calls);
    }

    [Fact]
    public async Task Listing_maps_a_database_failure_to_read_failed()
    {
        SeedManagerMeeting();
        _documents.Fail = new PersistenceUnavailableException();

        var outcome = await Service().ListAsync(_meeting, new ParticipantActor(_secretary));

        Assert.Equal(DocumentReadFailure.ReadFailed, outcome.Failure);
        Assert.Null(outcome.List);
    }

    [Fact]
    public async Task Uploading_stores_bytes_then_rows_in_one_transaction()
    {
        SeedManagerMeeting();
        _attacher.UploadResult.Add(new UploadedMeetingDocument(Guid.CreateVersion7(), "a.pdf",
            "application/pdf", 3, 1));
        var file = new DocumentUploadFile("a.pdf", "application/pdf", 3, new string('a', 64), 1,
            () => new MemoryStream([1, 2, 3]));

        var outcome = await Service().UploadAsync(_meeting, _secretary, [file]);

        Assert.Equal(DocumentUploadFailure.None, outcome.Failure);
        Assert.Single(outcome.Documents!);
        Assert.Single(_storedFiles.Added);
        Assert.Equal(["add-uploads"], _attacher.Calls);
        Assert.Equal(2, _unitOfWork.Commits);
        Assert.Equal([TransactionMode.ReadCommitted, TransactionMode.ReadCommitted], _unitOfWork.Modes);
        Assert.Equal(2, _unitOfWork.Saves);
    }

    [Fact]
    public async Task Removing_a_missing_document_answers_NotInMeeting_without_saving()
    {
        SeedManagerMeeting();

        var outcome = await Service().RemoveAsync(_meeting, Guid.CreateVersion7(), _secretary);

        Assert.Equal(DocumentUploadFailure.NotInMeeting, outcome.Failure);
        Assert.Equal(0, _unitOfWork.Saves);
        Assert.Equal(1, _unitOfWork.Commits);
    }

    private void SeedAttachedFile()
    {
        _documents.AttachedFile = new AttachedDocumentFile("Báo cáo.docx", "stored-files/m1", DocumentFileRules.DocxContentType, 3);
        _storage.Objects["stored-files/m1"] = [1, 2, 3];
    }

    [Fact]
    public async Task A_download_is_a_copy_stamped_with_the_reader_and_the_time_and_a_view_is_not()
    {
        SeedManagerMeeting(MeetingStatus.Published);
        SeedAttachedFile();
        _documents.ReaderIdentity = new("Trần Thị B", "b@trustcabinet.local");

        var view = await Service().OpenContentAsync(_meeting, Guid.CreateVersion7(), new ParticipantActor(_secretary), false);
        Assert.Equal(3, view.Content!.ByteSize);
        Assert.Empty(_watermarker.Stamps);

        var download = await Service().OpenContentAsync(_meeting, Guid.CreateVersion7(), new ParticipantActor(_secretary), true);

        // 02:00 UTC is 09:00 in Hanoi, whatever the server's zone (ADR-0103).
        const string line = "Trần Thị B · b@trustcabinet.local · 09:00 04/11/2026";
        Assert.Equal([(DocumentFileRules.DocxContentType, line)], _watermarker.Stamps);
        using var reader = new StreamReader(download.Content!.Content);
        Assert.Equal(line, await reader.ReadLineAsync());
        Assert.Equal(download.Content.Content.Length, download.Content.ByteSize);
        // A Normal meeting's download is not audited (ADR-0089); the stamp names the reader instead.
        Assert.Empty(_audit.Actions);
    }

    [Fact]
    public async Task A_file_that_cannot_be_stamped_is_not_handed_over()
    {
        SeedManagerMeeting(MeetingStatus.Published);
        SeedAttachedFile();
        _watermarker.Refuse = true;

        var outcome = await Service().OpenContentAsync(_meeting, Guid.CreateVersion7(), new ParticipantActor(_secretary), true);

        Assert.Equal(DocumentReadFailure.WatermarkFailed, outcome.Failure);
        Assert.Null(outcome.Content);
    }

    [Fact]
    public async Task A_secret_meetings_view_is_a_stamped_copy_and_its_audit_row_records_the_line()
    {
        SeedManagerMeeting(MeetingStatus.Published);
        _meetings.Meetings[0].Sensitivity = Sensitivity.Secret;
        SeedAttachedFile();
        _documents.ReaderIdentity = new("Trần Thị B", "b@trustcabinet.local");

        var view = await Service().OpenContentAsync(_meeting, Guid.CreateVersion7(), new ParticipantActor(_secretary), false);

        // Viewing is all a Secret meeting's reader gets, so the viewer's bytes are not the clean original (review
        // 03–10/12/2026, ADR-0103).
        const string line = "Trần Thị B · b@trustcabinet.local · 09:00 04/11/2026";
        Assert.Equal([(DocumentFileRules.DocxContentType, line)], _watermarker.Stamps);
        using var reader = new StreamReader(view.Content!.Content);
        Assert.Equal(line, await reader.ReadLineAsync());
        Assert.Equal(view.Content.Content.Length, view.Content.ByteSize);
        Assert.Equivalent(new { watermark = line }, _audit.Details.Single());
    }

    [Fact]
    public async Task A_secret_document_that_cannot_be_stamped_is_not_shown()
    {
        SeedManagerMeeting(MeetingStatus.Published);
        _meetings.Meetings[0].Sensitivity = Sensitivity.Secret;
        SeedAttachedFile();
        _watermarker.Refuse = true;

        var outcome = await Service().OpenContentAsync(_meeting, Guid.CreateVersion7(), new ParticipantActor(_secretary), false);

        Assert.Equal(DocumentReadFailure.WatermarkFailed, outcome.Failure);
        Assert.Empty(_audit.Actions);
    }

    [Fact]
    public async Task A_store_that_fails_while_the_copy_is_read_is_try_again_not_cannot_be_stamped()
    {
        SeedManagerMeeting(MeetingStatus.Published);
        SeedAttachedFile();
        _watermarker.Throw = new IOException("connection reset");

        var outcome = await Service().OpenContentAsync(_meeting, Guid.CreateVersion7(), new ParticipantActor(_secretary), true);

        Assert.Equal(DocumentReadFailure.ReadFailed, outcome.Failure);
        Assert.Null(outcome.Content);
    }

    [Fact]
    public async Task A_reader_with_no_name_to_stamp_is_refused_as_cannot_be_stamped_not_try_again()
    {
        SeedManagerMeeting(MeetingStatus.Published);
        SeedAttachedFile();
        _documents.ReaderIdentity = null;

        var outcome = await Service().OpenContentAsync(_meeting, Guid.CreateVersion7(), new ParticipantActor(_secretary), true);

        Assert.Equal(DocumentReadFailure.WatermarkFailed, outcome.Failure);
        Assert.Empty(_watermarker.Stamps);
    }
}
