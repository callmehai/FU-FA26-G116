using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TrustCabinet.Domain.Documents;
using TrustCabinet.Domain.Entities;
using TrustCabinet.Domain.Enums;
using TrustCabinet.Web.Tests.Participants;
using static TrustCabinet.Web.Tests.Attendance.AttendanceEndpointTests;
using static TrustCabinet.Web.Tests.Participants.ParticipantEndpointTests;
using static TrustCabinet.Web.Tests.Votes.VoteEndpointTests;

namespace TrustCabinet.Web.Tests.Votes;

/// <summary>SCRUM-96: UC-42 and the reading requirement of UC-65 (BR-094, BR-095, UC-42, UC-65, BR-096, BR-097).</summary>
public sealed class VoteReadConfirmationTests(ParticipantFixture f) : IClassFixture<ParticipantFixture>
{
    /// <summary>A meeting document written straight to the database; nothing here reads its bytes.</summary>
    private async Task<Guid> Document(ParticipantFixture.Scenario s, string name = "Tờ trình.pdf")
    {
        await using var db = f.Db();
        var fileId = Guid.CreateVersion7();
        var document = new MeetingDocument
        {
            MeetingId = s.MeetingId, FileName = name, AddedById = s.Secretary, AddedAt = f.Clock.Now,
            StoredFile = new StoredFile
            {
                Id = fileId, StorageKey = DocumentFileRules.StorageKey(fileId), OriginalFileName = name,
                ContentType = DocumentFileRules.PdfContentType, ByteSize = 10, ContentSha256 = new string('c', 64), PageCount = 3,
                UploadedById = s.Secretary, UploadedAt = f.Clock.Now
            }
        };
        db.MeetingDocuments.Add(document);
        await db.SaveChangesAsync();
        return document.Id;
    }

    private static async Task Attach(HttpClient manager, ParticipantFixture.Scenario s, Guid vote, params Guid[] documents)
        => await Code(await manager.PostAsJsonAsync($"{s.Url}/votes/{vote}/documents", new { meetingDocumentIds = documents }),
            200, "MSG265");

    private static Task<HttpResponseMessage> Confirm(HttpClient client, ParticipantFixture.Scenario s, Guid document,
        bool? lastPageReached = true)
        => client.PostAsJsonAsync($"{s.Url}/documents/{document}/read-confirmation", new { lastPageReached });

