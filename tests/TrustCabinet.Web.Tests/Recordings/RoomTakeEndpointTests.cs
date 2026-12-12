using System.Buffers.Binary;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TrustCabinet.Application.Recordings;
using TrustCabinet.Application.Summaries;
using TrustCabinet.Application.Transcription;
using TrustCabinet.Domain.Audit;
using TrustCabinet.Domain.Entities;
using TrustCabinet.Domain.Enums;
using TrustCabinet.Infrastructure.Summaries;

namespace TrustCabinet.Web.Tests.Recordings;

/// <summary>ADR-0041 — the room mic streams a take in parts; switching it off appends it to the meeting's room recording.</summary>
public sealed class RoomTakeEndpointTests(RecordingFixture fixture) : IClassFixture<RecordingFixture>
{
    private const int Part = RecordingFixture.RoomPartBytes;

    /// <summary>What the browser writes first: 16 kHz mono 16-bit PCM whose length is not known yet.</summary>
    private static byte[] Header(int sampleRate = 16_000)
    {
        var h = new byte[44];
        "RIFF"u8.CopyTo(h);
        BinaryPrimitives.WriteUInt32LittleEndian(h.AsSpan(4), uint.MaxValue);
        "WAVEfmt "u8.CopyTo(h.AsSpan(8));
        BinaryPrimitives.WriteUInt32LittleEndian(h.AsSpan(16), 16);
        BinaryPrimitives.WriteUInt16LittleEndian(h.AsSpan(20), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(h.AsSpan(22), 1);
        BinaryPrimitives.WriteUInt32LittleEndian(h.AsSpan(24), (uint)sampleRate);
        BinaryPrimitives.WriteUInt32LittleEndian(h.AsSpan(28), (uint)sampleRate * 2);
        BinaryPrimitives.WriteUInt16LittleEndian(h.AsSpan(32), 2);
        BinaryPrimitives.WriteUInt16LittleEndian(h.AsSpan(34), 16);
        "data"u8.CopyTo(h.AsSpan(36));
        BinaryPrimitives.WriteUInt32LittleEndian(h.AsSpan(40), uint.MaxValue - 36);
        return h;
    }

    /// <summary>
    /// A take of <paramref name="bytes"/> bytes, header included, filled with <paramref name="fill"/>. A take is kept in
    /// whole milliseconds (32 bytes of PCM each); tapes whose length is checked byte for byte are sized to match.
    /// </summary>
    private static byte[] Tape(int bytes, byte fill)
    {
        var tape = Enumerable.Repeat(fill, bytes).ToArray();
        Header().CopyTo(tape, 0);
        return tape;
    }

    private static async Task<JsonElement> AssertCode(HttpResponseMessage response, int status, string code)
    {
        var raw = await response.Content.ReadAsStringAsync();
        Assert.True((int)response.StatusCode == status, $"Expected {status}, got {(int)response.StatusCode}: {raw}");
        var json = JsonDocument.Parse(raw).RootElement.Clone();
        Assert.Equal(code, json.GetProperty("code").GetString());
        return json;
    }

    private static string Takes(RecordingFixture.Scenario s) => $"{s.Url}/takes";

    private static Task<HttpResponseMessage> Begin(HttpClient client, RecordingFixture.Scenario s, bool consent = true)
        => client.PostAsJsonAsync(Takes(s), new { consentConfirmed = consent, consentPurpose = "Lập biên bản phiên họp" });

    private static Task<HttpResponseMessage> Put(HttpClient client, Guid take, int part, byte[] bytes, bool final = false)
    {
        var body = new ByteArrayContent(bytes);
        body.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        return client.PutAsync($"/api/recordings/{take}/parts/{part}{(final ? "?final=true" : "")}", body);
    }

    private static Task<HttpResponseMessage> Complete(HttpClient client, Guid take)
        => client.PostAsync($"/api/recordings/{take}/complete", null);

    private static async Task<Guid> Open(HttpClient client, RecordingFixture.Scenario s, bool consent = true)
    {
        var opened = await Begin(client, s, consent);
        Assert.Equal(HttpStatusCode.Created, opened.StatusCode);
        var body = await opened.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(Part, body.GetProperty("partSize").GetInt32());
        return body.GetProperty("recordingId").GetGuid();
    }

    /// <summary>Streams the tape as the browser does: full parts, then a short last one, then the mic goes off.</summary>
    private async Task<JsonElement> Record(HttpClient client, Guid take, byte[] tape)
    {
        var parts = tape.Chunk(Part).ToArray();
        for (var i = 0; i < parts.Length; i++)
        {
            var final = i == parts.Length - 1 && parts[i].Length < Part;
            Assert.Equal(HttpStatusCode.NoContent, (await Put(client, take, i + 1, parts[i], final)).StatusCode);
        }
        return await AssertCode(await Complete(client, take), 200, "MSG363");
    }

    private async Task ProcessAll()
    {
        while (true)
        {
            using var scope = fixture.Host.Services.CreateScope();
            if (!await scope.ServiceProvider.GetRequiredService<ITranscriptionService>().ProcessNextAsync()) return;
        }
    }

    private async Task<byte[]> StoredBytes(Guid recordingId)
    {
        await using var db = fixture.Db();
        var path = (await db.Recordings.SingleAsync(r => r.Id == recordingId)).StoragePath;
        return TestEncryption.ReadRecording(Path.Combine(fixture.StorageRoot, path));
    }

    [Fact]
    public async Task The_first_take_streams_in_parts_and_becomes_the_meetings_room_recording()
    {
        var s = await fixture.Seed(mode: MeetingMode.InPerson);
        using var secretary = fixture.Client(s.Secretary);
        using var member = fixture.Client(s.Member);
        Assert.True((await secretary.GetFromJsonAsync<JsonElement>(s.Url)).GetProperty("canRecord").GetBoolean());
        Assert.False((await member.GetFromJsonAsync<JsonElement>(s.Url)).GetProperty("canRecord").GetBoolean());

        var take = await Open(secretary, s);
        // Everyone sees the room is being recorded; nobody hears the take before the mic goes off.
        var open = Assert.Single((await member.GetFromJsonAsync<JsonElement>(s.Url)).GetProperty("items").EnumerateArray());
        Assert.Equal("Pending", open.GetProperty("status").GetString());
        Assert.False(open.GetProperty("canClose").GetBoolean());
        Assert.False(open.GetProperty("canErase").GetBoolean());
        Assert.Equal(s.Secretary, open.GetProperty("createdById").GetGuid());
        Assert.True((await secretary.GetFromJsonAsync<JsonElement>(s.Url)).GetProperty("items")[0].GetProperty("canClose").GetBoolean());
        Assert.Equal(HttpStatusCode.NotFound, (await member.GetAsync($"/api/recordings/{take}/playback")).StatusCode);

        var tape = Tape(Part + 1004, 7);
        Assert.Equal(HttpStatusCode.NoContent, (await Put(secretary, take, 1, tape[..Part])).StatusCode);
        // A part sent again (its answer was lost) lands on the same place.
        Assert.Equal(HttpStatusCode.NoContent, (await Put(secretary, take, 1, tape[..Part])).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Put(secretary, take, 2, tape[Part..], final: true)).StatusCode);
        var saved = await AssertCode(await Complete(secretary, take), 200, "MSG363");
        Assert.Equal(take, saved.GetProperty("recordingId").GetGuid());
        Assert.False(saved.GetProperty("appended").GetBoolean());

        var item = Assert.Single((await member.GetFromJsonAsync<JsonElement>(s.Url)).GetProperty("items").EnumerateArray());
        Assert.Equal("Available", item.GetProperty("status").GetString());
        Assert.Equal("BrowserCapture", item.GetProperty("source").GetString());
        Assert.Equal("Pending", item.GetProperty("transcriptStatus").GetString());
        Assert.Equal((Part + 1004 - 44) * 1000L / 32_000, item.GetProperty("durationMs").GetInt64());
        Assert.Equal("Lập biên bản phiên họp", item.GetProperty("consentPurpose").GetString());
        var only = Assert.Single(item.GetProperty("takes").EnumerateArray());
        Assert.Equal(0, only.GetProperty("offsetMs").GetInt64());
        Assert.Equal(fixture.Clock.Now, only.GetProperty("startedAt").GetDateTimeOffset());

        // The header went out before the length was known; saving writes it in.
        var stored = await StoredBytes(take);
        Assert.Equal(tape.Length, stored.Length);
        Assert.Equal((uint)tape.Length - 8, BinaryPrimitives.ReadUInt32LittleEndian(stored.AsSpan(4)));
        Assert.Equal((uint)tape.Length - 44, BinaryPrimitives.ReadUInt32LittleEndian(stored.AsSpan(40)));
        Assert.Equal(tape[44..], stored[44..]);
        // Saved twice (the first answer lost): the same answer.
        await AssertCode(await Complete(secretary, take), 200, "MSG363");

        await using var db = fixture.Db();
        Assert.True(await db.AuditLog.AnyAsync(a => a.Action == AuditActions.RecordingTakeStarted && a.ObjectId == take && a.ActorId == s.Secretary));
        Assert.True(await db.AuditLog.AnyAsync(a => a.Action == AuditActions.RecordingTakeSaved && a.ObjectId == take && a.ActorId == s.Secretary));
    }

