using Microsoft.Extensions.Logging;
using TrustCabinet.Application.Abstractions;
using TrustCabinet.Application.Meetings;
using TrustCabinet.Domain.CalendarSharing;
using TrustCabinet.Domain.Entities;
using TrustCabinet.Domain.Enums;
using TrustCabinet.Domain.Meetings;

namespace TrustCabinet.Application.CalendarSharing;

/// <summary>
/// SCRUM-137 — UC-81a (find meeting time slots) and UC-81b (create a draft meeting from one). Only calendars shared with
/// the caller are read, each at its shared level (BR-140, BR-141, BR-144, BR-145), plus the caller's own when ticked (BR-144, BR-145).
/// Nothing about a meeting leaves this class but when it keeps someone busy (BR-140, BR-141).
/// </summary>
public sealed class MeetingSlotService(
    ICalendarShareRepository calendarShares,
    IUnitOfWork unitOfWork,
    CalendarBusyReader busy,
    IMeetingService meetings,
    TimeProvider clock,
    ILogger<MeetingSlotService> logger) : IMeetingSlotService
{
    public async Task<SlotSearchOutcome> FindAsync(Guid actorId, SlotSearchInput input, CancellationToken ct = default)
    {
        try
        {
            return await unitOfWork.ExecuteAsync<SlotSearchOutcome>(async token =>
            {
                if (!await calendarShares.IsOrganizerAsync(actorId, token)) return new(MeetingSlotFailure.NotOrganizer);

                var now = clock.GetUtcNow();
                var today = VietnamTime.Today(now);
                if (!MeetingSlotRules.TryValidate(input, actorId, today, out var search, out var errors))
                    return new(MeetingSlotFailure.InvalidSearch, Errors: errors);

                var lookup = await calendarShares.FindInviteesAsync([.. search!.UserIds, actorId], token);
                var unavailable = new Dictionary<string, string>(StringComparer.Ordinal);
                for (var i = 0; i < search.UserIds.Count; i++)
                    if (!lookup.TryGetValue(search.UserIds[i], out var invitee) || !invitee.IsActive)
                        unavailable[$"userIds[{i}]"] = MeetingSlotRules.UserUnavailableError;
                if (unavailable.Count > 0) return new(MeetingSlotFailure.InvalidSearch, Errors: unavailable);

                var buffer = TimeSpan.FromMinutes(search.BufferMinutes);
                var from = VietnamTime.At(search.FromDate, search.WorkStart) - buffer;
                var to = VietnamTime.At(search.ToDate, search.WorkEnd) + buffer;
                var (shares, persons) = await CountedPeopleAsync(actorId, search.UserIds, search.IncludeMe, today, from, to, token);

                var finding = MeetingSlotFinder.Find(search, now, persons);
                return new(MeetingSlotFailure.None, Result(search, finding, lookup, shares, actorId));
            }, TransactionMode.None, ct);
        }
        catch (PersistenceException error)
        {
            logger.LogError(error.InnerException ?? error, "Could not search meeting time slots for {UserId}", actorId);
            return new(MeetingSlotFailure.ReadFailed);
        }
    }

    public async Task<SlotDraftOutcome> CreateDraftAsync(Guid actorId, SlotDraftInput input, CancellationToken ct = default)
    {
        Guid[] userIds = [];
        IReadOnlyList<(Guid UserId, MeetingRole Role)> roster = [];
        try
        {
            var refused = await unitOfWork.ExecuteAsync<SlotDraftOutcome?>(async token =>
            {
                if (!await calendarShares.IsOrganizerAsync(actorId, token)) return new(MeetingSlotFailure.NotOrganizer);

                userIds = [.. input.UserIds ?? []];
                if (!MeetingSlotRules.ValidInvitees(userIds, actorId))
                    return new(MeetingSlotFailure.InvalidInvitees,
                        Errors: new Dictionary<string, string> { ["userIds"] = MeetingSlotRules.UserIdsError });
                if (MeetingSlotRules.Roster(userIds, actorId, input.Roles) is not { } chosen)
                    return new(MeetingSlotFailure.InvalidInvitees,
                        Errors: new Dictionary<string, string> { ["roles"] = MeetingSlotRules.RolesError });
                roster = chosen;

                var slotErrors = new Dictionary<string, string>(StringComparer.Ordinal);
                var startOk = MeetingSlotRules.TryParseTimestamp(input.PlannedStartTime, out var start);
                var endOk = MeetingSlotRules.TryParseTimestamp(input.PlannedEndTime, out var end);
                var now = clock.GetUtcNow();
                if (!startOk) slotErrors["plannedStartTime"] = MeetingSlotRules.SlotTimeError;
                if (!endOk) slotErrors["plannedEndTime"] = MeetingSlotRules.SlotTimeError;
                if (startOk && endOk) MeetingSlotRules.CheckSlotTimes(start, end, now, slotErrors);
                var bufferMinutes = input.BufferMinutes ?? MeetingSlotRules.DefaultBuffer;
                if (!MeetingSlotRules.ValidBuffer(bufferMinutes)) slotErrors["bufferMinutes"] = MeetingSlotRules.BufferError;
                var includeMe = input.IncludeMe ?? false;
                var accepted = input.AcceptedBusyUserIds ?? [];
                if (accepted.Any(id => !userIds.Contains(id) && id != actorId))
                    slotErrors["acceptedBusyUserIds"] = MeetingSlotRules.AcceptedBusyError;
                if (slotErrors.Count > 0) return new(MeetingSlotFailure.InvalidSlot, Errors: slotErrors);

                // BR-148: recheck against the same shared data as the search — never against undisclosed meetings — and
                // refuse only when someone free then is busy or unknown now.
                var buffer = TimeSpan.FromMinutes(bufferMinutes);
                var today = VietnamTime.Today(now);
                var (_, persons) = await CountedPeopleAsync(actorId, userIds, includeMe, today, start - buffer, end + buffer, token);
                var (nowBusy, nowUnknown) = MeetingSlotFinder.Check(start, end, bufferMinutes, persons);
                if (nowBusy.Concat(nowUnknown).Any(id => !accepted.Contains(id))) return new(MeetingSlotFailure.SlotTaken);
                return null;
            }, TransactionMode.None, ct);
            if (refused is not null) return refused;
        }
        catch (PersistenceException error)
        {
            logger.LogError(error.InnerException ?? error, "Could not recheck a meeting time slot for {UserId}", actorId);
            return new(MeetingSlotFailure.ReadFailed);
        }

        // UC-81b: each person in the role chosen (MeetingSlotRules.Roster), the invitees first in the order sent, then the
        // finder. UC-13 steps 5–6 check the values (MSG31), the roster (MSG277) and save the Draft (MSG35).
        var seeds = roster.Select(r => new ParticipantSeed(r.UserId, r.Role.ToString())).ToList();
        var meeting = new MeetingInput(input.Title, input.PlannedStartTime, input.PlannedEndTime, input.Mode, input.Location,
            input.OnlineLink, input.Sensitivity, input.Description);
        var created = await meetings.CreateAsync(meeting, actorId, seeds, ct);
        return new(MeetingSlotFailure.None, created.Outcome == MeetingOutcome.InvalidParticipants
            ? created with { Errors = InviteeErrors(created.Errors, userIds.Length) }
            : created);
    }

    /// <summary>
    /// UC-13 names roster errors after the roster this service built (<c>participants[i].userId</c>); the caller sent
    /// <c>userIds</c>, and the roster lists them first, in the same order, then the finder. Rename the keys so the page can
    /// highlight the person it sent.
    /// </summary>
    private static Dictionary<string, string>? InviteeErrors(IReadOnlyDictionary<string, string>? errors, int inviteeCount)
    {
        if (errors is null) return null;
        var renamed = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (key, message) in errors)
        {
            var match = System.Text.RegularExpressions.Regex.Match(key, @"\Aparticipants\[(\d+)\]\.");
            var target = match.Success && int.TryParse(match.Groups[1].ValueSpan, out var index) && index < inviteeCount
                ? $"userIds[{index}]"
                : "userIds";
            renamed.TryAdd(target, message);
        }

        return renamed;
    }

    /// <summary>
    /// The people whose calendars count (§2.2 of the plan): each invitee with an Effective share to the caller, not past its
    /// end date and with an active owner (BR-142, BR-143), and the caller when ticked (BR-144, BR-145). The
    /// finder comes first, then the invitees in the order sent.
    /// </summary>
    private async Task<(Dictionary<Guid, CalendarShare> Shares, IReadOnlyList<SlotPerson> Persons)> CountedPeopleAsync(
        Guid actorId, IReadOnlyList<Guid> userIds, bool includeMe, DateOnly today, DateTimeOffset from, DateTimeOffset to,
        CancellationToken ct)
    {
        var rows = await calendarShares.FindEffectiveFromAsync(actorId, userIds.ToArray(), today, ct);
        var shares = rows.GroupBy(s => s.OwnerId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(s => s.CreatedAt).ThenByDescending(s => s.Id).First());

        var levels = shares.ToDictionary(pair => pair.Key, pair => (CalendarShareLevel?)pair.Value.Level);
        if (includeMe) levels[actorId] = null;
        var intervals = await busy.ReadAsync(levels, from, to, ct);

        var persons = new List<SlotPerson>();
        if (includeMe) persons.Add(new SlotPerson(actorId, null, intervals[actorId]));
        persons.AddRange(userIds.Where(shares.ContainsKey).Select(id =>
            new SlotPerson(id, new KnownDays(shares[id].StartDate, shares[id].EndDate), intervals[id])));
        return (shares, persons);
    }

    private static SlotSearchResult Result(SlotSearch search, SlotFinding finding, IReadOnlyDictionary<Guid, Invitee> lookup,
        IReadOnlyDictionary<Guid, CalendarShare> shares, Guid actorId)
    {
        var people = new List<SlotPersonView>();
        if (search.IncludeMe && lookup.TryGetValue(actorId, out var me))
            people.Add(new SlotPersonView(me.Id, me.FullName, me.Email, SlotPersonStatus.Own, null, null, null));
        foreach (var id in search.UserIds)
        {
            var person = lookup[id];
            people.Add(shares.TryGetValue(id, out var share)
                ? new SlotPersonView(id, person.FullName, person.Email, SlotPersonStatus.Shared, share.Level.ToString(),
                    share.StartDate, share.EndDate)
                : new SlotPersonView(id, person.FullName, person.Email, SlotPersonStatus.NotShared, null, null, null));
        }

        var days = finding.Slots.GroupBy(s => s.Date)
            .Select(day => new SlotDayView(day.Key, [.. day.Select(s => new SlotView(
                VietnamTime.ToLocal(s.Start), VietnamTime.ToLocal(s.End), s.FreeCount, s.CountedCount, s.BusyUserIds,
                s.UnknownUserIds))]))
            .ToList();
        return new SlotSearchResult(finding.Kind, finding.Truncated, people, days);
    }
}
