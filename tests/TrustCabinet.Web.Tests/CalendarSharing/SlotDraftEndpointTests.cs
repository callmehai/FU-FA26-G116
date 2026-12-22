using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TrustCabinet.Domain.CalendarSharing;
using TrustCabinet.Domain.Entities;
using TrustCabinet.Domain.Enums;
using static TrustCabinet.Web.Tests.CalendarSharing.CalendarSharingFixture;

namespace TrustCabinet.Web.Tests.CalendarSharing;

/// <summary>
/// UC-81b — POST /api/calendar/slots/draft: the slot is rechecked against the same shared data as the search (BR-148), a
/// Secret meeting never blocks it, and the meeting is created in Draft through UC-13 with the roles the page chose, or,
/// without them, the first invitee as Chair, the rest as Members and the finder as Secretary (UC-81b).
/// </summary>
public sealed class SlotDraftEndpointTests(CalendarSharingFixture f) : IClassFixture<CalendarSharingFixture>
{
    private static readonly DateOnly Monday = new(2026, 11, 9);

    private static DateTimeOffset At(DateOnly day, int hour, int minute = 0) => VietnamTime.At(day, new TimeOnly(hour, minute));

    private static string Iso(DateTimeOffset instant) => VietnamTime.ToLocal(instant).ToString("yyyy-MM-ddTHH:mm:sszzz");

    private async Task Meeting(Guid creator, Guid person, DateOnly day, (int H, int M) from, (int H, int M) to,
        Sensitivity sensitivity = Sensitivity.Normal)
    {
        await using var db = f.Db();
        var meeting = new Meeting
        {
            Title = "Họp khác", Location = "Phòng 302", CreatedById = creator, Status = MeetingStatus.Published,
            Sensitivity = sensitivity, Mode = MeetingMode.InPerson, PlannedStartTime = At(day, from.H, from.M).ToUniversalTime(),
            PlannedEndTime = At(day, to.H, to.M).ToUniversalTime(),
        };
        db.Meetings.Add(meeting);
        db.MeetingParticipants.Add(new MeetingParticipant { MeetingId = meeting.Id, UserId = person, Role = MeetingRole.Member });
        await db.SaveChangesAsync();
    }

    private static object Draft(Guid[] userIds, int hour = 9, Guid[]? accepted = null, bool includeMe = false,
        string? title = "Họp triển khai quý IV", DateOnly? day = null, int buffer = 30, string? onlineLink = null)
        => new
        {
            title, plannedStartTime = Iso(At(day ?? Monday, hour)), plannedEndTime = Iso(At(day ?? Monday, hour + 1)),
            mode = "InPerson", location = "Phòng 301", onlineLink, sensitivity = "Normal", description = "",
            userIds, includeMe, bufferMinutes = buffer, acceptedBusyUserIds = accepted ?? [],
        };

    private async Task<int> MeetingsCreatedBy(Guid userId)
    {
        await using var db = f.Db();
        return await db.Meetings.CountAsync(m => m.CreatedById == userId);
    }

    [Fact]
    public async Task A_free_slot_becomes_a_Draft_with_the_default_roles()
    {
        var p = await f.Seed();
        await f.AddShare(p.Owner, p.Organizer);
        using var organizer = f.Client(p.Organizer);

        var response = await organizer.PostAsJsonAsync("/api/calendar/slots/draft", Draft([p.Owner, p.Owner2, p.Organizer2]));
        var body = await AssertCode(response, 201, "MSG29");
        var meeting = body.GetProperty("meeting");
        var id = meeting.GetProperty("id").GetGuid();
        Assert.Equal($"/api/meetings/{id}", response.Headers.Location?.ToString());
        Assert.Equal("Draft", meeting.GetProperty("status").GetString());
        Assert.Equal(At(Monday, 9), meeting.GetProperty("plannedStartTime").GetDateTimeOffset());

        await using var db = f.Db();
        var roster = await db.MeetingParticipants.AsNoTracking().Where(x => x.MeetingId == id)
            .ToDictionaryAsync(x => x.UserId, x => x.Role);
        Assert.Equal(4, roster.Count);
        Assert.Equal(MeetingRole.Chair, roster[p.Owner]);
        Assert.Equal(MeetingRole.Member, roster[p.Owner2]);
        Assert.Equal(MeetingRole.Member, roster[p.Organizer2]);
        Assert.Equal(MeetingRole.Secretary, roster[p.Organizer]);
        Assert.Equal(p.Organizer, (await db.Meetings.AsNoTracking().SingleAsync(m => m.Id == id)).CreatedById);
    }