    [Fact]
    public async Task A_later_take_is_appended_to_the_room_recording_and_the_whole_is_transcribed_again()
    {
        var s = await fixture.Seed(mode: MeetingMode.InPerson);
        fixture.Speech.Failure = null;
        using var secretary = fixture.Client(s.Secretary);
        var first = Tape(2 * Part + 12, 1);
        var room = (await Record(secretary, await Open(secretary, s), first)).GetProperty("recordingId").GetGuid();
        await ProcessAll();
        fixture.Clock.Now = fixture.Clock.Now.AddMinutes(10);

        // The participants were told before the first take; switching the mic on again asks nothing.
        var second = Tape(Part + 460, 2);
        var take = await Open(secretary, s, consent: false);
        var saved = await Record(secretary, take, second);
        Assert.Equal(room, saved.GetProperty("recordingId").GetGuid());
        Assert.True(saved.GetProperty("appended").GetBoolean());

        var item = Assert.Single((await secretary.GetFromJsonAsync<JsonElement>(s.Url)).GetProperty("items").EnumerateArray());
        Assert.Equal(room, item.GetProperty("id").GetGuid());
        Assert.Equal("Pending", item.GetProperty("transcriptStatus").GetString());
        var takes = item.GetProperty("takes").EnumerateArray().ToArray();
        Assert.Equal(2, takes.Length);
        Assert.Equal((2 * Part + 12 - 44) * 1000L / 32_000, takes[1].GetProperty("offsetMs").GetInt64());
        Assert.Equal((Part + 460 - 44) * 1000L / 32_000, takes[1].GetProperty("durationMs").GetInt64());
        Assert.Equal(fixture.Clock.Now, takes[1].GetProperty("startedAt").GetDateTimeOffset());

        // One file: the first take, then the second without its own header.
        byte[] merged = [.. first, .. second[44..]];
        var stored = await StoredBytes(room);
        Assert.Equal(merged[44..], stored[44..]);
        Assert.Equal((uint)merged.Length - 44, BinaryPrimitives.ReadUInt32LittleEndian(stored.AsSpan(40)));
        await ProcessAll();
        Assert.Equal(stored, fixture.Speech.LastAudio);
        Assert.Equal("Completed", (await secretary.GetFromJsonAsync<JsonElement>($"/api/recordings/{room}/transcript"))
            .GetProperty("status").GetString());
        // Nothing of the take is left beside the room recording.
        await using var db = fixture.Db();
        Assert.False(await db.Recordings.AnyAsync(r => r.Id == take));
    }

