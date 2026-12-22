using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TrustCabinet.Application.Transcription;
using TrustCabinet.Application.VoiceId;
using TrustCabinet.Domain.Audit;
using TrustCabinet.Domain.Enums;
using TrustCabinet.Domain.VoiceId;

namespace TrustCabinet.Web.Tests.Recordings;

/// <summary>
/// ADR-0107 (PO 12/12/2026) — a consent a collector recorded for a person who never had one is provisional (used straight
/// away since ADR-0110, but deleted unless confirmed): only the person confirms or refuses it, on <c>/api/me/voice/confirmation</c>; unanswered for 30 days it lapses, and every sample
/// is deleted 6 months after it was recorded, with a warning 14 days before. On PostgreSQL, through the real repository.
/// </summary>
public sealed class VoiceIdConfirmationEndpointTests(RecordingFixture fixture) : IClassFixture<RecordingFixture>
{
    private const string Url = "/api/me/voice/confirmation";
    private const string Msg313Invalid = "MSG313";
    private const string Msg473Added = "MSG473";
    private const string Msg475NoConsent = "MSG475";
    private const string Msg489Confirmed = "MSG489";
    private const string Msg490Refused = "MSG490";
    private const string Msg491NothingToConfirm = "MSG491";

    /// <summary>A collector (the scenario's Outsider) records a sample for the Member, who never had a Voice ID consent.</summary>
    private async Task<(RecordingFixture.Scenario S, Guid Sample)> RecordedOnBehalf()
    {
        var s = await fixture.Seed(MeetingStatus.Ended);
        await VoiceCollection.MakeCollectors(fixture, s.Outsider);
        using var collector = VoiceCollection.Client(fixture, s.Outsider, Capability.VoiceCollector);
        fixture.Speech.NextEmbedding = [1f, 0f, 0f];
        var added = await VoiceCollection.AssertCode(await collector.PostAsync(
            $"/api/users/{s.Member}/voice-collection/samples", VoiceCollection.Sample()), 201, Msg473Added);
        return (s, added.GetProperty("data").GetProperty("id").GetGuid());
    }

    private static StringContent Version(string version) => JsonContent(new { noticeVersion = version });

    private static StringContent JsonContent(object body)
        => new(JsonSerializer.Serialize(body), System.Text.Encoding.UTF8, "application/json");

    private async Task<T> RunRetention<T>(TimeSpan later, Func<VoiceIdRetentionRun, Task<T>> then)
    {
        var before = fixture.Clock.Now;
        fixture.Clock.Now = before + later;
        try
        {
            await using var scope = fixture.Host.Services.CreateAsyncScope();
            return await then(await scope.ServiceProvider.GetRequiredService<IVoiceIdRetentionService>().RunAsync());
        }
        finally
        {
            fixture.Clock.Now = before;
        }
    }