    [Fact]
    public async Task A_voter_confirms_each_vote_document_before_the_ballot_is_accepted()
    {
        var s = await f.Seed(MeetingStatus.InProgress);
        using var chair = f.Client(s.Chair); using var secretary = f.Client(s.Secretary); using var member = f.Client(s.Member);
        var first = await Document(s, "Tờ trình.pdf"); var second = await Document(s, "Phụ lục.pdf");
        var vote = await Draft(secretary, s);
        await Attach(secretary, s, vote, first, second);
        await Code(await chair.PostAsync($"{s.Url}/votes/{vote}/open", null), 200, "MSG217");
        var option = (await Options(member, s, vote))[0];

        var refused = await Code(await Ballot(member, s, vote, option), 409, "MSG252");
        Assert.Equal([first, second], refused.GetProperty("documents").EnumerateArray().Select(d => d.GetProperty("id").GetGuid()));

        // The viewer says the last page was reached; nothing is recorded until it does (UC-42).
        await Code(await Confirm(member, s, first, false), 400, "MSG254");
        await Code(await Confirm(member, s, first, null), 400, "MSG254");
        await Code(await member.PostAsync($"{s.Url}/documents/{first}/read-confirmation",
            new StringContent("{}", Encoding.UTF8, "text/plain")), 415, "MSG34");
        await Code(await member.PostAsync($"{s.Url}/documents/{first}/read-confirmation",
            new StringContent(new string(' ', 65 * 1024) + "{}", Encoding.UTF8, "application/json")), 413, "MSG87");
        var confirmed = await Code(await Confirm(member, s, first), 200, "MSG253");
        Assert.False(confirmed.GetProperty("alreadyConfirmed").GetBoolean());
        Assert.Equal(f.Clock.Now, confirmed.GetProperty("confirmedAt").GetDateTimeOffset());

        // Confirmed once and never withdrawn: a second tick reports the first (UC-42 AF-1).
        f.Clock.Now = f.Clock.Now.AddMinutes(5);
        var again = await Code(await Confirm(member, s, first, false), 200, "MSG253");
        Assert.True(again.GetProperty("alreadyConfirmed").GetBoolean());
        Assert.Equal(confirmed.GetProperty("confirmedAt").GetDateTimeOffset(), again.GetProperty("confirmedAt").GetDateTimeOffset());
        var documents = (await Detail(member, s, vote)).GetProperty("documents").EnumerateArray().ToArray();
        Assert.Equal(JsonValueKind.String, documents[0].GetProperty("readConfirmedAt").ValueKind);
        Assert.Equal(JsonValueKind.Null, documents[1].GetProperty("readConfirmedAt").ValueKind);

        refused = await Code(await Ballot(member, s, vote, option), 409, "MSG252");
        Assert.Equal(second, Assert.Single(refused.GetProperty("documents").EnumerateArray()).GetProperty("id").GetGuid());

        // A vote document removed from the meeting while the vote is open no longer counts (UC-65).
        await using (var db = f.Db())
            await db.MeetingDocuments.Where(d => d.Id == second).ExecuteUpdateAsync(u => u.SetProperty(d => d.RemovedAt, f.Clock.Now));
        Assert.Equal(1, (await Detail(member, s, vote)).GetProperty("documentCount").GetInt32());
        await Code(await Ballot(member, s, vote, option), 200, "MSG227");
    }

    [Fact]
    public async Task Only_a_document_of_a_vote_the_reader_may_see_can_be_confirmed()
    {
        var s = await f.Seed(MeetingStatus.InProgress);
        using var secretary = f.Client(s.Secretary); using var member = f.Client(s.Member); using var outsider = f.Client(s.Outsider);
        var loose = await Document(s, "Không gắn biểu quyết.pdf");
        var draftOnly = await Document(s, "Gắn nháp.pdf");
        var vote = await Draft(secretary, s);
        await Attach(secretary, s, vote, draftOnly);

        await Code(await Confirm(member, s, loose), 404, "MSG156");
        // A draft is the Chair's and the Secretary's alone, so its document is not a vote document to anyone else (BR-086, BR-087).
        await Code(await Confirm(member, s, draftOnly), 404, "MSG156");
        await Code(await Confirm(outsider, s, draftOnly), 404, "MSG156");
        await Code(await Confirm(secretary, s, Guid.CreateVersion7()), 404, "MSG156");
        // The Secretary sees the draft, but nobody votes in it yet: no confirmation waits for a ballot.
        await Code(await Confirm(secretary, s, draftOnly), 409, "MSG224");
        await using var db = f.Db();
        Assert.False(await db.DocumentReadConfirmations.AnyAsync(c => c.MeetingDocumentId == draftOnly));
    }