    [Fact]
    public async Task The_secretary_names_a_voice_as_a_guest_of_the_meeting_and_not_as_anyone_elses()
    {
        var s = await fixture.Seed(mode: MeetingMode.InPerson);
        fixture.Speech.Failure = null;
        fixture.Speech.Result = new(249, "vi", "gipformer-1.5-68m-int8@abc123def456", "", [new(0, 3000, "SPEAKER_00", "Một câu đủ dài.")],
            [new("SPEAKER_00", 200, [])]);
        var other = await fixture.Seed(mode: MeetingMode.InPerson);
        MeetingGuestInvitation Invite(Guid meetingId, string email, string? declared = null) => new()
        {
            MeetingId = meetingId, InvitedById = s.Secretary, InvitedName = "Khách mời", Email = email,
            SelfDeclaredDisplayName = declared, CreatedAt = fixture.Clock.Now, UpdatedAt = fixture.Clock.Now,
        };
        var guest = Invite(s.MeetingId, "khach@ngoai.test", "Bà Lan (tự khai)");
        var revoked = Invite(s.MeetingId, "da-thu-hoi@ngoai.test");
        revoked.RevokedAt = fixture.Clock.Now;
        revoked.RevokedById = s.Secretary;
        var elsewhere = Invite(other.MeetingId, "noi-khac@ngoai.test");
        await using (var db = fixture.Db())
        {
            db.MeetingGuestInvitations.AddRange(guest, revoked, elsewhere);
            await db.SaveChangesAsync();
        }
        using var secretary = fixture.Client(s.Secretary);
        using var member = fixture.Client(s.Member);
        var room = (await Record(secretary, await Open(secretary, s), Tape(2 * Part + 12, 1))).GetProperty("recordingId").GetGuid();
        await ProcessAll();

        // Offered beside the meeting's people, by the name the guest gave; never to anyone but the Secretary.
        var transcript = await secretary.GetFromJsonAsync<JsonElement>($"/api/recordings/{room}/transcript");
        var offered = transcript.GetProperty("people").EnumerateArray().Single(p => p.GetProperty("id").GetGuid() == guest.Id);
        Assert.Equal("Bà Lan (tự khai)", offered.GetProperty("fullName").GetString());
        Assert.True(offered.GetProperty("guest").GetBoolean());
        Assert.DoesNotContain(transcript.GetProperty("people").EnumerateArray(), p => p.GetProperty("id").GetGuid() == revoked.Id);
        Assert.Empty((await member.GetFromJsonAsync<JsonElement>($"/api/recordings/{room}/transcript")).GetProperty("people").EnumerateArray());

        var url = $"/api/recordings/{room}/speakers/SPEAKER_00";
        foreach (var body in new object[] { new { guestId = revoked.Id }, new { guestId = elsewhere.Id }, new { userId = s.Chair, guestId = guest.Id } })
            await AssertCode(await secretary.PutAsJsonAsync(url, body), 400, "MSG317");
        var named = await AssertCode(await secretary.PutAsJsonAsync(url, new { guestId = guest.Id }), 200, "MSG316");
        Assert.Equal("Bà Lan (tự khai)", named.GetProperty("speaker").GetProperty("assignedName").GetString());

        var voice = Assert.Single((await member.GetFromJsonAsync<JsonElement>($"/api/recordings/{room}/transcript"))
            .GetProperty("speakers").EnumerateArray());
        Assert.Equal(guest.Id, voice.GetProperty("assignedGuestId").GetGuid());
        Assert.Equal(JsonValueKind.Null, voice.GetProperty("assignedUserId").ValueKind);
        Assert.Equal("Bà Lan (tự khai)", voice.GetProperty("assignedName").GetString());

        // Named as someone else: the guest's name goes.
        await AssertCode(await secretary.PutAsJsonAsync(url, new { userId = s.Chair }), 200, "MSG316");
        await using var check = fixture.Db();
        var row = await check.TranscriptSpeakers.SingleAsync(v => v.Transcript.RecordingId == room);
        Assert.Equal((s.Chair, (Guid?)null), (row.AssignedUserId!.Value, row.AssignedGuestId));
    }

    [Fact]
    public async Task A_take_appended_while_the_room_recording_is_transcribed_makes_that_run_start_over()
    {
        var s = await fixture.Seed(mode: MeetingMode.InPerson);
        fixture.Speech.Failure = null;
        using var secretary = fixture.Client(s.Secretary);
        var room = (await Record(secretary, await Open(secretary, s), Tape(Part, 1))).GetProperty("recordingId").GetGuid();
        fixture.Speech.During = async () =>
        {
            fixture.Speech.During = null;
            await Record(secretary, await Open(secretary, s, consent: false), Tape(Part, 2));
        };
        using (var scope = fixture.Host.Services.CreateScope())
            Assert.True(await scope.ServiceProvider.GetRequiredService<ITranscriptionService>().ProcessNextAsync());

        // The result of the shorter file was thrown away: the whole waits to be transcribed.
        var waiting = await secretary.GetFromJsonAsync<JsonElement>($"/api/recordings/{room}/transcript");
        Assert.Equal("Pending", waiting.GetProperty("status").GetString());
        Assert.Empty(waiting.GetProperty("segments").EnumerateArray());
        await ProcessAll();
        Assert.Equal(await StoredBytes(room), fixture.Speech.LastAudio);
    }