    [Fact]
    public async Task Not_signed_in_gets_401_on_every_confirmation_route()
    {
        using var anonymous = fixture.Client();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(Url)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsync(Url, Version(VoiceIdRules.NoticeVersion))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.DeleteAsync(Url)).StatusCode);
    }

    [Fact]
    public async Task The_person_is_asked_until_they_confirm_and_records_nothing_of_their_own_before()
    {
        var (s, sample) = await RecordedOnBehalf();
        await using (var db = fixture.Db())
        {
            var consent = await db.VoiceConsents.SingleAsync(c => c.UserId == s.Member);
            Assert.Equal(((Guid?)s.Outsider, (DateTimeOffset?)null), (consent.GrantedById, consent.ConfirmedAt));
            var notice = await db.Notifications.SingleAsync(n => n.UserId == s.Member && n.TargetId == sample);
            Assert.Contains("Hãy xác nhận hoặc từ chối", notice.Body);
        }

        using var member = fixture.Client(s.Member);
        var pending = await member.GetFromJsonAsync<JsonElement>(Url);
        Assert.True(pending.GetProperty("pending").GetBoolean());
        Assert.Equal(1, pending.GetProperty("sampleCount").GetInt32());
        Assert.Equal(fixture.Clock.Now.AddDays(30), pending.GetProperty("confirmBy").GetDateTimeOffset());
        Assert.Equal("Recording test 4", Assert.Single(pending.GetProperty("collectedBy").EnumerateArray()).GetString());
        var profile = await member.GetFromJsonAsync<JsonElement>("/api/me/voice");
        Assert.True(profile.GetProperty("consent").GetProperty("awaitsConfirmation").GetBoolean());
        Assert.Equal(6, profile.GetProperty("retentionMonths").GetInt32());
        var proxy = Assert.Single(profile.GetProperty("proxy").GetProperty("samples").EnumerateArray());
        Assert.Equal(fixture.Clock.Now.AddMonths(6), proxy.GetProperty("expiresAt").GetDateTimeOffset());

        // The collector sees that it waits; the person records nothing of their own before answering.
        using var collector = VoiceCollection.Client(fixture, s.Outsider, Capability.VoiceCollector);
        var seen = await collector.GetFromJsonAsync<JsonElement>($"/api/users/{s.Member}/voice-collection");
        Assert.True(seen.GetProperty("awaitsConfirmation").GetBoolean());
        await VoiceCollection.AssertCode(await member.PostAsync("/api/me/voice/samples", VoiceCollection.Sample()), 409, "MSG308");

        // A notice older than the one shown is not confirmed.
        await VoiceCollection.AssertCode(await member.PostAsync(Url, Version("1.5")), 400, Msg313Invalid);

        var confirmed = await VoiceCollection.AssertCode(await member.PostAsync(Url, Version(VoiceIdRules.NoticeVersion)), 200,
            Msg489Confirmed);
        Assert.False(confirmed.GetProperty("data").GetProperty("consent").GetProperty("awaitsConfirmation").GetBoolean());
        await using (var db = fixture.Db())
        {
            var consent = await db.VoiceConsents.SingleAsync(c => c.UserId == s.Member);
            Assert.Equal((fixture.Clock.Now, VoiceIdRules.NoticeVersion), (consent.ConfirmedAt, consent.NoticeVersion));
            Assert.True(await db.VoiceSamples.AnyAsync(x => x.Id == sample));
            var audit = await db.AuditLog.SingleAsync(a => a.Action == AuditActions.VoiceConsentConfirmed && a.ObjectId == consent.Id);
            Assert.Equal(s.Member, audit.ActorId);
        }
        Assert.False((await member.GetFromJsonAsync<JsonElement>(Url)).GetProperty("pending").GetBoolean());
        // Answered once: nothing waits any more.
        await VoiceCollection.AssertCode(await member.PostAsync(Url, Version(VoiceIdRules.NoticeVersion)), 409, Msg491NothingToConfirm);
        await VoiceCollection.AssertCode(await member.DeleteAsync(Url), 409, Msg491NothingToConfirm);
    }

    [Fact]
    public async Task Nobody_else_answers_for_the_person_not_even_the_collector()
    {
        var (s, sample) = await RecordedOnBehalf();

        // The routes name no one: anyone else's call is about their own Voice ID, where nothing waits.
        foreach (var other in new[] { s.Outsider, s.Chair })
        {
            using var client = VoiceCollection.Client(fixture, other, Capability.VoiceCollector);
            Assert.False((await client.GetFromJsonAsync<JsonElement>(Url)).GetProperty("pending").GetBoolean());
            await VoiceCollection.AssertCode(await client.PostAsync(Url, Version(VoiceIdRules.NoticeVersion)), 409,
                Msg491NothingToConfirm);
            await VoiceCollection.AssertCode(await client.DeleteAsync(Url), 409, Msg491NothingToConfirm);
        }

        await using var db = fixture.Db();
        var consent = await db.VoiceConsents.SingleAsync(c => c.UserId == s.Member);
        Assert.Equal(((DateTimeOffset?)null, (DateTimeOffset?)null), (consent.ConfirmedAt, consent.WithdrawnAt));
        Assert.True(await db.VoiceSamples.AnyAsync(x => x.Id == sample));
    }

    [Fact]
    public async Task Refusing_erases_every_sample_and_the_collector_can_no_longer_agree_for_them()
    {
        var (s, sample) = await RecordedOnBehalf();
        using var member = fixture.Client(s.Member);

        var refused = await VoiceCollection.AssertCode(await member.DeleteAsync(Url), 200, Msg490Refused);

        Assert.Equal(JsonValueKind.Null, refused.GetProperty("data").GetProperty("consent").ValueKind);
        await using (var db = fixture.Db())
        {
            Assert.False(await db.VoiceSamples.AnyAsync(x => x.UserId == s.Member));
            var consent = await db.VoiceConsents.SingleAsync(c => c.UserId == s.Member);
            Assert.Equal(fixture.Clock.Now, consent.WithdrawnAt);
            var audit = await db.AuditLog.SingleAsync(a => a.Action == AuditActions.VoiceConsentWithdrawn && a.ObjectId == consent.Id);
            Assert.Contains("\"reason\":\"refused\"", audit.Details.Replace(" ", ""));
        }
        // They decided: from now on only they can turn Voice ID on.
        using var collector = VoiceCollection.Client(fixture, s.Outsider, Capability.VoiceCollector);
        await VoiceCollection.AssertCode(await collector.PostAsync($"/api/users/{s.Member}/voice-collection/samples",
            VoiceCollection.Sample()), 409, Msg475NoConsent);
        Assert.NotEqual(Guid.Empty, sample);
    }

    [Fact]
    public async Task Unconfirmed_for_30_days_the_consent_lapses_its_samples_go_and_the_person_is_told()
    {
        var (s, _) = await RecordedOnBehalf();

        await RunRetention(TimeSpan.FromDays(29), async _ =>
        {
            await using var db = fixture.Db();
            Assert.True(await db.VoiceSamples.AnyAsync(x => x.UserId == s.Member));
            return 0;
        });

        await RunRetention(TimeSpan.FromDays(30), async run =>
        {
            Assert.True(run.LapsedConsents >= 1);
            await using var db = fixture.Db();
            Assert.False(await db.VoiceSamples.AnyAsync(x => x.UserId == s.Member));
            var consent = await db.VoiceConsents.SingleAsync(c => c.UserId == s.Member);
            Assert.NotNull(consent.WithdrawnAt);
            var audit = await db.AuditLog.SingleAsync(a => a.Action == AuditActions.VoiceConsentWithdrawn && a.ObjectId == consent.Id);
            Assert.Null(audit.ActorId);
            Assert.Contains("\"reason\":\"unconfirmed\"", audit.Details.Replace(" ", ""));
            var notice = await db.Notifications.SingleAsync(n => n.UserId == s.Member && n.Type == NotificationType.VoiceConsentLapsed);
            Assert.Equal(("VoiceId", (Guid?)s.Member), (notice.TargetType, notice.TargetId));
            // The notice opens the person's own Voice ID page, and only for them.
            using var member = fixture.Client(s.Member);
            var target = await member.GetFromJsonAsync<JsonElement>($"/api/notifications/{notice.Id}/target");
            Assert.Equal("/mgmt/my-voice", target.GetProperty("url").GetString());
            return 0;
        });
    }

    private async Task ProcessAll()
    {
        while (true)
        {
            using var scope = fixture.Host.Services.CreateScope();
            if (!await scope.ServiceProvider.GetRequiredService<ITranscriptionService>().ProcessNextAsync()) return;
        }
    }

    /// <summary>The Secretary uploads a recording of the meeting and the speech worker finds these voices in it.</summary>
    private async Task<Guid> UploadAndTranscribe(RecordingFixture.Scenario s, params SpeechSpeaker[] speakers)
    {
        await ProcessAll();
        using var client = fixture.Client(s.Secretary);
        var form = new MultipartFormDataContent { { new StringContent("true"), "consentConfirmed" } };
        var file = new ByteArrayContent([.. "RIFF"u8, 0, 0, 0, 0, .. "WAVE"u8, .. new byte[248]]);
        file.Headers.ContentType = MediaTypeHeaderValue.Parse("audio/wav");
        form.Add(file, "file", "hop.wav");
        var id = (await (await client.PostAsync(s.Url, form)).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("recordingId").GetGuid();
        fixture.Speech.Failure = null;
        fixture.Speech.Result = new(60000, "vi", "gipformer-1.5-68m-int8@abc123def456", "eres2net-base-200k@0123456789ab",
            [.. speakers.Select((sp, i) => new SpeechSegment(i * 10000, i * 10000 + 9000, sp.Label, $"Phát biểu {i + 1}."))], speakers);
        await ProcessAll();
        return id;
    }

    [Fact]
    public async Task ADR_0110_an_unconfirmed_on_behalf_voice_names_the_person_at_once_and_after_30_days_the_name_goes_with_it()
    {
        var s = await fixture.Seed();
        await VoiceCollection.MakeCollectors(fixture, s.Outsider);
        using (var collector = VoiceCollection.Client(fixture, s.Outsider, Capability.VoiceCollector))
        {
            fixture.Speech.NextEmbedding = [1f, 0f, 0f];
            await VoiceCollection.AssertCode(await collector.PostAsync(
                $"/api/users/{s.Member}/voice-collection/samples", VoiceCollection.Sample()), 201, Msg473Added);
        }

        // Day 0, nothing confirmed: the next recording already carries the person's name, filled in by the machine.
        var id = await UploadAndTranscribe(s, new SpeechSpeaker("SPEAKER_00", 20000, [1f, 0f, 0.05f]));
        await using (var db = fixture.Db())
        {
            var consent = await db.VoiceConsents.SingleAsync(c => c.UserId == s.Member);
            Assert.Equal(((Guid?)s.Outsider, (DateTimeOffset?)null), (consent.GrantedById, consent.ConfirmedAt));
            var voice = await db.TranscriptSpeakers.SingleAsync(x => x.Transcript.RecordingId == id && x.Label == "SPEAKER_00");
            Assert.Equal(((Guid?)s.Member, (Guid?)s.Member, (Guid?)null), (voice.SuggestedUserId, voice.AssignedUserId, voice.AssignedById));
        }

        // Day 29: still unconfirmed, still there.
        await RunRetention(TimeSpan.FromDays(29), async _ =>
        {
            await using var db = fixture.Db();
            Assert.True(await db.VoiceSamples.AnyAsync(x => x.UserId == s.Member));
            var voice = await db.TranscriptSpeakers.SingleAsync(x => x.Transcript.RecordingId == id && x.Label == "SPEAKER_00");
            Assert.Equal(s.Member, voice.AssignedUserId);
            return 0;
        });

        // Day 30, never confirmed: the samples are deleted and so is the name the machine filled in from them.
        await RunRetention(TimeSpan.FromDays(30), async _ =>
        {
            await using var db = fixture.Db();
            Assert.False(await db.VoiceSamples.AnyAsync(x => x.UserId == s.Member));
            Assert.NotNull((await db.VoiceConsents.SingleAsync(c => c.UserId == s.Member)).WithdrawnAt);
            var voice = await db.TranscriptSpeakers.SingleAsync(x => x.Transcript.RecordingId == id && x.Label == "SPEAKER_00");
            Assert.Equal(((Guid?)null, (Guid?)null), (voice.SuggestedUserId, voice.AssignedUserId));
            return 0;
        });
    }

    [Fact]
    public async Task A_sample_is_warned_about_14_days_before_and_deleted_6_months_after_it_was_recorded()
    {
        var (s, sample) = await RecordedOnBehalf();
        using (var member = fixture.Client(s.Member))
            await VoiceCollection.AssertCode(await member.PostAsync(Url, Version(VoiceIdRules.NoticeVersion)), 200, Msg489Confirmed);
        var expires = fixture.Clock.Now.AddMonths(6);

        await RunRetention(expires - fixture.Clock.Now - TimeSpan.FromDays(15), async _ =>
        {
            await using var db = fixture.Db();
            Assert.False(await db.Notifications.AnyAsync(n => n.UserId == s.Member && n.Type == NotificationType.VoiceSampleExpiring));
            return 0;
        });
        for (var i = 0; i < 2; i++)
            await RunRetention(expires - fixture.Clock.Now - TimeSpan.FromDays(13), _ => Task.FromResult(0));
        await using (var db = fixture.Db())
        {
            Assert.Equal(1, await db.Notifications.CountAsync(n => n.UserId == s.Member && n.Type == NotificationType.VoiceSampleExpiring));
            Assert.NotNull((await db.VoiceSamples.SingleAsync(x => x.Id == sample)).ExpiryWarnedAt);
        }

        await RunRetention(expires - fixture.Clock.Now, async run =>
        {
            Assert.True(run.ExpiredSamples >= 1);
            await using var db = fixture.Db();
            Assert.False(await db.VoiceSamples.AnyAsync(x => x.Id == sample));
            Assert.Null((await db.VoiceConsents.SingleAsync(c => c.UserId == s.Member)).WithdrawnAt);
            var audit = await db.AuditLog.SingleAsync(a => a.Action == AuditActions.VoiceSampleDeleted && a.ObjectId == sample);
            Assert.Null(audit.ActorId);
            Assert.Contains("\"reason\":\"expired\"", audit.Details.Replace(" ", ""));
            Assert.True(await db.Notifications.AnyAsync(n => n.UserId == s.Member && n.Type == NotificationType.VoiceSampleExpired));
            return 0;
        });
    }
}
