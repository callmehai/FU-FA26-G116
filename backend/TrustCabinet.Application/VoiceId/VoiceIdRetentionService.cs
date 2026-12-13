using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TrustCabinet.Application.Abstractions;
using TrustCabinet.Application.Audit;
using TrustCabinet.Application.Notifications;
using TrustCabinet.Domain.Audit;
using TrustCabinet.Domain.Entities;
using TrustCabinet.Domain.Enums;
using TrustCabinet.Domain.VoiceId;

namespace TrustCabinet.Application.VoiceId;

/// <summary>What one run of the Voice ID retention job did.</summary>
public sealed record VoiceIdRetentionRun(int LapsedConsents, int ExpiredSamples, int WarnedPeople);

/// <summary>ADR-0107 — the Voice ID retention job, run by a worker every <see cref="VoiceIdOptions.RetentionIntervalMinutes"/>.</summary>
public interface IVoiceIdRetentionService
{
    Task<VoiceIdRetentionRun> RunAsync(CancellationToken ct = default);
}

/// <summary>
/// ADR-0107 (PO 12/12/2026) — keeps a voice no longer than its purpose needs (Luật 91/2025/QH15):
/// <list type="bullet">
/// <item>a consent a collector recorded for the person (ADR-0104) that the person has not confirmed within
/// <see cref="VoiceIdOptions.ProxyConfirmationDays"/> ends, erasing its samples, by the same path as a withdrawal;</item>
/// <item>a sample, recorded by the person or for them, is deleted <see cref="VoiceIdOptions.SampleRetentionMonths"/> after
/// it was recorded; the consent stays, so the person records new ones;</item>
/// <item><see cref="VoiceIdOptions.ExpiryWarningDays"/> before that, the person is asked once to record new ones.</item>
/// </list>
/// Each person is handled in a transaction of their own, under the lock on their consent row that a withdrawal, a new
/// sample and a transcription's matching take, and each deletion is audited and told to the person in the app.
/// </summary>
public sealed class VoiceIdRetentionService(IVoiceIdRepository repository, IVoiceIdErasure erasure,
    INotificationRepository notifications, IUnitOfWork unitOfWork, IAuditService audit, TimeProvider clock,
    IOptions<VoiceIdOptions> options, ILogger<VoiceIdRetentionService> logger) : IVoiceIdRetentionService
{
    /// <summary>Opens "Giọng nói của tôi"; the id is the person's own, checked when the notification is opened.</summary>
    public const string NotificationTargetType = "VoiceId";

    public async Task<VoiceIdRetentionRun> RunAsync(CancellationToken ct = default)
    {
        var lapsed = await Safely("unconfirmed on-behalf consents", () => EndUnconfirmedAsync(ct), ct);
        var expired = await Safely("expired samples", () => DeleteExpiredAsync(ct), ct);
        var warned = await Safely("expiry warnings", () => WarnExpiringAsync(ct), ct);
        return new(lapsed, expired, warned);
    }

    private async Task<int> Safely(string rule, Func<Task<int>> run, CancellationToken ct)
    {
        try
        {
            return await run();
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogError(ex is PersistenceException { InnerException: { } inner } ? inner : ex,
                "Voice ID retention rule {Rule} failed", rule);
            unitOfWork.DiscardChanges();
            return 0;
        }
    }

    /// <summary>ADR-0107 A: an on-behalf consent unanswered for the confirmation period ends; the person is told.</summary>
    public async Task<int> EndUnconfirmedAsync(CancellationToken ct = default)
    {
        var days = options.Value.ProxyConfirmationDays;
        var now = clock.GetUtcNow();
        var ended = 0;
        foreach (var candidate in await Read(token => repository.ListAwaitingConfirmationAsync(now.AddDays(-days), token), ct))
        {
            var done = await unitOfWork.ExecuteAsync(async token =>
            {
                // Read again under the lock: the person may have confirmed or refused since the list was read.
                var consent = await repository.FindActiveConsentAsync(candidate.UserId, true, token);
                if (consent is null || consent.Id != candidate.Id || !VoiceIdRules.AwaitsConfirmation(consent)
                    || VoiceIdRules.ConfirmBy(consent, days) > now)
                    return false;
                Notify(consent.UserId, NotificationType.VoiceConsentLapsed, "Giọng mẫu thu hộ đã bị xoá",
                    $"Bạn chưa xác nhận đồng ý Voice ID mà người thu hộ đã ghi nhận thay bạn trong {days} ngày, nên mọi giọng "
                    + "mẫu của bạn đã bị xoá. Muốn dùng Voice ID, hãy tự đồng ý ở trang Giọng nói của tôi.", now);
                // A withdrawal's path (ADR-0027, ADR-0049): samples, suggestions and the consent, audited with the reason.
                return await erasure.EndAsync(consent.UserId, null, VoiceIdEndReason.Unconfirmed, token);
            }, TransactionMode.ReadCommitted, ct);
            if (done) ended++;
        }
        return ended;
    }

    /// <summary>ADR-0107 B: samples past their retention period are deleted, one audit row each; the person is told.</summary>
    public async Task<int> DeleteExpiredAsync(CancellationToken ct = default)
    {
        var months = options.Value.SampleRetentionMonths;
        var now = clock.GetUtcNow();
        var deleted = 0;
        var due = await Read(token => repository.ListSampleStampsAsync(Bound(now, months), null, token), ct);
        foreach (var userId in due.Where(s => Expired(s, now, months)).Select(s => s.UserId).Distinct())
        {
            deleted += await unitOfWork.ExecuteAsync(async token =>
            {
                // The withdrawal's lock: a transcription matching against these samples finishes first, or never sees them.
                await repository.FindActiveConsentAsync(userId, true, token);
                var expired = (await repository.ListSampleStampsAsync(Bound(now, months), userId, token))
                    .Where(s => Expired(s, now, months)).ToList();
                if (expired.Count == 0) return 0;
                var removed = await repository.DeleteSamplesAsync(userId, [.. expired.Select(s => s.Id)], token);
                foreach (var sample in expired)
                    await audit.RecordAsync(AuditActions.VoiceSampleDeleted, AuditActions.VoiceSampleObjectType, sample.Id, null,
                        new
                        {
                            reason = "expired", userId, recordedAt = sample.CreatedAt, retentionMonths = months,
                            scope = sample.CollectedById is null ? "self" : "proxy", sample.CollectedById,
                        }, token);
                Notify(userId, NotificationType.VoiceSampleExpired, "Giọng mẫu Voice ID đã hết hạn",
                    $"{expired.Count} giọng mẫu của bạn đã lưu đủ {months} tháng nên đã bị xoá. Hãy thu giọng mẫu mới ở trang "
                    + "Giọng nói của tôi để hệ thống tiếp tục nhận ra bạn.", now);
                await unitOfWork.SaveChangesAsync(token);
                return removed;
            }, TransactionMode.ReadCommitted, ct);
        }
        return deleted;
    }

    /// <summary>ADR-0107 B: once per sample, the person is asked to record new ones before theirs expire.</summary>
    public async Task<int> WarnExpiringAsync(CancellationToken ct = default)
    {
        var settings = options.Value;
        var now = clock.GetUtcNow();
        var horizon = now.AddDays(settings.ExpiryWarningDays);
        var warned = 0;
        var soon = (await Read(token => repository.ListSampleStampsAsync(Bound(horizon, settings.SampleRetentionMonths), null, token), ct))
            .Where(s => s.ExpiryWarnedAt is null && !Expired(s, now, settings.SampleRetentionMonths)
                && VoiceIdRules.ExpiresAt(s.CreatedAt, settings.SampleRetentionMonths) <= horizon)
            .ToList();
        foreach (var group in soon.GroupBy(s => s.UserId))
        {
            var told = await unitOfWork.ExecuteAsync(async token =>
            {
                // Only rows still unwarned count, so two runs at once tell the person once.
                if (await repository.MarkExpiryWarnedAsync([.. group.Select(s => s.Id)], now, token) == 0) return false;
                var first = group.Min(s => VoiceIdRules.ExpiresAt(s.CreatedAt, settings.SampleRetentionMonths));
                Notify(group.Key, NotificationType.VoiceSampleExpiring, "Giọng mẫu Voice ID sắp hết hạn",
                    $"{group.Count()} giọng mẫu của bạn sẽ bị xoá từ ngày {VoiceIdDates.Day(first)} vì mỗi giọng mẫu chỉ lưu "
                    + $"{settings.SampleRetentionMonths} tháng. Hãy thu giọng mẫu mới ở trang Giọng nói của tôi.", now);
                await unitOfWork.SaveChangesAsync(token);
                return true;
            }, TransactionMode.ReadCommitted, ct);
            if (told) warned++;
        }
        return warned;
    }

    private static bool Expired(VoiceSampleStamp sample, DateTimeOffset now, int months)
        => VoiceIdRules.ExpiresAt(sample.CreatedAt, months) <= now;

    /// <summary>
    /// A bound on the recording time of every sample expiring by <paramref name="at"/>, a few days generous: going back a
    /// month and forward again does not always land on the same day (31 March, 30 April). The exact test is
    /// <see cref="VoiceIdRules.ExpiresAt(DateTimeOffset, int)"/>.
    /// </summary>
    private static DateTimeOffset Bound(DateTimeOffset at, int months) => at.AddMonths(-months).AddDays(4);

    private void Notify(Guid userId, NotificationType type, string title, string body, DateTimeOffset now)
        => notifications.Add(new Notification
        {
            Id = Guid.CreateVersion7(), UserId = userId, Type = type, Title = title, Body = body,
            TargetType = NotificationTargetType, TargetId = userId, CreatedAt = now, UpdatedAt = now,
        });

    private Task<T> Read<T>(Func<CancellationToken, Task<T>> work, CancellationToken ct)
        => unitOfWork.ExecuteAsync(work, TransactionMode.None, ct);
}