    [Fact]
    public async Task The_room_mic_switches_on_only_for_the_secretary_of_a_running_meeting_with_a_room()
    {
        var s = await fixture.Seed(mode: MeetingMode.InPerson);
        using (var member = fixture.Client(s.Member)) await AssertCode(await Begin(member, s), 403, "MSG295");
        using (var outsider = fixture.Client(s.Outsider)) Assert.Equal(HttpStatusCode.NotFound, (await Begin(outsider, s)).StatusCode);
        using var secretary = fixture.Client(s.Secretary);
        // Told before the first take, or nothing is recorded.
        var refused = await AssertCode(await Begin(secretary, s, consent: false), 400, "MSG291");
        Assert.True(refused.GetProperty("errors").TryGetProperty("consentConfirmed", out _));

        var online = await fixture.Seed(mode: MeetingMode.Online);
        using (var client = fixture.Client(online.Secretary)) await AssertCode(await Begin(client, online), 409, "MSG358");
        var ended = await fixture.Seed(MeetingStatus.Ended, MeetingMode.InPerson);
        using (var client = fixture.Client(ended.Secretary)) await AssertCode(await Begin(client, ended), 409, "MSG359");

        // The room has one mic: one take at a time, whichever laptop holds it.
        var take = await Open(secretary, s);
        await AssertCode(await Begin(secretary, s), 409, "MSG360");
        // It cannot be erased while it is still being recorded.
        await AssertCode(await secretary.DeleteAsync($"/api/recordings/{take}"), 409, "MSG364");
        Assert.Equal(1, await CountFiles(s.MeetingId));
    }

