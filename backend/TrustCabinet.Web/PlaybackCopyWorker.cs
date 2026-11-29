using TrustCabinet.Application.Recordings;

namespace TrustCabinet.Web;

/// <summary>
/// ADR-0094 — makes the light copies recordings are played from, one at a time, as people open recordings to listen. Looks
/// every five seconds, and makes every copy waiting before it sleeps again.
/// </summary>
public sealed class PlaybackCopyWorker(IPlaybackCopies copies, ILogger<PlaybackCopyWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
        do
        {
            try
            {
                while (await copies.MakeNextAsync(stoppingToken) && !stoppingToken.IsCancellationRequested) { }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception error)
            {
                logger.LogError(error, "Playback copy sweep failed");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