    [Fact]
    public async Task Only_a_voter_of_an_open_vote_confirms_and_the_confirmation_outlives_a_detach()
    {
        var s = await f.Seed(MeetingStatus.InProgress);
        using var chair = f.Client(s.Chair); using var secretary = f.Client(s.Secretary); using var member = f.Client(s.Member);
        var shared = await Document(s, "Dùng chung.pdf");
        var chairOnly = await Draft(secretary, s, Body(roles: ["Chair"]));
        await Attach(secretary, s, chairOnly, shared);
        var draft = await Draft(secretary, s);
        await Attach(secretary, s, draft, shared);
        await Code(await chair.PostAsync($"{s.Url}/votes/{chairOnly}/open", null), 200, "MSG217");

        // The Member sees the Open vote but is not on its fixed list (UC-65's MSG224).
        await Code(await Confirm(member, s, shared), 409, "MSG224");
        var confirmed = await Confirm(chair, s, shared);
        await Code(confirmed, 200, "MSG253");
        // A confirmation must never be served from a cache.
        Assert.True(confirmed.Headers.CacheControl?.NoStore);

        // Detaching from the draft keeps the confirmation (UC-68b).
        await Code(await secretary.DeleteAsync($"{s.Url}/votes/{draft}/documents/{shared}"), 200, "MSG268");
        await using (var db = f.Db())
            Assert.True(await db.DocumentReadConfirmations.AnyAsync(c => c.MeetingDocumentId == shared && c.UserId == s.Chair));

        // Once the vote stops taking ballots there is nothing left to confirm for (UC-65's MSG225).
        var later = await Document(s, "Sau khi đóng.pdf");
        var closing = await Draft(secretary, s, Body(roles: ["Chair"]));
        await Attach(secretary, s, closing, later);
        await Code(await chair.PostAsync($"{s.Url}/votes/{chairOnly}/close", null), 200, "MSG229");
        await Code(await chair.PostAsync($"{s.Url}/votes/{closing}/open", null), 200, "MSG217");
        await Code(await chair.PostAsync($"{s.Url}/votes/{closing}/close", null), 200, "MSG229");
        await Code(await Confirm(chair, s, later), 409, "MSG225");
    }

    [Fact]
    public async Task A_guest_confirms_and_casts_a_secret_ballot_and_the_confirmation_says_nothing_about_the_choice()
    {
        var s = await f.Seed(MeetingStatus.InProgress); var invitation = await Guest(f, s);
        using var chair = f.Client(s.Chair); using var secretary = f.Client(s.Secretary);
        using var guest = f.Guest(s.MeetingId, invitation.Id);
        var document = await Document(s);
        var vote = await Draft(secretary, s, Body(anonymous: true, roles: ["Guest"]));
        await Attach(secretary, s, vote, document);
        await Code(await chair.PostAsync($"{s.Url}/votes/{vote}/open", null), 200, "MSG217");
        var option = (await Options(guest, s, vote))[0];

        await Code(await Ballot(guest, s, vote, option), 409, "MSG252");
        await Code(await Confirm(guest, s, document), 200, "MSG253");
        await Code(await Ballot(guest, s, vote, option), 200, "MSG227");

        await using var db = f.Db();
        var confirmation = await db.DocumentReadConfirmations.SingleAsync(c => c.MeetingDocumentId == document);
        Assert.Equal(invitation.Id, confirmation.GuestInvitationId);
        Assert.Null(confirmation.UserId);
        // Stored apart from ballots: nothing on the row points at a vote, an option or a choice (BR-096, BR-097).
        var columns = db.Model.FindEntityType(typeof(DocumentReadConfirmation))!.GetProperties().Select(p => p.Name).Order();
        Assert.Equal(["ConfirmedAt", "CreatedAt", "GuestInvitationId", "Id", "MeetingDocumentId", "UpdatedAt", "UserId"], columns);
        Assert.False(await db.VoteChoices.AnyAsync(c => c.VotingSessionId == vote && c.GuestInvitationId != null));
    }

    /// <summary>The Documents tab's vote group (UC-35a AF-1, SCRUM-21): <c>votes</c> of GET …/documents.</summary>
    private static async Task<JsonElement[]> VoteGroups(HttpClient client, ParticipantFixture.Scenario s)
        => (await List(client, s)).GetProperty("votes").EnumerateArray().ToArray();

    private static async Task<JsonElement> List(HttpClient client, ParticipantFixture.Scenario s)
    {
        using var response = await client.GetAsync($"{s.Url}/documents");
        Assert.Equal(200, (int)response.StatusCode);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();
    }