    [Fact]
    public async Task The_roles_chosen_on_the_page_are_kept_with_one_Chair_and_any_number_of_Secretaries()
    {
        // Hải 29/11/2026: the arrows only picked who chairs, and the finder was always the one Secretary.
        var p = await f.Seed();
        await f.AddShare(p.Owner, p.Organizer);
        using var organizer = f.Client(p.Organizer);
        var draft = new
        {
            title = "Họp triển khai quý IV", plannedStartTime = Iso(At(Monday, 9)), plannedEndTime = Iso(At(Monday, 10)),
            mode = "InPerson", location = "Phòng 301", sensitivity = "Normal", description = "",
            userIds = new[] { p.Owner, p.Owner2, p.Organizer2 }, includeMe = false, bufferMinutes = 30,
            acceptedBusyUserIds = Array.Empty<Guid>(),
            roles = new Dictionary<Guid, string>
            {
                [p.Owner] = "Secretary", [p.Owner2] = "Chair", [p.Organizer2] = "Secretary", [p.Organizer] = "Member",
            },
        };

        var body = await AssertCode(await organizer.PostAsJsonAsync("/api/calendar/slots/draft", draft), 201, "MSG29");
        var id = body.GetProperty("meeting").GetProperty("id").GetGuid();

        await using var db = f.Db();
        var roster = await db.MeetingParticipants.AsNoTracking().Where(x => x.MeetingId == id)
            .ToDictionaryAsync(x => x.UserId, x => x.Role);
        Assert.Equal(MeetingRole.Secretary, roster[p.Owner]);
        Assert.Equal(MeetingRole.Chair, roster[p.Owner2]);
        Assert.Equal(MeetingRole.Secretary, roster[p.Organizer2]);
        Assert.Equal(MeetingRole.Member, roster[p.Organizer]);
    }

    [Theory]
    [InlineData("none")]
    [InlineData("two")]
    [InlineData("stranger")]
    [InlineData("unknown")]
    public async Task Roles_without_exactly_one_Chair_or_outside_the_roster_answer_MSG277(string wrong)
    {
        var p = await f.Seed();
        using var organizer = f.Client(p.Organizer);
        var roles = wrong switch
        {
            "none" => new Dictionary<Guid, string> { [p.Owner] = "Member", [p.Organizer] = "Secretary" },
            "two" => new Dictionary<Guid, string> { [p.Owner] = "Chair", [p.Organizer] = "Chair" },
            "stranger" => new Dictionary<Guid, string> { [p.Owner] = "Chair", [Guid.NewGuid()] = "Member" },
            _ => new Dictionary<Guid, string> { [p.Owner] = "Chair", [p.Organizer] = "Guest" },
        };
        var draft = new
        {
            title = "Họp", plannedStartTime = Iso(At(Monday, 9)), plannedEndTime = Iso(At(Monday, 10)), mode = "InPerson",
            location = "", sensitivity = "Normal", description = "", userIds = new[] { p.Owner }, includeMe = false,
            bufferMinutes = 30, acceptedBusyUserIds = Array.Empty<Guid>(), roles,
        };
        var before = await MeetingsCreatedBy(p.Organizer);

        var body = await AssertCode(await organizer.PostAsJsonAsync("/api/calendar/slots/draft", draft), 400, "MSG277");

        Assert.Equal(MeetingSlotRules.RolesError, body.GetProperty("errors").GetProperty("roles").GetString());
        Assert.Equal(before, await MeetingsCreatedBy(p.Organizer));
    }

    [Fact]
    public async Task Someone_who_became_busy_makes_the_slot_taken()
    {
        var p = await f.Seed();
        await f.AddShare(p.Owner, p.Organizer);
        await f.AddShare(p.Owner2, p.Organizer);
        await Meeting(p.Admin, p.Owner2, Monday, (9, 30), (10, 0));
        using var organizer = f.Client(p.Organizer);

        await AssertCode(await organizer.PostAsJsonAsync("/api/calendar/slots/draft", Draft([p.Owner, p.Owner2])), 409, "MSG446");
        Assert.Equal(0, await MeetingsCreatedBy(p.Organizer));

        // The buffer counts too: a meeting ending 08:45 is within 30 minutes of 09:00.
        var q = await f.Seed();
        await f.AddShare(q.Owner, q.Organizer);
        await Meeting(q.Admin, q.Owner, Monday, (8, 0), (8, 45));
        using var organizer2 = f.Client(q.Organizer);
        await AssertCode(await organizer2.PostAsJsonAsync("/api/calendar/slots/draft", Draft([q.Owner])), 409, "MSG446");
        await AssertCode(await organizer2.PostAsJsonAsync("/api/calendar/slots/draft", Draft([q.Owner], buffer: 0)), 201, "MSG29");
    }

