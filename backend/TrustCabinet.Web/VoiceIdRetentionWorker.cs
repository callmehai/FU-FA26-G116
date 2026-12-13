using Microsoft.Extensions.Options;
using TrustCabinet.Application.VoiceId;

namespace TrustCabinet.Web;

/// <summary>
/// ADR-0107 — runs the Voice ID retention job at start-up and then every <c>VoiceId:RetentionIntervalMinutes</c>: on-behalf
/// consents left unconfirmed, samples past their retention period, and the warnings before it.
/// </summary>
public sealed class VoiceIdRetentionWorker(IServiceScopeFactory scopes, IOptions<VoiceIdOptions> options,
    ILogger<VoiceIdRetentionWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(Math.Max(1, options.Value.RetentionIntervalMinutes)));
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var run = await scope.ServiceProvider.GetRequiredService<IVoiceIdRetentionService>().RunAsync(stoppingToken);
                if (run.LapsedConsents + run.ExpiredSamples + run.WarnedPeople > 0)
                    logger.LogInformation(
                        "Voice ID retention: {Lapsed} unconfirmed on-behalf consents ended, {Expired} expired samples deleted, "
                        + "{Warned} people warned", run.LapsedConsents, run.ExpiredSamples, run.WarnedPeople);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception error)
            {
                logger.LogError(error, "Voice ID retention sweep failed");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
