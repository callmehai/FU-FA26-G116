using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using TrustCabinet.Domain.Access;
using TrustCabinet.Domain.Audit;
using TrustCabinet.Domain.Documents;
using TrustCabinet.Domain.Entities;
using TrustCabinet.Domain.Enums;
using TrustCabinet.Application.Documents;
using TrustCabinet.Web.Tests.Agenda;

namespace TrustCabinet.Web.Tests.Documents;

/// <summary>SCRUM-110 folders (UC-41a–d) and SCRUM-111 documents (UC-37, UC-39, UC-40a–c) of the personal library.</summary>
[Collection("Documents")]
public sealed class PersonalLibraryEndpointsTests(DocumentFixture fixture) : IAsyncLifetime
{
    public Task InitializeAsync() { Reset(); return Task.CompletedTask; }
    public Task DisposeAsync() { Reset(); return Task.CompletedTask; }

    private void Reset()
    {
        fixture.Storage.Reset();
        fixture.SaveFailure.Enabled = false;
        fixture.SaveFailure.FailAudit = false;
        fixture.SaveFailure.When = null;
        fixture.ReadFailure.Table = null;
    }

    internal static async Task<Guid> NewUser(DocumentFixture fixture, bool active = true, Guid? role = null)
    {
        await using var db = fixture.Db();
        var user = new User { FullName = "Library test", Email = $"{Guid.NewGuid():N}@library.test",
            PasswordHash = "test-only-non-login-hash", IsActive = active, RoleId = role ?? BuiltInRoles.Member };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user.Id;
    }

    internal static async Task<Guid> AddFolder(DocumentFixture fixture, Guid owner, string name, Guid? parent = null)
    {
        await using var db = fixture.Db();
        var folder = new Folder { OwnerId = owner, Name = name, ParentId = parent };
        db.Folders.Add(folder);
        await db.SaveChangesAsync();
        return folder.Id;
    }

    /// <summary>A library document with its stored file; the bytes go in the store unless <paramref name="size"/> fakes a size.</summary>
    internal static readonly long StorageLimit = new FileStorageOptions().MaxTotalBytes;

    /// <summary>
    /// Takes the system's storage up to <paramref name="room"/> bytes short of the limit with an unreferenced file;
    /// disposing it gives the room back, so the next test is not refused.
    /// </summary>
    internal static async Task<IAsyncDisposable> FillStorage(DocumentFixture fixture, Guid uploader, long room)
    {
        await using var db = fixture.Db();
        var used = await db.StoredFiles.Where(f => f.PurgedAt == null).SumAsync(f => f.ByteSize);
        var id = Guid.CreateVersion7();
        db.StoredFiles.Add(new StoredFile { Id = id, StorageKey = DocumentFileRules.StorageKey(id),
            OriginalFileName = "đầy.pdf", ContentType = DocumentFileRules.PdfContentType,
            ByteSize = StorageLimit - used - room, ContentSha256 = new string('c', 64), UploadedById = uploader,
            UploadedAt = DateTimeOffset.UtcNow });
        await db.SaveChangesAsync();
        return new Filler(fixture, id);
    }