    [Fact]
    public async Task A_most_free_slot_is_kept_when_those_busy_then_are_still_the_only_ones()
    {
        var p = await f.Seed();
        await f.AddShare(p.Owner, p.Organizer);
        await f.AddShare(p.Owner2, p.Organizer, start: Monday.AddDays(1), end: Monday.AddDays(5));
        await Meeting(p.Admin, p.Owner, Monday, (9, 0), (10, 0));
        using var organizer = f.Client(p.Organizer);

        // Owner is busy and Owner2's Monday is unknown — both were shown so when the slot was found (UC-81a AF-1).
        await AssertCode(await organizer.PostAsJsonAsync("/api/calendar/slots/draft",
            Draft([p.Owner, p.Owner2], accepted: [p.Owner, p.Owner2])), 201, "MSG29");
        // Without saying so, the same slot is taken.
        await AssertCode(await organizer.PostAsJsonAsync("/api/calendar/slots/draft",
            Draft([p.Owner, p.Owner2], accepted: [p.Owner])), 409, "MSG446");
    }

    [Fact]
    public async Task A_Secret_meeting_never_blocks_a_draft()
    {
        var p = await f.Seed();
        await f.AddShare(p.Owner, p.Organizer, level: CalendarShareLevel.Level2);
        await Meeting(p.Admin, p.Owner, Monday, (9, 0), (10, 0), Sensitivity.Secret);
        using var organizer = f.Client(p.Organizer);
        // BR-148: the recheck reads only shared data, so it answers exactly as if nothing were there.
        await AssertCode(await organizer.PostAsJsonAsync("/api/calendar/slots/draft", Draft([p.Owner])), 201, "MSG29");
    }

    [Fact]
    public async Task A_meeting_above_the_shared_level_never_blocks_a_draft()
    {
        var p = await f.Seed();
        await f.AddShare(p.Owner, p.Organizer, level: CalendarShareLevel.Level1);
        await Meeting(p.Admin, p.Owner, Monday, (9, 0), (10, 0), Sensitivity.Internal);
        using var organizer = f.Client(p.Organizer);
        // BR-144, BR-145: at Level 1 an Internal meeting is free for the finder, at the search and at the recheck alike.
        await AssertCode(await organizer.PostAsJsonAsync("/api/calendar/slots/draft", Draft([p.Owner])), 201, "MSG29");
    }

    [Fact]
    public async Task People_without_a_share_are_not_rechecked()
    {
        var p = await f.Seed();
        await Meeting(p.Admin, p.Owner, Monday, (9, 0), (10, 0));
        // Owner shares only with someone else: the finder knows nothing about Owner's hours.
        await f.AddShare(p.Owner2, p.Organizer2);
        await f.AddShare(p.Owner, p.Organizer2, level: CalendarShareLevel.Level2);
        using var organizer = f.Client(p.Organizer);
        await AssertCode(await organizer.PostAsJsonAsync("/api/calendar/slots/draft", Draft([p.Owner])), 201, "MSG29");
    }

    [Fact]
    public async Task The_finders_own_calendar_is_rechecked_only_when_ticked()
    {
        var p = await f.Seed();
        await Meeting(p.Admin, p.Organizer, Monday, (9, 0), (10, 0), Sensitivity.Secret);
        using var organizer = f.Client(p.Organizer);
        await AssertCode(await organizer.PostAsJsonAsync("/api/calendar/slots/draft",
            Draft([p.Owner], includeMe: true)), 409, "MSG446");
        await AssertCode(await organizer.PostAsJsonAsync("/api/calendar/slots/draft",
            Draft([p.Owner], includeMe: true, accepted: [p.Organizer])), 201, "MSG29");
    }