    [Fact]
    public async Task The_documents_tab_groups_documents_by_vote_with_the_readers_own_confirmation()
    {
        var s = await f.Seed(MeetingStatus.InProgress);
        using var chair = f.Client(s.Chair); using var secretary = f.Client(s.Secretary); using var member = f.Client(s.Member);
        var report = await Document(s, "Tờ trình.pdf"); var annex = await Document(s, "Phụ lục.pdf");
        var draftOnly = await Document(s, "Dự thảo.pdf");
        var opened = await Draft(secretary, s);
        await Attach(secretary, s, opened, report, annex);
        await Code(await chair.PostAsync($"{s.Url}/votes/{opened}/open", null), 200, "MSG217");
        var draft = await Draft(secretary, s);
        await Attach(secretary, s, draft, draftOnly, report);

        // A draft and its documents are the Chair's and the Secretary's alone (BR-086, BR-087).
        var forMember = await VoteGroups(member, s);
        var group = Assert.Single(forMember);
        Assert.Equal(opened, group.GetProperty("id").GetGuid());
        Assert.Equal("Open", group.GetProperty("status").GetString());
        Assert.Equal([report, annex], group.GetProperty("documents").EnumerateArray().Select(d => d.GetProperty("id").GetGuid()));
        Assert.All(group.GetProperty("documents").EnumerateArray(),
            d => Assert.Equal(JsonValueKind.Null, d.GetProperty("readConfirmedAt").ValueKind));
        // "Not read" means something only to a voter of an Open vote (UC-42): never on a draft.
        Assert.True(group.GetProperty("canConfirmRead").GetBoolean());
        var forSecretary = await VoteGroups(secretary, s);
        Assert.Equal([opened, draft], forSecretary.Select(v => v.GetProperty("id").GetGuid()));
        Assert.False(forSecretary[1].GetProperty("canConfirmRead").GetBoolean());

        // Each reader sees their own confirmation, which counts for every vote that links the document (UC-42).
        await Code(await Confirm(member, s, report), 200, "MSG253");
        var mine = Assert.Single(await VoteGroups(member, s)).GetProperty("documents").EnumerateArray().ToArray();
        Assert.Equal(JsonValueKind.String, mine[0].GetProperty("readConfirmedAt").ValueKind);
        Assert.Equal(JsonValueKind.Null, mine[1].GetProperty("readConfirmedAt").ValueKind);
        Assert.All((await VoteGroups(secretary, s)).SelectMany(v => v.GetProperty("documents").EnumerateArray()),
            d => Assert.Equal(JsonValueKind.Null, d.GetProperty("readConfirmedAt").ValueKind));

        // A vote's document no item links is listed under its vote only (UC-36b, UC-36d, option B); a document removed from
        // the meeting is gone (BR-074–BR-076).
        Assert.Empty((await List(member, s)).GetProperty("general").EnumerateArray());
        await Code(await secretary.DeleteAsync($"{s.Url}/documents/{annex}"), 200, "MSG167");
        Assert.Equal([report], Assert.Single(await VoteGroups(member, s)).GetProperty("documents").EnumerateArray()
            .Select(d => d.GetProperty("id").GetGuid()));

        // A closed vote takes no more confirmations; the one given stays.
        await Code(await chair.PostAsync($"{s.Url}/votes/{opened}/close", null), 200, "MSG229");
        var closed = Assert.Single(await VoteGroups(member, s));
        Assert.False(closed.GetProperty("canConfirmRead").GetBoolean());
        Assert.Equal(JsonValueKind.String, closed.GetProperty("documents")[0].GetProperty("readConfirmedAt").ValueKind);
    }

