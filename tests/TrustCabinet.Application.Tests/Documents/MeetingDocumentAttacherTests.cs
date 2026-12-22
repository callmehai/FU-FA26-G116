using TrustCabinet.Application.Documents;
using TrustCabinet.Application.Tests.Fakes;
using TrustCabinet.Domain.Documents;
using TrustCabinet.Domain.Entities;

namespace TrustCabinet.Application.Tests.Documents;

public sealed class MeetingDocumentAttacherTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 4, 2, 0, 0, TimeSpan.Zero);

    private readonly FakeMeetingDocumentRepository _documents = new();
    private readonly FakePersonalLibraryRepository _library = new();
    private readonly Guid _actor = Guid.CreateVersion7();
    private readonly Guid _meetingId = Guid.CreateVersion7();
    private readonly Guid _itemId = Guid.CreateVersion7();

    private MeetingDocumentAttacher Attacher() => new(_documents, _library);

    private static Meeting Meeting(Guid id) => new()
    {
        Id = id,
        Title = "Họp giao ban",
        PlannedStartTime = new DateTimeOffset(2026, 10, 23, 18, 30, 0, TimeSpan.Zero),
    };

    [Fact]
    public async Task Adding_library_documents_links_a_file_already_in_the_meeting()
    {
        var storedFile = Guid.CreateVersion7();
        var libraryId = Guid.CreateVersion7();
        _documents.LibraryDocuments.Add(new Document
        {
            Id = libraryId,
            OwnerId = _actor,
            StoredFileId = storedFile,
            FileName = "a.pdf",
            StoredFile = new StoredFile { Id = storedFile, StorageKey = "stored-files/x", OriginalFileName = "a.pdf", ContentType = "application/pdf", ContentSha256 = new string('a', 64), ByteSize = 3 },
        });
        var meetingDocumentId = Guid.CreateVersion7();
        _documents.MeetingDocuments.Add(new MeetingDocument
        {
            Id = meetingDocumentId,
            MeetingId = _meetingId,
            StoredFileId = storedFile,
            FileName = "a.pdf",
        });

        var (failure, added) = await Attacher().AddLibraryDocumentsAsync(Meeting(_meetingId), _actor,
            [libraryId], Now, _itemId, null, default);

        Assert.Equal(DocumentUploadFailure.None, failure);
        Assert.Empty(added);
        var link = Assert.Single(_documents.AgendaLinks);
        Assert.Equal(meetingDocumentId, link.MeetingDocumentId);
        Assert.Equal(_itemId, link.AgendaItemId);
        Assert.Empty(_documents.VoteLinks);
    }

    [Fact]
    public async Task Adding_a_missing_library_document_answers_LibraryUnavailable()
    {
        var (failure, added) = await Attacher().AddLibraryDocumentsAsync(Meeting(_meetingId), _actor,
            [Guid.CreateVersion7()], Now, null, null, default);

        Assert.Equal(DocumentUploadFailure.LibraryUnavailable, failure);
        Assert.Empty(added);
    }

    [Fact]
    public async Task Adding_uploads_creates_the_upload_folder_on_first_use()
    {
        var storedFile = new StoredFile
        {
            Id = Guid.CreateVersion7(),
            StorageKey = "stored-files/a",
            ContentSha256 = new string('a', 64),
            ContentType = "application/pdf",
            ByteSize = 3,
            PageCount = 1,
            OriginalFileName = "a.pdf",
        };

        var added = await Attacher().AddUploadsAsync(Meeting(_meetingId), _actor, [storedFile], Now,
            null, null, default);

        var file = Assert.Single(added);
        Assert.Equal("a.pdf", file.FileName);
        var folder = Assert.Single(_documents.Folders);
        Assert.Equal(_meetingId, folder.MeetingId);
        var document = Assert.Single(_documents.LibraryDocuments);
        Assert.Equal(folder.Id, document.FolderId);
        var meetingDocument = Assert.Single(_documents.MeetingDocuments);
        Assert.Equal(document.Id, meetingDocument.DocumentId);
        Assert.Equal([_actor], _library.Locks);
    }

    private static StoredFile Upload(string name) => new()
    {
        Id = Guid.CreateVersion7(),
        StorageKey = "stored-files/x",
        ContentSha256 = new string('a', 64),
        ContentType = "application/pdf",
        ByteSize = 3,
        PageCount = 1,
        OriginalFileName = name,
    };

    [Fact]
    public async Task Adding_uploads_numbers_a_name_the_meeting_or_its_upload_folder_already_has()
    {
        // Lộc 22/12/2026: still added, as "(1)", "(2)"…, the same name in the meeting and in the library.
        var folder = new Folder { OwnerId = _actor, MeetingId = _meetingId, Name = "Họp giao ban – 24/10/2026" };
        _documents.Folders.Add(folder);
        _documents.MeetingDocuments.Add(new MeetingDocument { MeetingId = _meetingId, FileName = "a.pdf" });
        _documents.MeetingDocuments.Add(new MeetingDocument { MeetingId = _meetingId, FileName = "b.pdf", RemovedAt = Now });
        _library.Documents.Add(new Document { OwnerId = _actor, FolderId = folder.Id, FileName = "c.pdf" });

        var added = await Attacher().AddUploadsAsync(Meeting(_meetingId), _actor,
            [Upload("a.pdf"), Upload("a.pdf"), Upload("b.pdf"), Upload("c.pdf")], Now, null, null, default);

        string[] expected = ["a (1).pdf", "a (2).pdf", "b.pdf", "c (1).pdf"];
        Assert.Equal(expected, added.Select(d => d.FileName));
        Assert.Equal(expected, _documents.LibraryDocuments.Select(d => d.FileName));
        Assert.Equal(expected, _documents.MeetingDocuments.Skip(2).Select(d => d.FileName));
    }

    [Fact]
    public async Task A_new_upload_folder_is_numbered_when_the_root_has_its_name()
    {
        _library.Folders[Guid.CreateVersion7()] = new Folder { OwnerId = _actor, Name = "Họp giao ban – 24/10/2026" };

        await Attacher().AddUploadsAsync(Meeting(_meetingId), _actor, [Upload("a.pdf")], Now, null, null, default);

        Assert.Equal("Họp giao ban – 24/10/2026 (1)", Assert.Single(_documents.Folders).Name);
    }
}