    [Fact]
    public async Task Only_a_Meeting_Organizer_may_create_a_draft_from_a_slot()
    {
        var p = await f.Seed();
        using var member = f.Client(p.Owner);
        await AssertCode(await member.PostAsJsonAsync("/api/calendar/slots/draft", Draft([p.Owner2])), 403, "MSG448");
        Assert.Equal(0, await MeetingsCreatedBy(p.Owner));
    }

    [Fact]
    public async Task An_invalid_invitee_list_answers_MSG277()
    {
        var p = await f.Seed();
        using var organizer = f.Client(p.Organizer);
        foreach (var userIds in new[]
                 {
                     Array.Empty<Guid>(),
                     [.. Enumerable.Range(0, 11).Select(_ => Guid.NewGuid())],
                     [p.Owner, p.Owner],
                     [p.Organizer],
                 })
        {
            var body = await AssertCode(await organizer.PostAsJsonAsync("/api/calendar/slots/draft", Draft(userIds)), 400, "MSG277");
            Assert.True(body.GetProperty("errors").TryGetProperty("userIds", out _));
        }

        // A deactivated account is refused by UC-13's own roster check, named after the invitee the page sent.
        var locked = await AssertCode(await organizer.PostAsJsonAsync("/api/calendar/slots/draft",
            Draft([p.Owner, p.Locked])), 400, "MSG277");
        var errors = locked.GetProperty("errors");
        Assert.Equal(MeetingSlotRules.UserUnavailableError, errors.GetProperty("userIds[1]").GetString());
        Assert.DoesNotContain(errors.EnumerateObject(), e => e.Name.StartsWith("participants", StringComparison.Ordinal));
        Assert.Equal(0, await MeetingsCreatedBy(p.Organizer));
    }

    [Fact]
    public async Task Invalid_meeting_values_answer_MSG31()
    {
        var p = await f.Seed();
        using var organizer = f.Client(p.Organizer);

        var noTitle = await AssertCode(await organizer.PostAsJsonAsync("/api/calendar/slots/draft",
            Draft([p.Owner], title: "")), 400, "MSG31");
        Assert.True(noTitle.GetProperty("errors").TryGetProperty("title", out _));

        // The slot's start has passed since the search (UC-13 EX-1).
        var past = await AssertCode(await organizer.PostAsJsonAsync("/api/calendar/slots/draft",
            Draft([p.Owner], hour: 8, day: Today)), 400, "MSG31");
        Assert.True(past.GetProperty("errors").TryGetProperty("plannedStartTime", out _));

        var stranger = await AssertCode(await organizer.PostAsJsonAsync("/api/calendar/slots/draft",
            Draft([p.Owner], accepted: [Guid.NewGuid()])), 400, "MSG31");
        Assert.Equal(MeetingSlotRules.AcceptedBusyError, stranger.GetProperty("errors").GetProperty("acceptedBusyUserIds").GetString());

        var badTime = await AssertCode(await organizer.PostAsJsonAsync("/api/calendar/slots/draft", new
        {
            title = "Họp", plannedStartTime = "2026-11-09 09:00", plannedEndTime = Iso(At(Monday, 10)), userIds = new[] { p.Owner },
        }), 400, "MSG31");
        Assert.True(badTime.GetProperty("errors").TryGetProperty("plannedStartTime", out _));

        var badBuffer = await AssertCode(await organizer.PostAsJsonAsync("/api/calendar/slots/draft",
            Draft([p.Owner], buffer: 7)), 400, "MSG31");
        Assert.True(badBuffer.GetProperty("errors").TryGetProperty("bufferMinutes", out _));

        // The draft goes through the same UC-13 rules: an online link is http or https only.
        var script = await AssertCode(await organizer.PostAsJsonAsync("/api/calendar/slots/draft",
            Draft([p.Owner], onlineLink: "javascript:alert(1)")), 400, "MSG31");
        Assert.Equal("Link họp trực tuyến phải là địa chỉ http hoặc https.",
            script.GetProperty("errors").GetProperty("onlineLink").GetString());
        Assert.Equal(0, await MeetingsCreatedBy(p.Organizer));
    }