    [Fact]
    public async Task Not_read_is_asked_only_of_a_voter_of_an_open_vote_while_the_meeting_is_in_progress()
    {
        var s = await f.Seed(MeetingStatus.InProgress); var invitation = await Guest(f, s);
        using var chair = f.Client(s.Chair); using var secretary = f.Client(s.Secretary); using var member = f.Client(s.Member);
        using var guest = f.Guest(s.MeetingId, invitation.Id);
        var document = await Document(s);
        var vote = await Draft(secretary, s, Body(roles: ["Member", "Guest"]));
        await Attach(secretary, s, vote, document);
        await Code(await chair.PostAsync($"{s.Url}/votes/{vote}/open", null), 200, "MSG217");

        // A guest on the voter list is asked through its invitation; the Chair, not on it, is not asked at all.
        Assert.True(Assert.Single(await VoteGroups(guest, s)).GetProperty("canConfirmRead").GetBoolean());
        Assert.True(Assert.Single(await VoteGroups(member, s)).GetProperty("canConfirmRead").GetBoolean());
        Assert.False(Assert.Single(await VoteGroups(chair, s)).GetProperty("canConfirmRead").GetBoolean());

        // UC-42 takes a confirmation only while the meeting is InProgress, even with the vote still Open.
        await using (var db = f.Db())
            await db.Meetings.Where(m => m.Id == s.MeetingId)
                .ExecuteUpdateAsync(u => u.SetProperty(m => m.Status, MeetingStatus.Ended));
        var ended = Assert.Single(await VoteGroups(member, s));
        Assert.Equal("Open", ended.GetProperty("status").GetString());
        Assert.False(ended.GetProperty("canConfirmRead").GetBoolean());
    }

    [Fact]
    public async Task A_malformed_body_gets_its_parse_error_before_any_business_answer()
    {
        var s = await f.Seed(MeetingStatus.InProgress);
        using var chair = f.Client(s.Chair); using var secretary = f.Client(s.Secretary); using var member = f.Client(s.Member);
        var document = await Document(s);
        var vote = await Draft(secretary, s, Body(roles: ["Chair", "Member"]));
        await Attach(secretary, s, vote, document);
        await Code(await chair.PostAsync($"{s.Url}/votes/{vote}/open", null), 200, "MSG217");
        var option = (await Options(member, s, vote))[0];
        var read = $"{s.Url}/documents/{document}/read-confirmation";
        var ballot = $"{s.Url}/votes/{vote}/ballots";
        static StringContent Plain() => new("{}", Encoding.UTF8, "text/plain");
        static StringContent Huge() => new(new string(' ', 65 * 1024) + "{}", Encoding.UTF8, "application/json");
        static StringContent Broken() => new("{", Encoding.UTF8, "application/json");

        // The document is still unread, which alone would answer 409 MSG252: the body is judged first.
        await Code(await member.PostAsync(ballot, Plain()), 415, "MSG34");
        await Code(await member.PostAsync(ballot, Huge()), 413, "MSG87");
        await Code(await member.PostAsync(ballot, Broken()), 400, "MSG222");

        // The Secretary is not on the voter list (409 MSG224), yet still gets the parse error.
        await Code(await secretary.PostAsync(read, Plain()), 415, "MSG34");
        await Code(await secretary.PostAsync(ballot, Broken()), 400, "MSG222");

        // Already confirmed would answer 200: a malformed body never reads as a success.
        await Code(await Confirm(member, s, document), 200, "MSG253");
        await Code(await member.PostAsync(read, Plain()), 415, "MSG34");
        await Code(await member.PostAsync(read, Huge()), 413, "MSG87");
        await Code(await member.PostAsync(read, Broken()), 400, "MSG254");

        // Already voted would answer 409 MSG226.
        await Code(await Ballot(member, s, vote, option), 200, "MSG227");
        await Code(await member.PostAsync(ballot, Plain()), 415, "MSG34");
        await Code(await member.PostAsync(ballot, Broken()), 400, "MSG222");
        await Code(await Ballot(member, s, vote, option), 409, "MSG226");
    }
}
