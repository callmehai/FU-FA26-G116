using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TrustCabinet.Domain.Documents;
using TrustCabinet.Domain.Entities;
using TrustCabinet.Domain.Enums;
using TrustCabinet.Domain.Participants;
using static TrustCabinet.Web.Tests.Agenda.AgendaEndpointTests;

namespace TrustCabinet.Web.Tests.Documents;

/// <summary>SCRUM-107 — POST /api/meetings/{id}/documents/upload against PostgreSQL.</summary>
[Collection("Documents")]
public sealed class MeetingDocumentEndpointsTests(DocumentFixture fixture) : IAsyncLifetime
{
    public Task InitializeAsync() { fixture.Storage.Reset(); fixture.SaveFailure.Enabled = false; return Task.CompletedTask; }
    public Task DisposeAsync() { fixture.Storage.Reset(); fixture.SaveFailure.Enabled = false; return Task.CompletedTask; }

    [Fact]
    public async Task Secretary_uploads_three_pdfs_and_a_docx_into_library_folder_and_meeting()
    {
        var s = await fixture.Seed();
        using var client = fixture.Client(s.Secretary);
        // The page counts the browser sends are ignored: the server counts a PDF's pages itself (ADR-0044).
        var files = new[] { ("Báo cáo Q3.pdf", SampleFiles.Pdf("a", pages: 12), "99"), ("Tờ trình.pdf", SampleFiles.Pdf("b", pages: 3), "3"),
            ("Phụ lục.pdf", SampleFiles.Pdf("c"), null), ("Dự thảo.docx", SampleFiles.Docx(), "7") };
        int? Pages(string name) => name switch { "Báo cáo Q3.pdf" => 12, "Tờ trình.pdf" => 3, "Phụ lục.pdf" => 1, _ => null };

        var body = await AssertCode(await client.PostAsync(s.Url, DocumentFixture.Form(files)), 201, "MSG161");

        Assert.Equal(4, body.GetProperty("addedCount").GetInt32());
        await using var db = fixture.Db();
        var meetingDocuments = await db.MeetingDocuments.Include(d => d.StoredFile).Include(d => d.Document)
            .Where(d => d.MeetingId == s.MeetingId).ToListAsync();
        Assert.Equal(4, meetingDocuments.Count);
        Assert.Equal(4, meetingDocuments.Select(d => d.StoredFileId).Distinct().Count());
        var folder = await db.Folders.SingleAsync(f => f.OwnerId == s.Secretary);
        Assert.Equal("Họp giao ban – 24/10/2026", folder.Name);
        Assert.Equal(s.MeetingId, folder.MeetingId);
        Assert.Null(folder.ParentId);
        foreach (var (name, bytes, _) in files)
        {
            var row = meetingDocuments.Single(d => d.FileName == name);
            // Library row and meeting row share one stored file: no copy (ADR-0018, BR-072, BR-073).
            Assert.Equal(row.StoredFileId, row.Document!.StoredFileId);
            Assert.Equal(folder.Id, row.Document.FolderId);
            Assert.Equal(s.Secretary, row.Document.OwnerId);
            Assert.Empty(await db.MeetingDocumentAgendaItems.Where(l => l.MeetingDocumentId == row.Id).ToListAsync());
            var file = row.StoredFile;
            Assert.Equal($"stored-files/{file.Id:D}", file.StorageKey);
            Assert.Equal(name, file.OriginalFileName);
            Assert.Equal(bytes.Length, file.ByteSize);
            Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(bytes)), file.ContentSha256);
            Assert.Equal(s.Secretary, file.UploadedById);
            Assert.Null(file.PurgedAt);
            // Stored exactly as received (BR-068).
            Assert.Equal(bytes, fixture.Storage.Objects[file.StorageKey]);
            var docx = name.EndsWith(".docx");
            Assert.Equal(docx ? DocumentFileRules.DocxContentType : DocumentFileRules.PdfContentType, file.ContentType);
            Assert.Equal(Pages(name), file.PageCount);
        }
        Assert.Equal(meetingDocuments.Select(d => d.Id).Order(),
            body.GetProperty("documents").EnumerateArray().Select(d => d.GetProperty("id").GetGuid()).Order());
    }

    [Fact]
    public async Task An_xlsx_is_uploaded_listed_and_served_back_unchanged()
    {
        // SCRUM-285 (review council 03/12/2026).
        var s = await fixture.Seed();
        using var client = fixture.Client(s.Secretary);
        var bytes = SampleFiles.Xlsx();

        var body = await AssertCode(await client.PostAsync(s.Url, DocumentFixture.Form(("Số liệu quý 3.xlsx", bytes, "4"))), 201, "MSG161");

        var added = Assert.Single(body.GetProperty("documents").EnumerateArray());
        Assert.Equal(DocumentFileRules.XlsxContentType, added.GetProperty("contentType").GetString());
        Assert.Equal(System.Text.Json.JsonValueKind.Null, added.GetProperty("pageCount").ValueKind);
        using var member = fixture.Client(s.Member);
        var response = await member.GetAsync(s.ContentUrl(added.GetProperty("id").GetGuid()));
        Assert.Equal(200, (int)response.StatusCode);
        Assert.Equal(bytes, await response.Content.ReadAsByteArrayAsync());
        Assert.Equal(DocumentFileRules.XlsxContentType, response.Content.Headers.ContentType!.MediaType);
    }

    [Fact]
    public async Task Chair_may_upload_too()
    {
        var s = await fixture.Seed(MeetingStatus.Draft);
        using var client = fixture.Client(s.Chair);
        await AssertCode(await client.PostAsync(s.Url, DocumentFixture.Form(("a.pdf", SampleFiles.Pdf(), "1"))), 201, "MSG161");
    }

    [Fact]
    public async Task The_same_name_uploaded_again_is_numbered_in_the_meeting_and_the_library()
    {
        // Lộc 22/12/2026: still added, as "(1)", "(2)"…, never two documents of one name.
        var s = await fixture.Seed();
        using var client = fixture.Client(s.Secretary);
        await AssertCode(await client.PostAsync(s.Url, DocumentFixture.Form(("Báo cáo.pdf", SampleFiles.Pdf("a"), null))), 201, "MSG161");

        var body = await AssertCode(await client.PostAsync(s.Url, DocumentFixture.Form(
            ("báo cáo.pdf", SampleFiles.Pdf("a"), null), ("Báo cáo.pdf", SampleFiles.Pdf("b"), null))), 201, "MSG161");

        Assert.Equal(["báo cáo (1).pdf", "Báo cáo (2).pdf"],
            body.GetProperty("documents").EnumerateArray().Select(d => d.GetProperty("fileName").GetString()));
        await using var db = fixture.Db();
        var rows = await db.MeetingDocuments.Include(d => d.Document).Include(d => d.StoredFile)
            .Where(d => d.MeetingId == s.MeetingId).ToListAsync();
        Assert.Equal(["Báo cáo (2).pdf", "Báo cáo.pdf", "báo cáo (1).pdf"], rows.Select(d => d.FileName).Order(StringComparer.Ordinal));
        // The library copy carries the same name; the stored file keeps the one it was sent under.
        Assert.All(rows, d => Assert.Equal(d.FileName, d.Document!.FileName));
        Assert.Equal(2, rows.Count(d => d.StoredFile.OriginalFileName == "Báo cáo.pdf"));
    }

    [Theory]
    [InlineData("anh.pdf")]       // a PNG renamed to .pdf
    [InlineData("macro.docx")]    // a macro-enabled document renamed to .docx
    [InlineData("broken.docx")]   // a zip without word/document.xml
    [InlineData("header.pdf")]    // "%PDF-" and "%%EOF" with nothing between: the old header-only check let it in
    [InlineData("padded.pdf")]    // a real PDF with junk after its end, which sends a parser on a minutes-long search
    [InlineData("macro.xlsx")]    // a macro-enabled workbook renamed to .xlsx (SCRUM-285)
    [InlineData("so-lieu.xls")]   // Excel 97–2003 is not taken, whatever is inside
    public async Task A_file_that_is_not_really_pdf_or_docx_rejects_the_whole_submission(string badName)
    {
        var s = await fixture.Seed();
        using var client = fixture.Client(s.Secretary);
        var bad = badName switch
        {
            "anh.pdf" => SampleFiles.Png(),
            "macro.docx" => SampleFiles.Docx("application/vnd.ms-word.document.macroEnabled.main+xml"),
            "macro.xlsx" => SampleFiles.Xlsx("application/vnd.ms-excel.sheet.macroEnabled.main+xml"),
            "so-lieu.xls" => SampleFiles.Xlsx(),
            "header.pdf" => "%PDF-1.4\n% chi co header\n%%EOF\n"u8.ToArray(),
            "padded.pdf" => [.. SampleFiles.Pdf("padded"), .. new byte[64 * 1024]],
            _ => SampleFiles.Docx(withDocument: false),
        };
        var objects = fixture.Storage.Objects.Count;

        var body = await AssertCode(await client.PostAsync(s.Url,
            DocumentFixture.Form(("ok.pdf", SampleFiles.Pdf(), "1"), (badName, bad, null))), 400, "MSG164");

        var error = Assert.Single(body.GetProperty("errors").EnumerateObject());
        Assert.Equal("files[1]", error.Name);
        Assert.Contains(badName, error.Value[0].GetString());
        await AssertNothingAdded(s, objects);
    }

    [Fact]
    public async Task Eleven_files_is_over_the_submission_limit()
    {
        var s = await fixture.Seed();
        using var client = fixture.Client(s.Secretary);
        var objects = fixture.Storage.Objects.Count;
        var files = Enumerable.Range(0, 11).Select(i => ($"{i}.pdf", SampleFiles.Pdf(), (string?)"1")).ToArray();

        await AssertCode(await client.PostAsync(s.Url, DocumentFixture.Form(files)), 400, "MSG288");
        await AssertNothingAdded(s, objects);
    }

    [Fact]
    public async Task Files_over_100_MB_in_total_are_over_the_submission_limit()
    {
        var s = await fixture.Seed();
        using var client = fixture.Client(s.Secretary);
        var objects = fixture.Storage.Objects.Count;
        // Two files one byte past 100 MB together: the request itself stays under the body limit, so the total is what refuses it.
        var form = new MultipartFormDataContent
        {
            { new StreamContent(new ZeroStream(DocumentFileRules.MaxTotalBytes / 2)), "files", "a.pdf" },
            { new StreamContent(new ZeroStream(DocumentFileRules.MaxTotalBytes / 2 + 1)), "files", "b.pdf" },
        };

        var body = await AssertCode(await client.PostAsync(s.Url, form), 400, "MSG288");
        Assert.Equal("Mỗi lần tải tối đa 10 tệp, tổng dung lượng không quá 100 MB.", body.GetProperty("message").GetString());
        await AssertNothingAdded(s, objects);
    }

    [Fact]
    public async Task A_request_declaring_more_than_100_MB_is_refused_before_it_is_read()
    {
        var s = await fixture.Seed();
        using var client = fixture.Client(s.Secretary);
        var form = new MultipartFormDataContent();
        var big = new StreamContent(new ZeroStream(DocumentFileRules.MaxTotalBytes + 2 * 1024 * 1024));
        form.Add(big, "files", "big.pdf");

        await AssertCode(await client.PostAsync(s.Url, form), 400, "MSG288");
        await AssertNothingAdded(s, fixture.Storage.Objects.Count);
    }

    [Fact]
    public async Task A_file_over_10_MB_is_invalid()
    {
        var s = await fixture.Seed();
        using var client = fixture.Client(s.Secretary);
        var bytes = new byte[DocumentFileRules.MaxFileBytes + 1];
        SampleFiles.Pdf().CopyTo(bytes, 0);

        var body = await AssertCode(await client.PostAsync(s.Url, DocumentFixture.Form(("lon.pdf", bytes, "1"))), 400, "MSG164");
        Assert.Equal("Hãy chọn tệp PDF, DOCX hoặc XLSX hợp lệ, mỗi tệp không quá 10 MB.", body.GetProperty("message").GetString());
        Assert.Equal("lon.pdf: tệp lớn hơn 10 MB.", body.GetProperty("errors").GetProperty("files[0]")[0].GetString());
    }

    [Fact]
    public async Task No_file_or_a_body_that_is_not_multipart_is_invalid()
    {
        var s = await fixture.Seed();
        using var client = fixture.Client(s.Secretary);
        await AssertCode(await client.PostAsync(s.Url, new MultipartFormDataContent { { new StringContent("1"), "pageCounts" } }), 400, "MSG164");
        await AssertCode(await client.PostAsync(s.Url, new StringContent("{}", System.Text.Encoding.UTF8, "application/json")), 400, "MSG164");
    }

    [Fact]
    public async Task Member_and_organizer_without_a_managing_role_are_refused_outsiders_get_404()
    {
        var s = await fixture.Seed();
        var form = () => DocumentFixture.Form(("a.pdf", SampleFiles.Pdf(), "1"));
        using (var member = fixture.Client(s.Member))
            await AssertCode(await member.PostAsync(s.Url, form()), 403, "MSG162");
        // The organizer can see the meeting, but adding documents belongs to its Chair and Secretary (ADR-0018 §6).
        using (var organizer = fixture.Client(s.Organizer))
            await AssertCode(await organizer.PostAsync(s.Url, form()), 403, "MSG162");
        using var outsider = fixture.Client(s.Outsider);
        var hidden = await AssertCode(await outsider.PostAsync(s.Url, form()), 404, "MSG174");
        var missing = await AssertCode(await outsider.PostAsync($"/api/meetings/{Guid.CreateVersion7()}/documents/upload", form()), 404, "MSG174");
        // An existing meeting and a missing one look the same from outside (SCRUM-22).
        Assert.Equal(missing.GetRawText(), hidden.GetRawText());
        await AssertNothingAdded(s, fixture.Storage.Objects.Count);
    }

    [Fact]
    public async Task A_secretary_who_was_removed_from_the_meeting_loses_access_and_an_inactive_account_gets_403()
    {
        var s = await fixture.Seed(MeetingStatus.Draft);
        await using (var db = fixture.Db())
        {
            var participant = await db.MeetingParticipants.SingleAsync(p => p.MeetingId == s.MeetingId && p.UserId == s.Secretary);
            participant.AssignmentStatus = AssignmentStatus.Removed;
            participant.RemovedAt = DateTimeOffset.UtcNow;
            participant.RemovedById = s.Organizer;
            (await db.Users.SingleAsync(u => u.Id == s.Chair)).IsActive = false;
            await db.SaveChangesAsync();
        }
        using (var secretary = fixture.Client(s.Secretary))
            // No longer a participant of a Draft meeting, so it is not visible either.
            await AssertCode(await secretary.PostAsync(s.Url, DocumentFixture.Form(("a.pdf", SampleFiles.Pdf(), "1"))), 404, "MSG174");
        using var chair = fixture.Client(s.Chair);
        var response = await chair.PostAsync(s.Url, DocumentFixture.Form(("a.pdf", SampleFiles.Pdf(), "1")));
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Empty(await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Ended_meeting_refuses_uploads()
    {
        var s = await fixture.Seed(MeetingStatus.Ended);
        using var client = fixture.Client(s.Secretary);
        await AssertCode(await client.PostAsync(s.Url, DocumentFixture.Form(("a.pdf", SampleFiles.Pdf(), "1"))), 409, "MSG172");
        await AssertNothingAdded(s, fixture.Storage.Objects.Count);
    }

    [Fact]
    public async Task Cancelled_meeting_refuses_uploads()
    {
        var s = await fixture.Seed(MeetingStatus.Cancelled);
        using var client = fixture.Client(s.Secretary);
        await AssertCode(await client.PostAsync(s.Url, DocumentFixture.Form(("a.pdf", SampleFiles.Pdf(), "1"))), 409, "MSG349");
        await AssertNothingAdded(s, fixture.Storage.Objects.Count);
    }

    [Fact]
    public async Task Meeting_that_ends_while_files_upload_is_refused_and_its_objects_deleted()
    {
        var s = await fixture.Seed();
        var objects = fixture.Storage.Objects.Count;
        fixture.Storage.BeforeWrite = async _ =>
        {
            await using var db = fixture.Db();
            await db.Meetings.Where(m => m.Id == s.MeetingId).ExecuteUpdateAsync(u => u.SetProperty(m => m.Status, MeetingStatus.Ended));
        };
        using var client = fixture.Client(s.Secretary);

        await AssertCode(await client.PostAsync(s.Url, DocumentFixture.Form(("a.pdf", SampleFiles.Pdf(), "1"), ("b.pdf", SampleFiles.Pdf(), "1"))), 409, "MSG172");
        await AssertNothingAdded(s, objects);
    }

    [Fact]
    public async Task Secretary_who_loses_the_role_while_files_upload_is_refused_and_its_objects_deleted()
    {
        var s = await fixture.Seed();
        var objects = fixture.Storage.Objects.Count;
        fixture.Storage.BeforeWrite = async _ =>
        {
            await using var db = fixture.Db();
            await db.MeetingParticipants.Where(p => p.MeetingId == s.MeetingId && p.UserId == s.Secretary)
                .ExecuteUpdateAsync(u => u.SetProperty(p => p.Role, MeetingRole.Member));
        };
        using var client = fixture.Client(s.Secretary);

        await AssertCode(await client.PostAsync(s.Url, DocumentFixture.Form(("a.pdf", SampleFiles.Pdf(), "1"))), 403, "MSG162");
        await AssertNothingAdded(s, objects);
    }

    [Fact]
    public async Task A_member_sending_an_invalid_file_is_refused_for_the_role_not_the_file()
    {
        var s = await fixture.Seed();
        using var member = fixture.Client(s.Member);
        // Access is checked before the body is read (deviation from the sequence diagram's order).
        await AssertCode(await member.PostAsync(s.Url, DocumentFixture.Form(("anh.pdf", SampleFiles.Png(), null))), 403, "MSG162");
    }

    [Fact]
    public async Task Html_disguised_with_a_pdf_marker_and_mismatched_names_are_rejected()
    {
        var s = await fixture.Seed();
        using var client = fixture.Client(s.Secretary);
        var objects = fixture.Storage.Objects.Count;
        var poly = "<html><script>alert(document.domain)</script><!-- %PDF-1.4 -->"u8.ToArray();

        var body = await AssertCode(await client.PostAsync(s.Url, DocumentFixture.Form(
            ("poly.pdf", poly, null), ("that.html", SampleFiles.Pdf(), "1"))), 400, "MSG164");
        Assert.Equal(["files[0]", "files[1]"], body.GetProperty("errors").EnumerateObject().Select(e => e.Name));
        await AssertNothingAdded(s, objects);
    }

    [Fact]
    public async Task Store_failure_on_the_second_file_deletes_the_first_and_adds_nothing()
    {
        var s = await fixture.Seed();
        var objects = fixture.Storage.Objects.Count;
        fixture.Storage.BeforeWrite = n => n == 2 ? throw new IOException("Injected store failure.") : Task.CompletedTask;
        using var client = fixture.Client(s.Secretary);

        await AssertCode(await client.PostAsync(s.Url, DocumentFixture.Form(("a.pdf", SampleFiles.Pdf(), "1"), ("b.pdf", SampleFiles.Pdf(), "1"))), 503, "MSG166");
        await AssertNothingAdded(s, objects);
    }

    [Fact]
    public async Task Database_failure_after_the_objects_are_up_deletes_every_one_of_them()
    {
        var s = await fixture.Seed();
        var objects = fixture.Storage.Objects.Count;
        fixture.SaveFailure.Enabled = true;
        using var client = fixture.Client(s.Secretary);

        await AssertCode(await client.PostAsync(s.Url, DocumentFixture.Form(("a.pdf", SampleFiles.Pdf(), "1"), ("b.docx", SampleFiles.Docx(), null))), 503, "MSG166");
        fixture.SaveFailure.Enabled = false;
        await AssertNothingAdded(s, objects);
    }

    [Fact]
    public async Task Cleanup_that_cannot_delete_still_answers_MSG166()
    {
        var s = await fixture.Seed();
        fixture.SaveFailure.Enabled = true;
        fixture.Storage.FailDelete = true;
        using var client = fixture.Client(s.Secretary);

        await AssertCode(await client.PostAsync(s.Url, DocumentFixture.Form(("a.pdf", SampleFiles.Pdf(), "1"))), 503, "MSG166");
        fixture.SaveFailure.Enabled = false;
        await using var db = fixture.Db();
        Assert.False(await db.MeetingDocuments.AnyAsync(d => d.MeetingId == s.MeetingId));
        // The object stays, but its row was written before it and nothing references it, so the
        // orphan purge finds it — as it would if the process had died before the commit.
        var file = await db.StoredFiles.SingleAsync(f => f.UploadedById == s.Secretary);
        Assert.True(fixture.Storage.Objects.ContainsKey(file.StorageKey));
        Assert.Null(file.PurgedAt);
        Assert.False(await db.Documents.AnyAsync(d => d.StoredFileId == file.Id));
    }

    [Fact]
    public async Task Every_object_written_has_its_row_already()
    {
        var s = await fixture.Seed();
        var rowsAtWrite = new List<bool>();
        fixture.Storage.BeforeWrite = async _ =>
        {
            await using var db = fixture.Db();
            rowsAtWrite.Add(await db.StoredFiles.CountAsync(f => f.UploadedById == s.Secretary) == 2);
        };
        using var client = fixture.Client(s.Secretary);

        await AssertCode(await client.PostAsync(s.Url, DocumentFixture.Form(("a.pdf", SampleFiles.Pdf(), "1"), ("b.pdf", SampleFiles.Pdf(), "1"))), 201, "MSG161");
        Assert.Equal([true, true], rowsAtWrite);
    }

    [Fact]
    public async Task Parts_other_than_files_are_skipped_unread_page_counts_included()
    {
        var s = await fixture.Seed();
        using var client = fixture.Client(s.Secretary);
        var form = DocumentFixture.Form(("a.pdf", SampleFiles.Pdf(), "1"));
        form.Add(new StringContent(new string('x', 1024 * 1024)), "notes");
        form.Add(new ByteArrayContent(new byte[1024]), "attachment", "other.pdf");
        Assert.Equal(1, (await AssertCode(await client.PostAsync(s.Url, form), 201, "MSG161")).GetProperty("addedCount").GetInt32());

        // A page count the browser sends, however long, is not read: the server counts (ADR-0044).
        var long_ = new MultipartFormDataContent { { new ByteArrayContent(SampleFiles.Pdf("b", pages: 2)), "files", "b.pdf" },
            { new StringContent(new string('1', 1024)), "pageCounts" } };
        var added = await AssertCode(await client.PostAsync(s.Url, long_), 201, "MSG161");
        Assert.Equal(2, Assert.Single(added.GetProperty("documents").EnumerateArray()).GetProperty("pageCount").GetInt32());
    }

    [Fact]
    public async Task More_parts_than_any_real_upload_is_malformed()
    {
        var s = await fixture.Seed();
        using var client = fixture.Client(s.Secretary);
        var form = new MultipartFormDataContent();
        for (var i = 0; i < 65; i++) form.Add(new StringContent(""), "pageCounts");
        await AssertCode(await client.PostAsync(s.Url, form), 400, "MSG164");
    }

    [Fact]
    public async Task Without_a_configured_store_uploads_answer_MSG166()
    {
        var s = await fixture.Seed();
        fixture.Storage.Configured = false;
        using var client = fixture.Client(s.Secretary);
        await AssertCode(await client.PostAsync(s.Url, DocumentFixture.Form(("a.pdf", SampleFiles.Pdf(), "1"))), 503, "MSG166");
    }

    [Fact]
    public async Task Later_uploads_reuse_the_folder_even_renamed_and_moved_and_recreate_it_once_deleted()
    {
        var s = await fixture.Seed();
        using var client = fixture.Client(s.Secretary);
        var same = SampleFiles.Pdf("same");
        await AssertCode(await client.PostAsync(s.Url, DocumentFixture.Form(("a.pdf", same, "1"))), 201, "MSG161");
        Guid first;
        await using (var db = fixture.Db())
        {
            var folder = await db.Folders.SingleAsync(f => f.OwnerId == s.Secretary);
            first = folder.Id;
            var parent = new Folder { OwnerId = s.Secretary, Name = "Lưu trữ" };
            db.Folders.Add(parent);
            folder.Name = "Đã đổi tên";
            folder.ParentId = parent.Id;
            await db.SaveChangesAsync();
        }

        // Same name, same bytes: still a second document (BR-068).
        await AssertCode(await client.PostAsync(s.Url, DocumentFixture.Form(("a.pdf", same, "1"))), 201, "MSG161");
        await using (var db = fixture.Db())
        {
            var documents = await db.Documents.Where(d => d.OwnerId == s.Secretary).ToListAsync();
            Assert.Equal(2, documents.Count);
            Assert.All(documents, d => Assert.Equal(first, d.FolderId));
            Assert.Equal(2, await db.MeetingDocuments.CountAsync(d => d.MeetingId == s.MeetingId));
            Assert.Equal(2, documents.Select(d => d.StoredFileId).Distinct().Count());

            // Deleting the folder is UC-41d (SCRUM-58); emulate it: library rows go, meeting rows stay.
            db.Documents.RemoveRange(documents);
            await db.SaveChangesAsync();
            await db.Folders.Where(f => f.Id == first).ExecuteDeleteAsync();
        }

        await AssertCode(await client.PostAsync(s.Url, DocumentFixture.Form(("c.pdf", SampleFiles.Pdf(), "1"))), 201, "MSG161");
        await using var check = fixture.Db();
        var recreated = await check.Folders.SingleAsync(f => f.OwnerId == s.Secretary && f.MeetingId == s.MeetingId);
        Assert.NotEqual(first, recreated.Id);
        Assert.Null(recreated.ParentId);
        Assert.Equal("Họp giao ban – 24/10/2026", recreated.Name);
        Assert.Equal(3, await check.MeetingDocuments.CountAsync(d => d.MeetingId == s.MeetingId));
    }

    [Fact]
    public async Task Agenda_lists_uploaded_documents_for_linking()
    {
        var s = await fixture.Seed(MeetingStatus.Draft);
        using var client = fixture.Client(s.Secretary);
        var upload = await AssertCode(await client.PostAsync(s.Url, DocumentFixture.Form(("a.pdf", SampleFiles.Pdf(), "1"))), 201, "MSG161");
        var id = upload.GetProperty("documents")[0].GetProperty("id").GetGuid();

        var options = JsonDocument.Parse(await client.GetStringAsync($"/api/meetings/{s.MeetingId}/agenda/editor-options")).RootElement;
        var document = Assert.Single(options.GetProperty("documents").EnumerateArray());
        Assert.Equal(id, document.GetProperty("id").GetGuid());
        Assert.Equal("a.pdf", document.GetProperty("title").GetString());
    }

    private async Task AssertNothingAdded(DocumentFixture.Scenario s, int objectsBefore)
    {
        await using var db = fixture.Db();
        Assert.False(await db.MeetingDocuments.AnyAsync(d => d.MeetingId == s.MeetingId));
        // An upload that got as far as the store leaves its StoredFile rows, unreferenced, for the
        // purge; none may point at an object that is still there.
        var keys = await db.StoredFiles.Where(f => f.UploadedById == s.Secretary).Select(f => f.StorageKey).ToListAsync();
        Assert.DoesNotContain(keys, fixture.Storage.Objects.ContainsKey);
        Assert.False(await db.Documents.AnyAsync(d => d.OwnerId == s.Secretary));
        Assert.False(await db.Folders.AnyAsync(f => f.MeetingId == s.MeetingId));
        Assert.Equal(objectsBefore, fixture.Storage.Objects.Count);
    }

    /// <summary>A long run of zero bytes that is never held in memory.</summary>
    private sealed class ZeroStream(long length) : Stream
    {
        private long _position;
        public override bool CanRead => true;
        public override bool CanSeek => true;
        public override bool CanWrite => false;
        public override long Length => length;
        public override long Position { get => _position; set => _position = value; }
        public override int Read(byte[] buffer, int offset, int count)
        {
            var n = (int)Math.Min(count, length - _position);
            Array.Clear(buffer, offset, n);
            _position += n;
            return n;
        }
        public override long Seek(long offset, SeekOrigin origin) => _position = origin switch
        {
            SeekOrigin.Begin => offset, SeekOrigin.Current => _position + offset, _ => length + offset,
        };
        public override void Flush() { }
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
