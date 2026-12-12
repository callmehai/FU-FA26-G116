using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using TrustCabinet.Infrastructure.Documents;

namespace TrustCabinet.Web.Tests;

/// <summary>
/// Boots the application in memory for endpoint tests.
///
/// The environment is "Testing" rather than "Development" on purpose: it keeps the startup
/// migrate-and-seed step switched off, so a test run never touches a real database. The
/// connection string is a syntactically valid placeholder — registering the provider needs one,
/// but nothing here opens a connection.
/// </summary>
public class TrustCabinetApiFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting(
            "ConnectionStrings:TrustCabinet",
            "Host=localhost;Port=5432;Database=trustcabinet_tests;Username=none;Password=not-used");

        // Same idea for Redis and the signing key: registering the services needs both present and
        // well-formed, and nothing here opens a connection or verifies a real token. The endpoint
        // tests substitute their own in-memory store, so no test depends on a Redis being up.
        builder.UseSetting("ConnectionStrings:Redis", "localhost:6379");
        builder.UseSetting("Authentication:SigningKey", "khoa-ky-chi-dung-trong-test-du-32-ky-tu");
        // ADR-0105: outside Development the app refuses to start without it.
        builder.UseSetting("Encryption:Key", TestEncryption.Key);
        builder.ConfigureServices(services =>
        {
            var notificationWorker = services.SingleOrDefault(descriptor =>
                descriptor.ServiceType == typeof(IHostedService)
                && descriptor.ImplementationType == typeof(NotificationWorker));
            if (notificationWorker is not null)
            {
                services.Remove(notificationWorker);
            }

            // Same for the call room reconciliation: it would reach for a real LiveKit.
            var callRoomJanitor = services.SingleOrDefault(descriptor =>
                descriptor.ServiceType == typeof(IHostedService)
                && descriptor.ImplementationType == typeof(CallRoomJanitor));
            if (callRoomJanitor is not null)
            {
                services.Remove(callRoomJanitor);
            }

            // And the orphan purge: a test that swaps in a configured store must decide itself when
            // files are purged, not race a background run.
            var orphanPurge = services.SingleOrDefault(descriptor =>
                descriptor.ServiceType == typeof(IHostedService)
                && descriptor.ImplementationType == typeof(OrphanFilePurgeWorker));
            if (orphanPurge is not null)
            {
                services.Remove(orphanPurge);
            }

            // And the recording retention sweep, which would open a database connection.
            var retention = services.SingleOrDefault(descriptor =>
                descriptor.ServiceType == typeof(IHostedService)
                && descriptor.ImplementationType == typeof(RecordingRetentionWorker));
            if (retention is not null)
            {
                services.Remove(retention);
            }

            // And the hybrid meetings' combined recording: tests build it themselves through BuildNextAsync.
            var combined = services.SingleOrDefault(descriptor =>
                descriptor.ServiceType == typeof(IHostedService)
                && descriptor.ImplementationType == typeof(CombinedRecordingWorker));
            if (combined is not null)
            {
                services.Remove(combined);
            }

            // And the light copies recordings are played from (ADR-0094): tests make them through MakeNextAsync.
            var playbackCopies = services.SingleOrDefault(descriptor =>
                descriptor.ServiceType == typeof(IHostedService)
                && descriptor.ImplementationType == typeof(PlaybackCopyWorker));
            if (playbackCopies is not null)
            {
                services.Remove(playbackCopies);
            }

            // And the retention job (ADR-0067): tests call each rule themselves.
            var dataRetention = services.SingleOrDefault(descriptor =>
                descriptor.ServiceType == typeof(IHostedService)
                && descriptor.ImplementationType == typeof(DataRetentionWorker));
            if (dataRetention is not null)
            {
                services.Remove(dataRetention);
            }

            // And the Voice ID retention job (ADR-0107): tests call it themselves.
            var voiceRetention = services.SingleOrDefault(descriptor =>
                descriptor.ServiceType == typeof(IHostedService)
                && descriptor.ImplementationType == typeof(VoiceIdRetentionWorker));
            if (voiceRetention is not null)
            {
                services.Remove(voiceRetention);
            }

            // And the overdue meeting sweep, which would open a database connection too.
            var overdue = services.SingleOrDefault(descriptor =>
                descriptor.ServiceType == typeof(IHostedService)
                && descriptor.ImplementationType == typeof(MeetingOverdueWorker));
            if (overdue is not null)
            {
                services.Remove(overdue);
            }

            // The transcription queue too: tests drive ProcessNextAsync themselves, with a fake speech engine.
            var transcription = services.SingleOrDefault(descriptor =>
                descriptor.ServiceType == typeof(IHostedService)
                && descriptor.ImplementationType == typeof(TranscriptionWorker));
            if (transcription is not null)
            {
                services.Remove(transcription);
            }

            // And the AI draft queue (SCRUM-36): tests drive ProcessNextAsync themselves, with a fake language model,
            // rather than race a run every three seconds that would turn Queued into Ready under their assertions.
            var summaries = services.SingleOrDefault(descriptor =>
                descriptor.ServiceType == typeof(IHostedService)
                && descriptor.ImplementationType == typeof(SummaryWorker));
            if (summaries is not null)
            {
                services.Remove(summaries);
            }
        });
    }
}