    private sealed class Filler(DocumentFixture fixture, Guid id) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            await using var db = fixture.Db();
            await db.StoredFiles.Where(f => f.Id == id).ExecuteUpdateAsync(u => u.SetProperty(f => f.PurgedAt, DateTimeOffset.UtcNow));
        }
    }

    internal static async Task<Guid> AddDocument(DocumentFixture fixture, Guid owner, string name, Guid? folder = null,
        long? size = null, bool docx = false)
    {
        await using var db = fixture.Db();
        var bytes = docx ? SampleFiles.Docx() : SampleFiles.Pdf(name);
        var fileId = Guid.CreateVersion7();
        var document = new Document { OwnerId = owner, FolderId = folder, FileName = name,
            StoredFile = new StoredFile { Id = fileId, StorageKey = DocumentFileRules.StorageKey(fileId), OriginalFileName = name,
                ContentType = docx ? DocumentFileRules.DocxContentType : DocumentFileRules.PdfContentType,
                ByteSize = size ?? bytes.Length, ContentSha256 = new string('b', 64), PageCount = docx ? null : 5,
                UploadedById = owner, UploadedAt = DateTimeOffset.UtcNow } };
        db.Documents.Add(document);
        await db.SaveChangesAsync();
        if (size is null) fixture.Storage.Objects[document.StoredFile.StorageKey] = bytes;
        return document.Id;
    }

    private static string AdminToken(Guid actor) => new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
        "TrustCabinet", "TrustCabinet", [new Claim("sub", actor.ToString()), new Claim("cap", nameof(Capability.AdminUsers))],
        expires: DateTime.UtcNow.AddMinutes(10),
        signingCredentials: new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(AgendaFixture.SigningKey)),
            SecurityAlgorithms.HmacSha256)));

    /// <summary>An administrator, optionally a Member of <paramref name="meetingId"/> so they may view it themselves.</summary>
    private async Task<HttpClient> AdminClient(Guid? meetingId = null)
    {
        var admin = await NewUser(fixture, role: BuiltInRoles.Admin);
        await using var db = fixture.Db();
        if (meetingId is { } meeting)
            db.MeetingParticipants.Add(new MeetingParticipant { MeetingId = meeting, UserId = admin, Role = MeetingRole.Member });
        if (!await db.RoleCapabilities.AnyAsync(c => c.RoleId == BuiltInRoles.Admin && c.Capability == Capability.AdminUsers))
            db.RoleCapabilities.Add(new RoleCapability { RoleId = BuiltInRoles.Admin, Capability = Capability.AdminUsers });
        await db.SaveChangesAsync();
        var client = fixture.Host.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", AdminToken(admin));
        return client;
    }

    internal static async Task<(int Status, string? Code, JsonElement Body)> Read(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        var body = text.Length == 0 ? default : JsonDocument.Parse(text).RootElement.Clone();
        var code = body.ValueKind == JsonValueKind.Object && body.TryGetProperty("code", out var c) ? c.GetString() : null;
        return ((int)response.StatusCode, code, body);
    }

    private static Task<HttpResponseMessage> Put(HttpClient client, string url, object body) => client.PutAsJsonAsync(url, body);

    // ---- UC-41a–d: folders ----

    [Fact]
    public async Task Owner_creates_nested_folders_with_duplicate_names_and_sees_them_in_the_library()
    {
        var owner = await NewUser(fixture);
        using var client = fixture.Client(owner);

        var (status, code, body) = await Read(await client.PostAsJsonAsync("/api/folders", new { name = "  Báo cáo  " }));
        Assert.Equal((201, "MSG187"), (status, code));
        var parent = body.GetProperty("folder").GetProperty("id").GetGuid();
        Assert.Equal("Báo cáo", body.GetProperty("folder").GetProperty("name").GetString());
        // Not unique (UC-41a, UC-41b).
        var (childStatus, _, child) = await Read(await client.PostAsJsonAsync("/api/folders", new { name = "Báo cáo", parentId = parent }));
        Assert.Equal(201, childStatus);
        Assert.Equal(parent, child.GetProperty("folder").GetProperty("parentId").GetGuid());

        var (_, _, view) = await Read(await client.GetAsync("/api/documents"));
        Assert.Equal(2, view.GetProperty("folders").GetArrayLength());
        // The whole system's storage, not a limit per person (ADR-0034).
        Assert.Equal(StorageLimit, view.GetProperty("storageLimitBytes").GetInt64());
        Assert.True(view.GetProperty("storageUsedBytes").GetInt64() >= 0);
    }

    [Fact]
    public async Task A_folder_name_its_parent_already_has_is_numbered()
    {
        // Lộc 22/12/2026: still created, as "(1)", "(2)"…; another parent's folders do not count.
        var owner = await NewUser(fixture);
        using var client = fixture.Client(owner);
        async Task<string?> Create(string name, Guid? parentId = null)
        {
            var (status, _, body) = await Read(await client.PostAsJsonAsync("/api/folders", new { name, parentId }));
            Assert.Equal(201, status);
            return body.GetProperty("folder").GetProperty("name").GetString();
        }

        Assert.Equal("Họp tháng 12", await Create("Họp tháng 12"));
        Assert.Equal("họp tháng 12 (1)", await Create(" họp tháng 12 "));
        Assert.Equal("Họp tháng 12 (2)", await Create("Họp tháng 12"));
        var parent = await AddFolder(fixture, owner, "Năm 2026");
        Assert.Equal("Họp tháng 12", await Create("Họp tháng 12", parent));
    }

    [Fact]
    public async Task Folder_name_must_not_be_blank_or_too_long()
    {
        using var client = fixture.Client(await NewUser(fixture));

        Assert.Equal((400, "MSG188"), Pick(await Read(await client.PostAsJsonAsync("/api/folders", new { name = "   " }))));
        Assert.Equal((400, "MSG348"), Pick(await Read(await client.PostAsJsonAsync("/api/folders", new { name = new string('x', 401) }))));
    }

    [Fact]
    public async Task Someone_elses_folder_is_neither_a_parent_nor_renamable_nor_deletable()
    {
        var owner = await NewUser(fixture);
        var theirs = await AddFolder(fixture, await NewUser(fixture), "Riêng");
        using var client = fixture.Client(owner);

        Assert.Equal((404, "MSG179"), Pick(await Read(await client.PostAsJsonAsync("/api/folders", new { name = "A", parentId = theirs }))));
        Assert.Equal((404, "MSG175"), Pick(await Read(await Put(client, $"/api/folders/{theirs}/name", new { name = "B" }))));
        Assert.Equal((404, "MSG175"), Pick(await Read(await Put(client, $"/api/folders/{theirs}/parent", new { parentId = (Guid?)null }))));
        Assert.Equal((404, "MSG175"), Pick(await Read(await client.DeleteAsync($"/api/folders/{theirs}"))));
        Assert.Equal((404, "MSG175"), Pick(await Read(await client.GetAsync($"/api/documents?folderId={theirs}"))));
    }

    [Fact]
    public async Task A_sixth_level_is_refused_on_create_and_on_move()
    {
        var owner = await NewUser(fixture);
        Guid? parent = null;
        var chain = new List<Guid>();
        for (var level = 1; level <= 5; level++) chain.Add((parent = await AddFolder(fixture, owner, $"Cấp {level}", parent)).Value);
        var twoLevels = await AddFolder(fixture, owner, "Có con");
        await AddFolder(fixture, owner, "Con", twoLevels);
        using var client = fixture.Client(owner);

        Assert.Equal((409, "MSG189"), Pick(await Read(await client.PostAsJsonAsync("/api/folders", new { name = "Cấp 6", parentId = chain[4] }))));
        // Into level 4 the folder would be level 5, but its child level 6 (UC-37, UC-40b, UC-40c, UC-41a, UC-41b, UC-41c, UC-41d).
        Assert.Equal((409, "MSG189"), Pick(await Read(await Put(client, $"/api/folders/{twoLevels}/parent", new { parentId = chain[3] }))));
        var (status, code, body) = await Read(await Put(client, $"/api/folders/{twoLevels}/parent", new { parentId = chain[2] }));
        Assert.Equal((200, "MSG194"), (status, code));
        Assert.Equal(chain[2], body.GetProperty("folder").GetProperty("parentId").GetGuid());
    }

    [Fact]
    public async Task A_folder_cannot_move_into_itself_or_a_subfolder_but_can_move_to_the_root()
    {
        var owner = await NewUser(fixture);
        var top = await AddFolder(fixture, owner, "Gốc");
        var child = await AddFolder(fixture, owner, "Con", top);
        var grandchild = await AddFolder(fixture, owner, "Cháu", child);
        using var client = fixture.Client(owner);

        Assert.Equal((409, "MSG193"), Pick(await Read(await Put(client, $"/api/folders/{top}/parent", new { parentId = top }))));
        Assert.Equal((409, "MSG193"), Pick(await Read(await Put(client, $"/api/folders/{top}/parent", new { parentId = grandchild }))));
        Assert.Equal((404, "MSG179"), Pick(await Read(await Put(client, $"/api/folders/{top}/parent", new { parentId = Guid.NewGuid() }))));
        Assert.Equal((200, "MSG194"), Pick(await Read(await Put(client, $"/api/folders/{child}/parent", new { parentId = (Guid?)null }))));

        await using var db = fixture.Db();
        Assert.Null((await db.Folders.SingleAsync(f => f.Id == child)).ParentId);
        Assert.Equal(child, (await db.Folders.SingleAsync(f => f.Id == grandchild)).ParentId);
    }

    [Fact]
    public async Task Two_crossing_moves_at_once_never_make_a_cycle()
    {
        var owner = await NewUser(fixture);
        var a = await AddFolder(fixture, owner, "A");
        var b = await AddFolder(fixture, owner, "B");
        using var client = fixture.Client(owner);

        var results = await Task.WhenAll(
            Put(client, $"/api/folders/{a}/parent", new { parentId = b }),
            Put(client, $"/api/folders/{b}/parent", new { parentId = a }));

        Assert.Equal(1, results.Count(r => r.IsSuccessStatusCode));
        await using var db = fixture.Db();
        Assert.Equal(1, await db.Folders.CountAsync(f => f.OwnerId == owner && f.ParentId == null));
    }

    [Fact]
    public async Task Rename_keeps_place_and_contents()
    {
        var owner = await NewUser(fixture);
        var folder = await AddFolder(fixture, owner, "Cũ");
        await AddDocument(fixture, owner, "a.pdf", folder);
        using var client = fixture.Client(owner);

        var (status, code, body) = await Read(await Put(client, $"/api/folders/{folder}/name", new { name = "Mới" }));

        Assert.Equal((200, "MSG191"), (status, code));
        Assert.Equal("Mới", body.GetProperty("folder").GetProperty("name").GetString());
        Assert.Equal((400, "MSG188"), Pick(await Read(await Put(client, $"/api/folders/{folder}/name", new { name = "" }))));
        var (_, _, view) = await Read(await client.GetAsync($"/api/documents?folderId={folder}"));
        Assert.Equal(1, view.GetProperty("documents").GetArrayLength());
    }

    [Fact]
    public async Task Only_an_empty_folder_is_deleted()
    {
        var owner = await NewUser(fixture);
        var withDocument = await AddFolder(fixture, owner, "Có tài liệu");
        await AddDocument(fixture, owner, "a.pdf", withDocument);
        var withChild = await AddFolder(fixture, owner, "Có con");
        await AddFolder(fixture, owner, "Con", withChild);
        var empty = await AddFolder(fixture, owner, "Rỗng");
        using var client = fixture.Client(owner);

        Assert.Equal((409, "MSG196"), Pick(await Read(await client.DeleteAsync($"/api/folders/{withDocument}"))));
        Assert.Equal((409, "MSG196"), Pick(await Read(await client.DeleteAsync($"/api/folders/{withChild}"))));
        Assert.Equal((200, "MSG197"), Pick(await Read(await client.DeleteAsync($"/api/folders/{empty}"))));
        Assert.Equal((404, "MSG175"), Pick(await Read(await client.DeleteAsync($"/api/folders/{empty}"))));
    }

    [Fact]
    public async Task Folder_changes_that_cannot_be_saved_answer_their_own_codes()
    {
        var owner = await NewUser(fixture);
        var folder = await AddFolder(fixture, owner, "Thư mục");
        using var client = fixture.Client(owner);
        fixture.ReadFailure.Table = "folders";

        Assert.Equal((503, "MSG190"), Pick(await Read(await client.PostAsJsonAsync("/api/folders", new { name = "A" }))));
        Assert.Equal((503, "MSG192"), Pick(await Read(await Put(client, $"/api/folders/{folder}/name", new { name = "B" }))));
        Assert.Equal((503, "MSG195"), Pick(await Read(await Put(client, $"/api/folders/{folder}/parent", new { parentId = (Guid?)null }))));
        Assert.Equal((503, "MSG198"), Pick(await Read(await client.DeleteAsync($"/api/folders/{folder}"))));
        Assert.Equal((500, "MSG176"), Pick(await Read(await client.GetAsync("/api/documents"))));
    }

    // ---- UC-37, UC-39, UC-40a–c: documents ----

    [Fact]
    public async Task A_pdf_built_to_overflow_the_parsers_stack_is_refused_and_the_server_keeps_running()
    {
        // Nested page nodes: parsed in the server's own process, 20,000 of them (2 MB) ended it with a stack overflow,
        // which no catch can stop, and any signed-in person reaches this path through their library (ADR-0044). The
        // child's stack is 1 MB on Windows and 8 MB on Linux, so 200,000 (about 20 MB) overflow both.
        var owner = await NewUser(fixture);
        using var client = fixture.Client(owner);
        var deep = SampleFiles.DeepPageTreePdf(200_000);

        var refused = await Read(await client.PostAsync("/api/documents/upload", DocumentFixture.Form(("cay-sau.pdf", deep, "1"))));
        Assert.Equal((400, "MSG164"), Pick(refused));
        Assert.Equal((200, (string?)null), Pick(await Read(await client.GetAsync("/api/documents"))));
        // A real file right after it still goes through the child process.
        var added = await Read(await client.PostAsync("/api/documents/upload",
            DocumentFixture.Form(("that.pdf", SampleFiles.Pdf("that", pages: 2), null))));
        Assert.Equal((201, "MSG177"), Pick(added));
    }

    [Fact]
    public async Task Owner_uploads_into_a_folder_and_sees_the_documents_and_the_storage_used()
    {
        var owner = await NewUser(fixture);
        var folder = await AddFolder(fixture, owner, "Hồ sơ");
        using var client = fixture.Client(owner);
        var pdf = SampleFiles.Pdf("kho", pages: 3);
        var docx = SampleFiles.Docx();

        var (status, code, body) = await Read(await client.PostAsync($"/api/documents/upload?folderId={folder}",
            DocumentFixture.Form(("Tờ trình.pdf", pdf, "3"), ("Dự thảo.docx", docx, ""))));

        Assert.Equal((201, "MSG177"), (status, code));
        Assert.Equal(2, body.GetProperty("addedCount").GetInt32());
        var (_, _, view) = await Read(await client.GetAsync($"/api/documents?folderId={folder}"));
        var documents = view.GetProperty("documents").EnumerateArray().ToArray();
        Assert.Equal(["Dự thảo.docx", "Tờ trình.pdf"], documents.Select(d => d.GetProperty("fileName").GetString()));
        Assert.Equal(3, documents[1].GetProperty("pageCount").GetInt32());
        Assert.All(documents, d => Assert.Equal(0, d.GetProperty("meetingCount").GetInt32()));
        // The system's whole storage: at least these two, whatever other tests stored.
        Assert.True(view.GetProperty("storageUsedBytes").GetInt64() >= pdf.Length + docx.Length);
        await using var db = fixture.Db();
        // No meeting involved: a library row only, pointing at an immutable stored file (BR-068).
        var stored = await db.Documents.Where(d => d.OwnerId == owner).Select(d => d.StoredFile.StorageKey).ToListAsync();
        Assert.All(stored, key => Assert.True(fixture.Storage.Objects.ContainsKey(key)));
        Assert.False(await db.MeetingDocuments.AnyAsync(d => d.AddedById == owner));
    }

    [Fact]
    public async Task The_same_file_name_uploaded_again_into_a_folder_is_numbered()
    {
        // Lộc 22/12/2026: still added, as "(1)", "(2)"…; another folder's documents do not count.
        var owner = await NewUser(fixture);
        var folder = await AddFolder(fixture, owner, "Hồ sơ");
        using var client = fixture.Client(owner);
        async Task<string[]> Upload(Guid? at)
        {
            var (status, _, body) = await Read(await client.PostAsync(at is null ? "/api/documents/upload" : $"/api/documents/upload?folderId={at}",
                DocumentFixture.Form(("Tờ trình.pdf", SampleFiles.Pdf("kho"), null))));
            Assert.Equal(201, status);
            return [.. body.GetProperty("documents").EnumerateArray().Select(d => d.GetProperty("fileName").GetString()!)];
        }

        Assert.Equal(["Tờ trình.pdf"], await Upload(folder));
        Assert.Equal(["Tờ trình (1).pdf"], await Upload(folder));
        Assert.Equal(["Tờ trình.pdf"], await Upload(null));
        await using var db = fixture.Db();
        Assert.Equal(["Tờ trình (1).pdf", "Tờ trình.pdf"], (await db.Documents
            .Where(d => d.OwnerId == owner && d.FolderId == folder).Select(d => d.FileName).ToListAsync()).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task An_xlsx_goes_into_the_library_filters_by_type_and_keeps_its_extension()
    {
        // SCRUM-285 (review council 03/12/2026).
        var owner = await NewUser(fixture);
        await AddDocument(fixture, owner, "Tờ trình.pdf");
        using var client = fixture.Client(owner);

        var (status, code, body) = await Read(await client.PostAsync("/api/documents/upload",
            DocumentFixture.Form(("Số liệu.xlsx", SampleFiles.Xlsx(), null))));
        Assert.Equal((201, "MSG177"), (status, code));
        var id = body.GetProperty("documents")[0].GetProperty("id").GetGuid();

        var (_, _, view) = await Read(await client.GetAsync("/api/documents?type=xlsx"));
        var listed = Assert.Single(view.GetProperty("documents").EnumerateArray());
        Assert.Equal("Số liệu.xlsx", listed.GetProperty("fileName").GetString());
        Assert.Equal(DocumentFileRules.XlsxContentType, listed.GetProperty("contentType").GetString());
        Assert.Equal((400, "MSG347"), Pick(await Read(await Put(client, $"/api/documents/{id}/name", new { fileName = "Số liệu.docx" }))));
        (status, code, body) = await Read(await Put(client, $"/api/documents/{id}/name", new { fileName = "Số liệu (bản cuối).XLSX" }));
        Assert.Equal((200, "MSG183"), (status, code));
        Assert.Equal("Tên tài liệu không hợp lệ. Tên không được trống và phải giữ phần đuôi .pdf, .docx hoặc .xlsx của tệp.",
            (await Read(await Put(client, $"/api/documents/{id}/name", new { fileName = ".xlsx" }))).Body.GetProperty("message").GetString());
    }

    [Fact]
    public async Task Upload_checks_destination_files_and_limits()
    {
        var owner = await NewUser(fixture);
        var theirs = await AddFolder(fixture, await NewUser(fixture), "Riêng");
        using var client = fixture.Client(owner);

        Assert.Equal((404, "MSG179"), Pick(await Read(await client.PostAsync($"/api/documents/upload?folderId={theirs}",
            DocumentFixture.Form(("a.pdf", SampleFiles.Pdf(), null))))));
        var (status, code, body) = await Read(await client.PostAsync("/api/documents/upload",
            DocumentFixture.Form(("anh.pdf", SampleFiles.Png(), null))));
        Assert.Equal((400, "MSG164"), (status, code));
        Assert.True(body.GetProperty("errors").TryGetProperty("files[0]", out _));
        Assert.Equal("Hãy chọn tệp PDF, DOCX hoặc XLSX hợp lệ, mỗi tệp không quá 10 MB.", body.GetProperty("message").GetString());
        // UC-36a, UC-39, NFR: 10 MB a file.
        var big = new byte[DocumentFileRules.MaxFileBytes + 1];
        SampleFiles.Pdf().CopyTo(big, 0);
        Assert.Equal((400, "MSG164"), Pick(await Read(await client.PostAsync("/api/documents/upload",
            DocumentFixture.Form(("lon.pdf", big, null))))));
        var eleven = Enumerable.Range(0, 11).Select(i => ($"{i}.pdf", SampleFiles.Pdf(), (string?)null)).ToArray();
        (status, code, body) = await Read(await client.PostAsync("/api/documents/upload", DocumentFixture.Form(eleven)));
        Assert.Equal((400, "MSG288"), (status, code));
        Assert.Equal("Mỗi lần tải tối đa 10 tệp, tổng dung lượng không quá 100 MB.", body.GetProperty("message").GetString());
    }

    [Fact]
    public async Task Upload_past_the_storage_limit_adds_nothing()
    {
        var owner = await NewUser(fixture);
        await using var _ = await FillStorage(fixture, owner, room: 10);
        using var client = fixture.Client(owner);
        var before = fixture.Storage.Objects.Count;

        Assert.Equal((409, "MSG346"), Pick(await Read(await client.PostAsync("/api/documents/upload",
            DocumentFixture.Form(("a.pdf", SampleFiles.Pdf(), null))))));

        Assert.Equal(before, fixture.Storage.Objects.Count);
        await using var db = fixture.Db();
        Assert.Equal(0, await db.Documents.CountAsync(d => d.OwnerId == owner));
        Assert.Equal(0, await db.StoredFiles.CountAsync(f => f.UploadedById == owner && f.OriginalFileName == "a.pdf"));
    }

    [Fact]
    public async Task The_limit_is_the_whole_systems_whoever_filled_it()
    {
        // Someone else's files took the room: a meeting upload is refused as well (ADR-0034).
        var s = await fixture.Seed();
        await using var _ = await FillStorage(fixture, await NewUser(fixture), room: 10);
        using var client = fixture.Client(s.Secretary);

        Assert.Equal((409, "MSG346"), Pick(await Read(await client.PostAsync(s.Url,
            DocumentFixture.Form(("x.pdf", SampleFiles.Pdf(), null))))));

        await using var db = fixture.Db();
        Assert.Equal(0, await db.MeetingDocuments.CountAsync(d => d.MeetingId == s.MeetingId));
    }

    [Fact]
    public async Task Two_uploads_at_once_near_the_limit_let_only_one_in()
    {
        var owner = await NewUser(fixture);
        var pdf = SampleFiles.Pdf("x");
        await using var _ = await FillStorage(fixture, owner, room: pdf.Length * 3 / 2);
        using var client = fixture.Client(owner);

        var results = await Task.WhenAll(Enumerable.Range(0, 2).Select(async _ =>
            Pick(await Read(await client.PostAsync("/api/documents/upload", DocumentFixture.Form(("x.pdf", pdf, null)))))));

        // Another collection may store a file meanwhile; never both in.
        Assert.Contains((409, (string?)"MSG346"), results);
        Assert.True(results.Count(r => r.Item1 == 201) <= 1);
        await using var db = fixture.Db();
        Assert.True(await db.StoredFiles.Where(f => f.PurgedAt == null).SumAsync(f => f.ByteSize) <= StorageLimit);
    }

    [Fact]
    public async Task A_refused_upload_gives_its_room_back()
    {
        // The rows reserve room before the bytes go up; a failed upload must not keep it until the purge.
        var owner = await NewUser(fixture);
        using var client = fixture.Client(owner);
        fixture.Storage.BeforeWrite = _ => throw new IOException("R2 down");
        try
        {
            Assert.Equal(503, (await Read(await client.PostAsync("/api/documents/upload",
                DocumentFixture.Form(("r.pdf", SampleFiles.Pdf(), null))))).Item1);
        }
        finally { fixture.Storage.BeforeWrite = null; }

        await using var db = fixture.Db();
        Assert.All(await db.StoredFiles.Where(f => f.UploadedById == owner).ToListAsync(), f => Assert.NotNull(f.PurgedAt));
    }

    [Fact]
    public async Task A_failed_store_adds_nothing_and_leaves_no_object()
    {
        var owner = await NewUser(fixture);
        using var client = fixture.Client(owner);
        fixture.Storage.BeforeWrite = n => n == 2 ? throw new IOException("R2 down") : Task.CompletedTask;
        var before = fixture.Storage.Objects.Count;

        Assert.Equal((503, "MSG178"), Pick(await Read(await client.PostAsync("/api/documents/upload",
            DocumentFixture.Form(("a.pdf", SampleFiles.Pdf("1"), null), ("b.pdf", SampleFiles.Pdf("2"), null))))));

        Assert.Equal(before, fixture.Storage.Objects.Count);
        fixture.Storage.Reset();
        fixture.Storage.Configured = false;
        Assert.Equal((503, "MSG178"), Pick(await Read(await client.PostAsync("/api/documents/upload",
            DocumentFixture.Form(("a.pdf", SampleFiles.Pdf(), null))))));
        await using var db = fixture.Db();
        Assert.False(await db.Documents.AnyAsync(d => d.OwnerId == owner));
    }

    [Fact]
    public async Task Search_and_type_filter_stay_within_the_location()
    {
        var owner = await NewUser(fixture);
        var folder = await AddFolder(fixture, owner, "Thư mục");
        await AddDocument(fixture, owner, "Báo cáo quý 3.pdf");
        await AddDocument(fixture, owner, "Báo cáo quý 4.docx", docx: true);
        await AddDocument(fixture, owner, "100%_xong.pdf");
        await AddDocument(fixture, owner, "Báo cáo trong thư mục.pdf", folder);
        using var client = fixture.Client(owner);

        async Task<string[]> Names(string query) => (await Read(await client.GetAsync("/api/documents" + query))).Body
            .GetProperty("documents").EnumerateArray().Select(d => d.GetProperty("fileName").GetString()!).ToArray();

        Assert.Equal(["Báo cáo quý 3.pdf", "Báo cáo quý 4.docx"], await Names("?q=báo CÁO"));
        // Without marks, like every search box.
        Assert.Equal(["Báo cáo quý 3.pdf", "Báo cáo quý 4.docx"], await Names("?q=bao%20cao%20QUY"));
        Assert.Equal(["Báo cáo quý 4.docx"], await Names("?q=báo&type=docx"));
        // % and _ are literal characters, not wildcards.
        Assert.Equal(["100%_xong.pdf"], await Names("?q=%25_"));
        Assert.Equal(["Báo cáo trong thư mục.pdf"], await Names($"?folderId={folder}&q=báo"));
    }

    [Fact]
    public async Task Meeting_count_only_includes_meetings_the_owner_can_view_and_still_using_the_file()
    {
        var s = await fixture.Seed();
        var document = await AddDocument(fixture, s.Secretary, "Tờ trình.pdf");
        await using (var db = fixture.Db())
        {
            var file = await db.Documents.Where(d => d.Id == document).Select(d => d.StoredFileId).SingleAsync();
            var hidden = new Meeting { Title = "Không xem được", CreatedById = s.Outsider, Status = MeetingStatus.Draft,
                PlannedStartTime = DocumentFixture.PlannedStart, PlannedEndTime = DocumentFixture.PlannedStart.AddHours(1) };
            var removedFrom = (await fixture.Seed()).MeetingId;
            db.Meetings.Add(hidden);
            db.MeetingParticipants.Add(new MeetingParticipant { MeetingId = removedFrom, UserId = s.Secretary, Role = MeetingRole.Member });
            db.MeetingDocuments.AddRange(
                new MeetingDocument { MeetingId = s.MeetingId, StoredFileId = file, DocumentId = document, FileName = "x", AddedById = s.Secretary },
                new MeetingDocument { MeetingId = hidden.Id, StoredFileId = file, DocumentId = document, FileName = "x", AddedById = s.Secretary },
                new MeetingDocument { MeetingId = removedFrom, StoredFileId = file, DocumentId = document, FileName = "x",
                    AddedById = s.Secretary, RemovedAt = DateTimeOffset.UtcNow, RemovedById = s.Secretary });
            await db.SaveChangesAsync();
        }
        using var client = fixture.Client(s.Secretary);

        var (_, _, view) = await Read(await client.GetAsync("/api/documents"));

        var row = view.GetProperty("documents").EnumerateArray().Single(d => d.GetProperty("id").GetGuid() == document);
        Assert.Equal(1, row.GetProperty("meetingCount").GetInt32());
    }

    [Fact]
    public async Task In_meeting_marks_files_already_in_a_meeting_the_owner_may_add_to_and_nothing_else()
    {
        var s = await fixture.Seed();
        var inMeeting = await AddDocument(fixture, s.Secretary, "Đã có.pdf");
        var removed = await AddDocument(fixture, s.Secretary, "Đã gỡ.pdf");
        var fresh = await AddDocument(fixture, s.Secretary, "Chưa có.pdf");
        Guid hidden;
        await using (var db = fixture.Db())
        {
            var files = await db.Documents.Where(d => d.Id == inMeeting || d.Id == removed)
                .ToDictionaryAsync(d => d.Id, d => d.StoredFileId);
            var other = new Meeting { Title = "Không xem được", CreatedById = s.Outsider, Status = MeetingStatus.Draft,
                PlannedStartTime = DocumentFixture.PlannedStart, PlannedEndTime = DocumentFixture.PlannedStart.AddHours(1) };
            db.Meetings.Add(other);
            hidden = other.Id;
            db.MeetingDocuments.AddRange(
                new MeetingDocument { MeetingId = s.MeetingId, StoredFileId = files[inMeeting], DocumentId = inMeeting,
                    FileName = "x", AddedById = s.Secretary },
                new MeetingDocument { MeetingId = s.MeetingId, StoredFileId = files[removed], DocumentId = removed,
                    FileName = "y", AddedById = s.Secretary, RemovedAt = DateTimeOffset.UtcNow, RemovedById = s.Secretary },
                // Every file in a meeting the owner cannot view: the flag must not reveal it.
                new MeetingDocument { MeetingId = hidden, StoredFileId = files[inMeeting], DocumentId = inMeeting,
                    FileName = "x", AddedById = s.Secretary },
                new MeetingDocument { MeetingId = hidden, StoredFileId = files[removed], DocumentId = removed,
                    FileName = "y", AddedById = s.Secretary });
            await db.SaveChangesAsync();
        }
        using var client = fixture.Client(s.Secretary);

        async Task<Dictionary<Guid, bool>> Marks(string query)
        {
            var (status, _, view) = await Read(await client.GetAsync("/api/documents" + query));
            Assert.Equal(200, status);
            return view.GetProperty("documents").EnumerateArray().Where(d => d.GetProperty("id").GetGuid() is var id
                    && (id == inMeeting || id == removed || id == fresh))
                .ToDictionary(d => d.GetProperty("id").GetGuid(), d => d.GetProperty("inMeeting").GetBoolean());
        }

        var marks = await Marks($"?meetingId={s.MeetingId}");
        Assert.True(marks[inMeeting]);
        Assert.False(marks[removed]);
        Assert.False(marks[fresh]);
        // No meeting asked about, one the owner cannot view, or one that does not exist: nothing is marked.
        Assert.All(await Marks(""), m => Assert.False(m.Value));
        Assert.All(await Marks($"?meetingId={hidden}"), m => Assert.False(m.Value));
        Assert.All(await Marks($"?meetingId={Guid.NewGuid()}"), m => Assert.False(m.Value));

        // A Member who views the meeting and owns a file in it still learns nothing: only who may add is told
        // (a document on a draft vote is hidden from Members, BR-086, BR-087).
        var member = await NewUser(fixture);
        var own = await AddDocument(fixture, member, "Của thành viên.pdf");
        await using (var db = fixture.Db())
        {
            db.MeetingParticipants.Add(new MeetingParticipant { MeetingId = s.MeetingId, UserId = member, Role = MeetingRole.Member });
            db.MeetingDocuments.Add(new MeetingDocument { MeetingId = s.MeetingId, DocumentId = own, FileName = "z", AddedById = s.Secretary,
                StoredFileId = await db.Documents.Where(d => d.Id == own).Select(d => d.StoredFileId).SingleAsync() });
            await db.SaveChangesAsync();
        }
        using var memberClient = fixture.Client(member);
        var (_, _, memberView) = await Read(await memberClient.GetAsync($"/api/documents?meetingId={s.MeetingId}"));
        var mine = memberView.GetProperty("documents").EnumerateArray().Single(d => d.GetProperty("id").GetGuid() == own);
        Assert.Equal(1, mine.GetProperty("meetingCount").GetInt32());
        Assert.False(mine.GetProperty("inMeeting").GetBoolean());
    }

    [Fact]
    public async Task Rename_keeps_the_extension_and_leaves_meeting_copies_alone()
    {
        var s = await fixture.Seed();
        var document = await AddDocument(fixture, s.Secretary, "Cũ.pdf");
        using var client = fixture.Client(s.Secretary);
        Assert.Equal(201, (await Read(await client.PostAsJsonAsync($"/api/meetings/{s.MeetingId}/documents",
            new { documentIds = new[] { document } }))).Status);

        var (status, code, body) = await Read(await Put(client, $"/api/documents/{document}/name", new { fileName = " Mới.PDF " }));

        Assert.Equal((200, "MSG183"), (status, code));
        Assert.Equal("Mới.PDF", body.GetProperty("document").GetProperty("fileName").GetString());
        Assert.Equal(1, body.GetProperty("document").GetProperty("meetingCount").GetInt32());
        Assert.Equal((400, "MSG347"), Pick(await Read(await Put(client, $"/api/documents/{document}/name", new { fileName = "Mới.html" }))));
        Assert.Equal((400, "MSG347"), Pick(await Read(await Put(client, $"/api/documents/{document}/name", new { fileName = "  " }))));
        Assert.Equal((400, "MSG347"), Pick(await Read(await Put(client, $"/api/documents/{document}/name", new { fileName = ".pdf" }))));
        await using var db = fixture.Db();
        // UC-40b: the meeting keeps the name it was added with.
        Assert.Equal("Cũ.pdf", await db.MeetingDocuments.Where(d => d.DocumentId == document).Select(d => d.FileName).SingleAsync());
    }

    [Fact]
    public async Task Move_goes_to_an_owned_folder_or_the_root()
    {
        var owner = await NewUser(fixture);
        var folder = await AddFolder(fixture, owner, "Đích");
        var theirs = await AddFolder(fixture, await NewUser(fixture), "Riêng");
        var document = await AddDocument(fixture, owner, "a.pdf");
        using var client = fixture.Client(owner);

        var (status, code, body) = await Read(await Put(client, $"/api/documents/{document}/folder", new { folderId = folder }));
        Assert.Equal((200, "MSG185"), (status, code));
        Assert.Equal(folder, body.GetProperty("document").GetProperty("folderId").GetGuid());
        Assert.Equal((404, "MSG179"), Pick(await Read(await Put(client, $"/api/documents/{document}/folder", new { folderId = theirs }))));
        Assert.Equal((200, "MSG185"), Pick(await Read(await Put(client, $"/api/documents/{document}/folder", new { folderId = (Guid?)null }))));
    }

    [Fact]
    public async Task Someone_elses_document_is_not_there()
    {
        var owner = await NewUser(fixture);
        var theirs = await AddDocument(fixture, await NewUser(fixture), "riêng.pdf");
        using var client = fixture.Client(owner);

        Assert.Equal((404, "MSG175"), Pick(await Read(await Put(client, $"/api/documents/{theirs}/name", new { fileName = "x.pdf" }))));
        Assert.Equal((404, "MSG175"), Pick(await Read(await Put(client, $"/api/documents/{theirs}/folder", new { folderId = (Guid?)null }))));
        Assert.Equal((404, "MSG175"), Pick(await Read(await client.DeleteAsync($"/api/documents/{theirs}"))));
        Assert.Equal((404, "MSG175"), Pick(await Read(await client.GetAsync($"/api/documents/{theirs}/content"))));
    }

    [Fact]
    public async Task Deleting_from_the_library_leaves_the_meeting_copy_readable()
    {
        var s = await fixture.Seed();
        var document = await AddDocument(fixture, s.Secretary, "Tờ trình.pdf");
        using var client = fixture.Client(s.Secretary);
        var (_, _, added) = await Read(await client.PostAsJsonAsync($"/api/meetings/{s.MeetingId}/documents",
            new { documentIds = new[] { document } }));
        var meetingDocument = added.GetProperty("documents")[0].GetProperty("id").GetGuid();

        Assert.Equal((200, "MSG180"), Pick(await Read(await client.DeleteAsync($"/api/documents/{document}"))));

        // BR-074–BR-076: still there for the meeting, even once the owner is deactivated.
        await using (var db = fixture.Db())
        {
            Assert.Null(await db.MeetingDocuments.Where(d => d.Id == meetingDocument).Select(d => d.DocumentId).SingleAsync());
            await db.Users.Where(u => u.Id == s.Secretary).ExecuteUpdateAsync(u => u.SetProperty(x => x.IsActive, false));
        }
        using var member = fixture.Client(s.Member);
        var content = await member.GetAsync(s.ContentUrl(meetingDocument));
        Assert.Equal(200, (int)content.StatusCode);
        Assert.Equal(SampleFiles.Pdf("Tờ trình.pdf"), await content.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    public async Task Document_changes_that_cannot_be_saved_answer_their_own_codes()
    {
        var owner = await NewUser(fixture);
        var document = await AddDocument(fixture, owner, "a.pdf");
        using var client = fixture.Client(owner);
        fixture.ReadFailure.Table = "documents";

        Assert.Equal((503, "MSG184"), Pick(await Read(await Put(client, $"/api/documents/{document}/name", new { fileName = "b.pdf" }))));
        Assert.Equal((503, "MSG186"), Pick(await Read(await Put(client, $"/api/documents/{document}/folder", new { folderId = (Guid?)null }))));
        Assert.Equal((503, "MSG181"), Pick(await Read(await client.DeleteAsync($"/api/documents/{document}"))));
    }

    [Fact]
    public async Task Owner_opens_their_document_and_a_missing_object_is_gone_for_good()
    {
        var owner = await NewUser(fixture);
        var document = await AddDocument(fixture, owner, "Đọc.pdf");
        using var client = fixture.Client(owner);

        var response = await client.GetAsync($"/api/documents/{document}/content");
        Assert.Equal(200, (int)response.StatusCode);
        Assert.Equal(SampleFiles.Pdf("Đọc.pdf"), await response.Content.ReadAsByteArrayAsync());
        Assert.Equal("attachment", response.Content.Headers.ContentDisposition!.DispositionType);

        fixture.Storage.Objects.Clear();
        Assert.Equal((410, "MSG382"), Pick(await Read(await client.GetAsync($"/api/documents/{document}/content"))));
        Assert.Equal((410, "MSG382"), Pick(await Read(await client.GetAsync($"/api/documents/{document}/content?download=true"))));
        fixture.Storage.Configured = false;
        Assert.Equal((503, "MSG158"), Pick(await Read(await client.GetAsync($"/api/documents/{document}/content"))));
    }

    // ---- PO 27/10/2026: an administrator reads a deactivated person's library ----

    [Fact]
    public async Task Administrator_reads_a_deactivated_library_and_every_read_is_audited()
    {
        var owner = await NewUser(fixture, active: false);
        var folder = await AddFolder(fixture, owner, "Hồ sơ");
        var document = await AddDocument(fixture, owner, "Bàn giao.pdf", folder);
        using var admin = await AdminClient();

        var (status, _, view) = await Read(await admin.GetAsync($"/api/users/{owner}/library?folderId={folder}"));
        Assert.Equal(200, status);
        Assert.Equal(document, view.GetProperty("documents")[0].GetProperty("id").GetGuid());
        var content = await admin.GetAsync($"/api/users/{owner}/library/documents/{document}/content");
        Assert.Equal(200, (int)content.StatusCode);

        await using var db = fixture.Db();
        var audit = await db.AuditLog.Where(a => a.ObjectId == owner).ToListAsync();
        Assert.Equal(2, audit.Count);
        Assert.All(audit, a => Assert.Equal((AuditActions.PersonalLibraryRead, AuditActions.UserObjectType), (a.Action, a.ObjectType)));
    }

    [Fact]
    public async Task Nobody_else_reads_an_active_library_and_a_non_administrator_is_refused()
    {
        var active = await NewUser(fixture);
        var document = await AddDocument(fixture, active, "a.pdf");
        using var admin = await AdminClient();

        Assert.Equal((404, "MSG175"), Pick(await Read(await admin.GetAsync($"/api/users/{active}/library"))));
        Assert.Equal((404, "MSG175"), Pick(await Read(await admin.GetAsync($"/api/users/{active}/library/documents/{document}/content"))));
        using var member = fixture.Client(await NewUser(fixture));
        Assert.Equal(403, (int)(await member.GetAsync($"/api/users/{active}/library")).StatusCode);
        await using var db = fixture.Db();
        Assert.False(await db.AuditLog.AnyAsync(a => a.ObjectId == active));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Administrator_does_not_see_files_or_folders_of_a_secret_meeting_even_one_they_can_view(bool member)
    {
        // The Secretary uploads into a Secret meeting: the file lands in their library, in the meeting's folder.
        var s = await fixture.Seed(sensitivity: Sensitivity.Secret);
        using (var secretary = fixture.Client(s.Secretary))
            Assert.Equal(201, (int)(await secretary.PostAsync(s.Url, DocumentFixture.Form(("Mật.pdf", SampleFiles.Pdf("mật"), null)))).StatusCode);
        Guid meetingFolder, secretDocument;
        await using (var db = fixture.Db())
        {
            meetingFolder = await db.Folders.Where(f => f.OwnerId == s.Secretary && f.MeetingId == s.MeetingId).Select(f => f.Id).SingleAsync();
            secretDocument = await db.Documents.Where(d => d.FolderId == meetingFolder).Select(d => d.Id).SingleAsync();
        }
        var sub = await AddFolder(fixture, s.Secretary, "Con của thư mục cuộc họp", meetingFolder);
        // Moved to the root, the file is still the meeting's.
        var moved = await AddDocument(fixture, s.Secretary, "Khác.pdf", meetingFolder);
        await using (var db = fixture.Db())
        {
            await db.Documents.Where(d => d.Id == secretDocument).ExecuteUpdateAsync(d => d.SetProperty(x => x.FolderId, (Guid?)null));
            await db.Users.Where(u => u.Id == s.Secretary).ExecuteUpdateAsync(u => u.SetProperty(x => x.IsActive, false));
        }
        var loose = await AddDocument(fixture, s.Secretary, "Thường.pdf");
        using var admin = await AdminClient(member ? s.MeetingId : null);

        var (status, _, view) = await Read(await admin.GetAsync($"/api/users/{s.Secretary}/library"));

        Assert.Equal(200, status);
        Assert.Equal([loose], view.GetProperty("documents").EnumerateArray().Select(d => d.GetProperty("id").GetGuid()));
        var folders = view.GetProperty("folders").EnumerateArray().Select(f => f.GetProperty("id").GetGuid()).ToList();
        Assert.DoesNotContain(meetingFolder, folders);
        Assert.DoesNotContain(sub, folders);
        Assert.Equal((404, "MSG175"), Pick(await Read(await admin.GetAsync($"/api/users/{s.Secretary}/library/documents/{secretDocument}/content?download=true"))));
        Assert.Equal((404, "MSG175"), Pick(await Read(await admin.GetAsync($"/api/users/{s.Secretary}/library/documents/{moved}/content"))));
        Assert.Equal((404, "MSG175"), Pick(await Read(await admin.GetAsync($"/api/users/{s.Secretary}/library?folderId={sub}"))));
        Assert.Equal(200, (int)(await admin.GetAsync($"/api/users/{s.Secretary}/library/documents/{loose}/content")).StatusCode);
        if (!member) return;
        // A Member reads it through the meeting, under its rules: Secret documents are not downloaded (BR-081).
        Guid meetingDocument;
        await using (var db = fixture.Db())
            meetingDocument = await db.MeetingDocuments.Where(d => d.MeetingId == s.MeetingId).Select(d => d.Id).SingleAsync();
        Assert.Equal((403, "MSG159"), Pick(await Read(await admin.GetAsync($"/api/meetings/{s.MeetingId}/documents/{meetingDocument}/content?download=true"))));
    }

    private static (int, string?) Pick((int Status, string? Code, JsonElement Body) result) => (result.Status, result.Code);
}