    [Fact]
    public async Task Times_at_either_end_of_the_calendar_or_too_long_are_refused_not_crashed_on()
    {
        var p = await f.Seed();
        using var organizer = f.Client(p.Organizer);
        object Body(string start, string end) => new
        {
            title = "Họp", plannedStartTime = start, plannedEndTime = end, userIds = new[] { p.Owner }, bufferMinutes = 240,
        };

        var past = await AssertCode(await organizer.PostAsJsonAsync("/api/calendar/slots/draft",
            Body("0001-01-01T00:00:00Z", "0001-01-01T01:00:00Z")), 400, "MSG31");
        Assert.Equal(MeetingSlotRules.SlotPastError, past.GetProperty("errors").GetProperty("plannedStartTime").GetString());

        var far = await AssertCode(await organizer.PostAsJsonAsync("/api/calendar/slots/draft",
            Body("9999-12-31T20:00:00Z", "9999-12-31T21:00:00Z")), 400, "MSG31");
        Assert.Equal(MeetingSlotRules.SlotTooFarError, far.GetProperty("errors").GetProperty("plannedStartTime").GetString());

        var tooLong = await AssertCode(await organizer.PostAsJsonAsync("/api/calendar/slots/draft",
            Body(Iso(At(Monday, 8)), "9999-12-31T21:00:00Z")), 400, "MSG31");
        Assert.Equal(MeetingSlotRules.SlotEndError, tooLong.GetProperty("errors").GetProperty("plannedEndTime").GetString());
        Assert.Equal(0, await MeetingsCreatedBy(p.Organizer));
    }

    [Fact]
    public async Task The_recheck_answers_the_same_whatever_lies_outside_the_share()
    {
        // A 4-hour gap around a Monday 00:00 slot reaches into Sunday, outside the share: the answer must not tell
        // whether Owner has a meeting on Sunday evening (BR-144, BR-145, BR-148, review of PR #319).
        var withMeeting = await f.Seed();
        await f.AddShare(withMeeting.Owner, withMeeting.Organizer, start: Monday, end: Monday.AddDays(4));
        await Meeting(withMeeting.Admin, withMeeting.Owner, Monday.AddDays(-1), (22, 0), (23, 0));
        var without = await f.Seed();
        await f.AddShare(without.Owner, without.Organizer, start: Monday, end: Monday.AddDays(4));

        foreach (var p in new[] { withMeeting, without })
        {
            using var organizer = f.Client(p.Organizer);
            await AssertCode(await organizer.PostAsJsonAsync("/api/calendar/slots/draft",
                Draft([p.Owner], hour: 0, buffer: 240)), 409, "MSG446");
            await AssertCode(await organizer.PostAsJsonAsync("/api/calendar/slots/draft",
                Draft([p.Owner], hour: 0, buffer: 240, accepted: [p.Owner])), 201, "MSG29");
        }
    }

    [Fact]
    public async Task A_read_failure_answers_MSG453_and_a_save_failure_MSG35()
    {
        var p = await f.Seed();
        using var organizer = f.Client(p.Organizer);
        f.Failures.FailShareRead = true;
        try
        {
            await AssertCode(await organizer.PostAsJsonAsync("/api/calendar/slots/draft", Draft([p.Owner])), 500, "MSG453");
        }
        finally
        {
            f.Failures.FailShareRead = false;
        }

        f.Failures.FailSave = true;
        try
        {
            await AssertCode(await organizer.PostAsJsonAsync("/api/calendar/slots/draft", Draft([p.Owner])), 500, "MSG35");
        }
        finally
        {
            f.Failures.FailSave = false;
        }

        Assert.Equal(0, await MeetingsCreatedBy(p.Organizer));
    }

    [Theory]
    [InlineData("/api/calendar/slots", "MSG444")]
    [InlineData("/api/calendar/slots/draft", "MSG31")]
    public async Task Both_routes_read_json_only_and_at_most_64_KiB(string url, string malformedCode)
    {
        var p = await f.Seed();
        using var organizer = f.Client(p.Organizer);

        using var oversized = new ByteArrayContent(new byte[64 * 1024 + 1]);
        oversized.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/json");
        await AssertCode(await organizer.PostAsync(url, oversized), 413, "MSG87");

        using var text = new StringContent("{}", System.Text.Encoding.UTF8, "text/plain");
        await AssertCode(await organizer.PostAsync(url, text), 415, "MSG34");

        using var broken = new StringContent("{ \"title\": ", System.Text.Encoding.UTF8, "application/json");
        await AssertCode(await organizer.PostAsync(url, broken), 400, malformedCode);

        Assert.Equal(0, await MeetingsCreatedBy(p.Organizer));
    }
}