    [Fact]
    public async Task Parts_come_in_order_at_their_size_from_the_takes_maker_until_it_is_saved()
    {
        var s = await fixture.Seed(mode: MeetingMode.InPerson);
        using var secretary = fixture.Client(s.Secretary);
        var take = await Open(secretary, s);
        var tape = Tape(3 * Part, 3);

        var noise = Enumerable.Repeat((byte)9, Part).ToArray();
        await AssertCode(await Put(secretary, take, 1, noise), 400, "MSG361");
        var wrongRate = Tape(Part, 3);
        Header(44_100).CopyTo(wrongRate, 0);
        await AssertCode(await Put(secretary, take, 1, wrongRate), 400, "MSG361");
        await AssertCode(await Put(secretary, take, 1, tape[..(Part - 2)]), 400, "MSG361");
        await AssertCode(await Put(secretary, take, 0, tape[..Part]), 400, "MSG361");
        // A gap would be silence nobody recorded.
        await AssertCode(await Put(secretary, take, 2, tape[Part..(2 * Part)]), 400, "MSG361");

        using (var chair = fixture.Client(s.Chair))
        {
            Assert.Equal(HttpStatusCode.NotFound, (await Put(chair, take, 1, tape[..Part])).StatusCode);
            // Only its maker or a Secretary switches it off.
            await AssertCode(await Complete(chair, take), 403, "MSG295");
        }

        Assert.Equal(HttpStatusCode.NoContent, (await Put(secretary, take, 1, tape[..Part])).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Put(secretary, take, 2, tape[Part..(Part + 10)], final: true)).StatusCode);
        // Nothing follows a short last part.
        await AssertCode(await Put(secretary, take, 3, tape[(2 * Part)..]), 400, "MSG361");
        await AssertCode(await Complete(secretary, take), 200, "MSG363");
        await AssertCode(await Put(secretary, take, 2, tape[Part..(2 * Part)]), 409, "MSG362");
    }

    [Fact]
    public async Task A_take_cannot_grow_past_the_recording_limit()
    {
        var s = await fixture.Seed(mode: MeetingMode.InPerson);
        using var secretary = fixture.Client(s.Secretary);
        var take = await Open(secretary, s);
        var max = RecordingFixture.MaxUploadMegabytes * 1024 * 1024;
        var part = Tape(Part, 4);
        var silence = Enumerable.Repeat((byte)4, Part).ToArray();
        var n = 1;
        for (; (long)n * Part <= max; n++)
            Assert.Equal(HttpStatusCode.NoContent, (await Put(secretary, take, n, n == 1 ? part : silence)).StatusCode);
        await AssertCode(await Put(secretary, take, n, silence), 413, "MSG293");
    }

    [Fact]
    public async Task A_take_the_mic_heard_nothing_in_is_dropped()
    {
        var s = await fixture.Seed(mode: MeetingMode.InPerson);
        using var secretary = fixture.Client(s.Secretary);
        var before = fixture.StoredFileCount();
        var take = await Open(secretary, s);
        var saved = await AssertCode(await Complete(secretary, take), 200, "MSG365");
        Assert.Equal(JsonValueKind.Null, saved.GetProperty("recordingId").ValueKind);
        Assert.Empty((await secretary.GetFromJsonAsync<JsonElement>(s.Url)).GetProperty("items").EnumerateArray());
        Assert.Equal(before, fixture.StoredFileCount());
        // The mic switches on again as if nothing had been.
        await Open(secretary, s);
    }

    [Fact]
    public async Task A_take_left_open_is_saved_by_the_server_once_no_part_has_come_for_hours()
    {
        var s = await fixture.Seed(mode: MeetingMode.InPerson);
        using var secretary = fixture.Client(s.Secretary);
        var take = await Open(secretary, s);
        Assert.Equal(HttpStatusCode.NoContent, (await Put(secretary, take, 1, Tape(Part, 5))).StatusCode);

        using (var scope = fixture.Host.Services.CreateScope())
            Assert.Equal(0, await scope.ServiceProvider.GetRequiredService<IRoomTakeService>().CompleteIdleAsync());
        fixture.Clock.Now = fixture.Clock.Now.AddHours(13);
        using (var scope = fixture.Host.Services.CreateScope())
            Assert.True(await scope.ServiceProvider.GetRequiredService<IRoomTakeService>().CompleteIdleAsync() >= 1);

        var item = Assert.Single((await secretary.GetFromJsonAsync<JsonElement>(s.Url)).GetProperty("items").EnumerateArray());
        Assert.Equal("Available", item.GetProperty("status").GetString());
        await using var db = fixture.Db();
        Assert.True(await db.AuditLog.AnyAsync(a => a.Action == AuditActions.RecordingTakeSaved && a.ObjectId == take && a.ActorId == null));
    }

    private async Task<int> CountFiles(Guid meetingId)
    {
        await using var db = fixture.Db();
        var paths = await db.Recordings.Where(r => r.MeetingId == meetingId).Select(r => r.StoragePath).ToListAsync();
        return paths.Count(p => File.Exists(Path.Combine(fixture.StorageRoot, p)));
    }

    [Fact]
    public async Task A_take_is_cut_out_of_the_room_recording_and_its_lines_out_of_the_transcript_keeping_the_rest()
    {
        var s = await fixture.Seed(mode: MeetingMode.InPerson);
        fixture.Speech.Failure = null;
        using var secretary = fixture.Client(s.Secretary);
        using var member = fixture.Client(s.Member);
        // Three takes of whole milliseconds: 249, 138 and 124 ms of PCM.
        var tapes = new[] { Tape(2 * Part + 12, 1), Tape(Part + 460, 2), Tape(Part + 12, 3) };
        var room = (await Record(secretary, await Open(secretary, s), tapes[0])).GetProperty("recordingId").GetGuid();
        foreach (var tape in tapes[1..]) await Record(secretary, await Open(secretary, s, consent: false), tape);
        var takes = (await secretary.GetFromJsonAsync<JsonElement>(s.Url)).GetProperty("items")[0].GetProperty("takes")
            .EnumerateArray().Select(t => (Offset: t.GetProperty("offsetMs").GetInt64(), Length: t.GetProperty("durationMs").GetInt64())).ToArray();
        Assert.Equal([(0L, 249L), (249L, 138L), (387L, 124L)], takes);

        // A line in each take; the second take's voice speaks nowhere else. Each is long enough not to be left out as a
        // short line no enrolled voice matched (ShortLineRules), and is cut to its take.
        fixture.Speech.Result = new(511, "vi", "gipformer-1.5-68m-int8@abc123def456", "", [
            new(10, 3010, "SPEAKER_00", "Lượt một đây."), new(259, 3259, "SPEAKER_01", "Lượt hai đây."),
            new(397, 3397, "SPEAKER_00", "Lượt ba đây.")],
            [new("SPEAKER_00", 273, []), new("SPEAKER_01", 91, [])]);
        await ProcessAll();
        var transcript = await secretary.GetFromJsonAsync<JsonElement>($"/api/recordings/{room}/transcript");
        var third = transcript.GetProperty("segments")[2].GetProperty("id").GetGuid();
        await secretary.PutAsJsonAsync($"/api/transcript-segments/{third}", new { text = "Lượt ba, đã sửa." });
        await secretary.PutAsJsonAsync($"/api/recordings/{room}/speakers/SPEAKER_00", new { userId = s.Chair });

        await AssertCode(await member.DeleteAsync($"/api/recordings/{room}/takes/2"), 403, "MSG295");
        Assert.Equal(HttpStatusCode.NotFound, (await secretary.DeleteAsync($"/api/recordings/{room}/takes/4")).StatusCode);
        var deleted = await AssertCode(await secretary.DeleteAsync($"/api/recordings/{room}/takes/2"), 200, "MSG366");
        Assert.Equal(room, deleted.GetProperty("recordingId").GetGuid());

        // The sound: the first and third takes, back to back, the header holding the new length.
        var stored = await StoredBytes(room);
        Assert.Equal([.. tapes[0][44..], .. tapes[2][44..]], stored[44..]);
        Assert.Equal((uint)stored.Length - 44, BinaryPrimitives.ReadUInt32LittleEndian(stored.AsSpan(40)));
        var item = (await secretary.GetFromJsonAsync<JsonElement>(s.Url)).GetProperty("items")[0];
        Assert.Equal(249 + 124, item.GetProperty("durationMs").GetInt64());
        Assert.Equal([(0L, 249L), (249L, 124L)], item.GetProperty("takes").EnumerateArray()
            .Select(t => (t.GetProperty("offsetMs").GetInt64(), t.GetProperty("durationMs").GetInt64())).ToArray());

        // The words: the take's line is gone, the later one moved up and kept its edit; the name stays.
        transcript = await secretary.GetFromJsonAsync<JsonElement>($"/api/recordings/{room}/transcript");
        Assert.Equal("Completed", transcript.GetProperty("status").GetString());
        var lines = transcript.GetProperty("segments").EnumerateArray().ToArray();
        Assert.Equal(["Lượt một đây.", "Lượt ba, đã sửa."], lines.Select(l => l.GetProperty("text").GetString()));
        Assert.Equal(397 - 138, lines[1].GetProperty("startMs").GetInt64());
        Assert.Equal(511 - 138, lines[1].GetProperty("endMs").GetInt64());
        var voice = Assert.Single(transcript.GetProperty("speakers").EnumerateArray());
        Assert.Equal("SPEAKER_00", voice.GetProperty("label").GetString());
        Assert.Equal(s.Chair, voice.GetProperty("assignedUserId").GetGuid());
        Assert.Equal(239 + 114, voice.GetProperty("speechMs").GetInt64());

        await using var db = fixture.Db();
        Assert.True(await db.AuditLog.AnyAsync(a => a.Action == AuditActions.RecordingTakeDeleted && a.ObjectId == room && a.ActorId == s.Secretary));
        Assert.Equal(1, await CountFiles(s.MeetingId));

        // One take left: erasing it is erasing the recording.
        await AssertCode(await secretary.DeleteAsync($"/api/recordings/{room}/takes/2"), 200, "MSG366");
        await AssertCode(await secretary.DeleteAsync($"/api/recordings/{room}/takes/1"), 409, "MSG367");
    }

    /// <summary>
    /// Three takes of 249, 138 and 124 ms; the worker's <paramref name="heard"/> is written as the transcript, take
    /// <paramref name="cut"/> is erased, and what the summary then reads is returned, one "speaker: text" per line.
    /// </summary>
    private async Task<string> SaidAfterCutting(SpeechTranscription heard, int cut)
    {
        var s = await fixture.Seed(mode: MeetingMode.InPerson);
        fixture.Speech.Failure = null;
        using var secretary = fixture.Client(s.Secretary);
        var tapes = new[] { Tape(2 * Part + 12, 1), Tape(Part + 460, 2), Tape(Part + 12, 3) };
        var room = (await Record(secretary, await Open(secretary, s), tapes[0])).GetProperty("recordingId").GetGuid();
        foreach (var tape in tapes[1..]) await Record(secretary, await Open(secretary, s, consent: false), tape);
        fixture.Speech.Result = heard;
        await ProcessAll();
        await AssertCode(await secretary.DeleteAsync($"/api/recordings/{room}/takes/{cut}"), 200, "MSG366");

        await using var db = fixture.Db();
        var read = await new MeetingTranscriptReader(new MeetingTranscriptQuery(db)).ReadAsync(s.MeetingId, default);
        return string.Join(" | ", read.Select(l => $"{l.Speaker}: {l.Text}"));
    }

    [Fact]
    public async Task What_the_summary_reads_after_the_first_take_is_cut_holds_nothing_said_in_it()
    {
        // Line 2 is placed in take 2 (it holds most of it) but its first two words were said in take 1.
        var said = await SaidAfterCutting(new(511, "vi", "gipformer-1.5-68m-int8@abc123def456", "", [
            new(10, 3010, "SPEAKER_00", "Lượt một bị xóa đây.", WordStartsMs: [10L, 60L, 120L, 180L, 220L]),
            new(200, 380, "SPEAKER_01", "Xin chào mọi người vào họp", WordStartsMs: [200L, 225L, 260L, 290L, 320L, 350L]),
            new(397, 3397, "SPEAKER_01", "Lượt ba đây nhé.", WordStartsMs: [397L, 420L, 450L, 480L])],
            [new("SPEAKER_00", 273, []), new("SPEAKER_01", 91, [])]), cut: 1);

        Assert.DoesNotContain("bị xóa", said);
        Assert.DoesNotContain("Xin chào", said);
        Assert.Contains("mọi người vào họp", said);
        Assert.Contains("Lượt ba đây nhé.", said);
    }

    [Fact]
    public async Task What_the_summary_reads_after_the_last_take_is_cut_holds_nothing_said_in_it()
    {
        // Line 2 is placed in take 2 but its last two words were said in take 3.
        var said = await SaidAfterCutting(new(511, "vi", "gipformer-1.5-68m-int8@abc123def456", "", [
            new(10, 3010, "SPEAKER_00", "Lượt một đây nhé.", WordStartsMs: [10L, 60L, 120L, 180L]),
            new(300, 420, "SPEAKER_00", "Phần này vẫn giữ rồi bỏ", WordStartsMs: [300L, 320L, 340L, 360L, 390L, 410L]),
            new(397, 3397, "SPEAKER_01", "Lượt ba bị xóa đây.", WordStartsMs: [397L, 420L, 450L, 480L, 500L])],
            [new("SPEAKER_00", 273, []), new("SPEAKER_01", 91, [])]), cut: 3);

        Assert.DoesNotContain("bị xóa", said);
        Assert.DoesNotContain("Người nói 2", said);
        Assert.DoesNotContain("rồi bỏ", said);
        Assert.Contains("Phần này vẫn giữ", said);
        Assert.Contains("Lượt một đây nhé.", said);
    }

    [Fact]
    public async Task What_the_summary_reads_after_a_middle_take_is_cut_holds_nothing_said_in_it_and_no_voice_only_heard_in_it()
    {
        var s = await fixture.Seed(mode: MeetingMode.InPerson);
        fixture.Speech.Failure = null;
        using var secretary = fixture.Client(s.Secretary);
        // Three takes: 249, 138 and 124 ms of PCM, the transcript Completed before the middle one is cut.
        var tapes = new[] { Tape(2 * Part + 12, 1), Tape(Part + 460, 2), Tape(Part + 12, 3) };
        var room = (await Record(secretary, await Open(secretary, s), tapes[0])).GetProperty("recordingId").GetGuid();
        foreach (var tape in tapes[1..]) await Record(secretary, await Open(secretary, s, consent: false), tape);

        // The worker lays lines end to end and times each word on the whole stretch it heard. Line 2 is placed in take 1
        // (it holds most of it) but its last word was said in take 2; line 3 is the voice heard only in take 2.
        fixture.Speech.Result = new(511, "vi", "gipformer-1.5-68m-int8@abc123def456", "", [
            new(10, 3010, "SPEAKER_00", "Lượt một đây.", WordStartsMs: [10L, 100L, 200L]),
            new(100, 280, "SPEAKER_00", "Phần này vẫn được giữ lại rồi bỏ", WordStartsMs: [100L, 110L, 120L, 140L, 160L, 190L, 230L, 260L]),
            new(259, 3259, "SPEAKER_01", "Lượt hai bị xóa đây.", WordStartsMs: [259L, 280L, 300L, 330L, 350L]),
            new(397, 3397, "SPEAKER_00", "Lượt ba đây nhé.", WordStartsMs: [397L, 420L, 450L, 480L])],
            [new("SPEAKER_00", 273, []), new("SPEAKER_01", 91, [])]);
        await ProcessAll();

        await AssertCode(await secretary.DeleteAsync($"/api/recordings/{room}/takes/2"), 200, "MSG366");

        await using var db = fixture.Db();
        var read = await new MeetingTranscriptReader(new MeetingTranscriptQuery(db)).ReadAsync(s.MeetingId, default);
        var said = string.Join(" | ", read.Select(l => $"{l.Speaker}: {l.Text}"));
        Assert.DoesNotContain("bị xóa", said);
        Assert.DoesNotContain("Người nói 2", said);
        // The word said in the erased take, at the end of a line that stays, is gone too.
        Assert.DoesNotContain("rồi bỏ", said);
        Assert.Contains("giữ lại rồi", said);
        Assert.Contains("Lượt một đây.", said);
        Assert.Contains("Lượt ba đây nhé.", said);
    }

    /// <summary>Three takes recorded and transcribed as <paramref name="heard"/>; returns the scenario, the secretary and the room recording.</summary>
    private async Task<(RecordingFixture.Scenario S, HttpClient Secretary, Guid Room)> RecordedThreeTakes(SpeechTranscription heard)
    {
        var s = await fixture.Seed(mode: MeetingMode.InPerson);
        fixture.Speech.Failure = null;
        var secretary = fixture.Client(s.Secretary);
        var tapes = new[] { Tape(2 * Part + 12, 1), Tape(Part + 460, 2), Tape(Part + 12, 3) };
        var room = (await Record(secretary, await Open(secretary, s), tapes[0])).GetProperty("recordingId").GetGuid();
        foreach (var tape in tapes[1..]) await Record(secretary, await Open(secretary, s, consent: false), tape);
        fixture.Speech.Result = heard;
        await ProcessAll();
        return (s, secretary, room);
    }

    [Fact]
    public async Task The_text_file_saved_after_the_first_take_is_cut_holds_nothing_said_in_it()
    {
        var (_, secretary, room) = await RecordedThreeTakes(new(511, "vi", "gipformer-1.5-68m-int8@abc123def456", "", [
            new(10, 3010, "SPEAKER_00", "Lượt một bị xóa đây.", WordStartsMs: [10L, 60L, 120L, 180L, 220L]),
            new(200, 380, "SPEAKER_01", "Xin chào mọi người vào họp", WordStartsMs: [200L, 225L, 260L, 290L, 320L, 350L]),
            new(397, 3397, "SPEAKER_01", "Lượt ba đây nhé.", WordStartsMs: [397L, 420L, 450L, 480L])],
            [new("SPEAKER_00", 273, []), new("SPEAKER_01", 91, [])]));
        using var _ = secretary;

        await AssertCode(await secretary.DeleteAsync($"/api/recordings/{room}/takes/1"), 200, "MSG366");

        var text = await (await secretary.GetAsync($"/api/recordings/{room}/transcript.txt")).Content.ReadAsStringAsync();
        Assert.DoesNotContain("bị xóa", text);
        Assert.DoesNotContain("Xin chào", text);
        Assert.Contains("mọi người vào họp", text);
    }

    [Fact]
    public async Task Cutting_a_take_after_the_draft_makes_the_draft_read_as_behind()
    {
        var (s, secretary, room) = await RecordedThreeTakes(new(511, "vi", "gipformer-1.5-68m-int8@abc123def456", "", [
            new(10, 3010, "SPEAKER_00", "Lượt một đây.", WordStartsMs: [10L, 60L, 120L]),
            new(259, 3259, "SPEAKER_01", "Lượt hai đây.", WordStartsMs: [259L, 290L, 320L]),
            new(397, 3397, "SPEAKER_00", "Lượt ba đây.", WordStartsMs: [397L, 420L, 450L])],
            [new("SPEAKER_00", 273, []), new("SPEAKER_01", 91, [])]));
        using var _ = secretary;
        async Task<DateTimeOffset> Changed()
            => (await secretary.GetFromJsonAsync<JsonElement>($"/api/meetings/{s.MeetingId}/summary"))
                .GetProperty("readiness").GetProperty("transcriptChangedAt").GetDateTimeOffset();
        var before = await Changed();
        // The test clock stands still; the cut happens three minutes after the transcript was last touched.
        fixture.Clock.Now = fixture.Clock.Now.AddMinutes(3);

        await AssertCode(await secretary.DeleteAsync($"/api/recordings/{room}/takes/2"), 200, "MSG366");

        Assert.True(await Changed() > before);
    }

    [Fact]
    public async Task A_take_cut_while_the_transcript_is_running_leaves_the_draft_nothing_said_in_it_once_it_is_made_again()
    {
        var (s, secretary, room) = await RecordedThreeTakes(new(511, "vi", "gipformer-1.5-68m-int8@abc123def456", "", [
            new(10, 3010, "SPEAKER_00", "Lượt một đây.", WordStartsMs: [10L, 60L, 120L]),
            new(259, 3259, "SPEAKER_01", "Lượt hai bị xóa đây.", WordStartsMs: [259L, 290L, 320L, 340L, 360L]),
            new(397, 3397, "SPEAKER_00", "Lượt ba đây.", WordStartsMs: [397L, 420L, 450L])],
            [new("SPEAKER_00", 273, []), new("SPEAKER_01", 91, [])]));
        using var _ = secretary;
        await using (var db = fixture.Db())
            await db.Transcripts.Where(x => x.RecordingId == room)
                .ExecuteUpdateAsync(u => u.SetProperty(x => x.Status, TranscriptStatus.Processing));

        await AssertCode(await secretary.DeleteAsync($"/api/recordings/{room}/takes/2"), 200, "MSG366");

        // Before the worker is done again, the draft must not read the old run's lines of the erased take.
        async Task<string> Read()
        {
            await using var db = fixture.Db();
            var read = await new MeetingTranscriptReader(new MeetingTranscriptQuery(db)).ReadAsync(s.MeetingId, default);
            return string.Join(" | ", read.Select(l => $"{l.Speaker}: {l.Text}"));
        }
        Assert.DoesNotContain("bị xóa", await Read());

        // The shorter file is transcribed again: only its two lines, one voice.
        fixture.Speech.Result = new(373, "vi", "gipformer-1.5-68m-int8@abc123def456", "", [
            new(10, 3010, "SPEAKER_00", "Lượt một đây.", WordStartsMs: [10L, 60L, 120L]),
            new(259, 3259, "SPEAKER_00", "Lượt ba đây.", WordStartsMs: [259L, 290L, 320L])],
            [new("SPEAKER_00", 273, [])]);
        await ProcessAll();
        var said = await Read();
        Assert.DoesNotContain("bị xóa", said);
        Assert.DoesNotContain("Người nói 2", said);
        Assert.Contains("Lượt một đây.", said);
        Assert.Contains("Lượt ba đây.", said);
    }

    [Fact]
    public async Task A_line_the_secretary_corrected_across_the_erased_take_keeps_the_corrected_words_and_ends_where_the_take_began()
    {
        // SCRUM-284 note, gap A5: a corrected line has no word times left, so the cut cannot split its words.
        var (_, secretary, room) = await RecordedThreeTakes(new(511, "vi", "gipformer-1.5-68m-int8@abc123def456", "", [
            new(10, 3010, "SPEAKER_00", "Lượt một đây.", WordStartsMs: [10L, 60L, 120L]),
            new(100, 280, "SPEAKER_00", "Phần này vẫn được giữ lại rồi bỏ", WordStartsMs: [100L, 110L, 120L, 140L, 160L, 190L, 230L, 260L]),
            new(397, 3397, "SPEAKER_00", "Lượt ba đây.", WordStartsMs: [397L, 420L, 450L])],
            [new("SPEAKER_00", 273, [])]));
        using var _ = secretary;
        var lines = (await secretary.GetFromJsonAsync<JsonElement>($"/api/recordings/{room}/transcript"))
            .GetProperty("segments").EnumerateArray().ToArray();
        var spanning = lines.Single(l => l.GetProperty("text").GetString()!.StartsWith("Phần này")).GetProperty("id").GetGuid();
        Assert.True((await secretary.PutAsJsonAsync($"/api/transcript-segments/{spanning}",
            new { text = "Phần này Thư ký đã sửa tay." })).IsSuccessStatusCode);

        await AssertCode(await secretary.DeleteAsync($"/api/recordings/{room}/takes/2"), 200, "MSG366");

        var kept = (await secretary.GetFromJsonAsync<JsonElement>($"/api/recordings/{room}/transcript"))
            .GetProperty("segments").EnumerateArray().Single(l => l.GetProperty("id").GetGuid() == spanning);
        Assert.Equal("Phần này Thư ký đã sửa tay.", kept.GetProperty("text").GetString());
        Assert.Equal(249, kept.GetProperty("endMs").GetInt64());
    }

    [Fact]
    public async Task A_take_recorded_after_one_is_erased_starts_where_the_kept_takes_end()
    {
        // SCRUM-284 note, gap A8: the new take must not land on the time of the kept ones.
        var (s, secretary, room) = await RecordedThreeTakes(new(511, "vi", "gipformer-1.5-68m-int8@abc123def456", "", [
            new(10, 3010, "SPEAKER_00", "Lượt một đây.", WordStartsMs: [10L, 60L, 120L])],
            [new("SPEAKER_00", 273, [])]));
        using var _ = secretary;
        await AssertCode(await secretary.DeleteAsync($"/api/recordings/{room}/takes/2"), 200, "MSG366");

        var fourth = Tape(Part + 12, 4);
        Assert.Equal(room, (await Record(secretary, await Open(secretary, s, consent: false), fourth)).GetProperty("recordingId").GetGuid());

        var item = (await secretary.GetFromJsonAsync<JsonElement>(s.Url)).GetProperty("items")[0];
        Assert.Equal([(0L, 249L), (249L, 124L), (373L, 124L)], item.GetProperty("takes").EnumerateArray()
            .Select(t => (t.GetProperty("offsetMs").GetInt64(), t.GetProperty("durationMs").GetInt64())).ToArray());
        Assert.Equal(249 + 124 + 124, item.GetProperty("durationMs").GetInt64());
        var stored = await StoredBytes(room);
        Assert.Equal(fourth[44..], stored[^(fourth.Length - 44)..]);
    }

    [Fact]
    public async Task Naming_a_voice_after_the_draft_makes_the_draft_read_as_behind_and_the_next_one_reads_the_name()
    {
        // SCRUM-284 note, gap B1: naming a voice changes what the draft reads, so a draft made before is out of date.
        var (s, secretary, room) = await RecordedThreeTakes(new(511, "vi", "gipformer-1.5-68m-int8@abc123def456", "", [
            new(10, 3010, "SPEAKER_00", "Lượt một đây.", WordStartsMs: [10L, 60L, 120L]),
            new(259, 3259, "SPEAKER_01", "Lượt hai đây.", WordStartsMs: [259L, 290L, 320L])],
            [new("SPEAKER_00", 273, []), new("SPEAKER_01", 91, [])]));
        using var _ = secretary;
        async Task<DateTimeOffset> Changed()
            => (await secretary.GetFromJsonAsync<JsonElement>($"/api/meetings/{s.MeetingId}/summary"))
                .GetProperty("readiness").GetProperty("transcriptChangedAt").GetDateTimeOffset();
        async Task<string> Read()
        {
            await using var db = fixture.Db();
            var read = await new MeetingTranscriptReader(new MeetingTranscriptQuery(db)).ReadAsync(s.MeetingId, default);
            return string.Join(" | ", read.Select(l => $"{l.Speaker}: {l.Text}"));
        }
        var before = await Changed();
        Assert.Contains("Người nói 1", await Read());
        fixture.Clock.Now = fixture.Clock.Now.AddMinutes(3);

        Assert.True((await secretary.PutAsJsonAsync($"/api/recordings/{room}/speakers/SPEAKER_00", new { userId = s.Chair }))
            .IsSuccessStatusCode);

        Assert.True(await Changed() > before);
        var said = await Read();
        Assert.DoesNotContain("Người nói 1", said);
        Assert.Contains("Lượt một đây.", said);
    }
}
