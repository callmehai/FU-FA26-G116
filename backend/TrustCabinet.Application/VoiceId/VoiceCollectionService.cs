using System.Security.Cryptography;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TrustCabinet.Application.Abstractions;
using TrustCabinet.Application.Audit;
using TrustCabinet.Application.Notifications;
using TrustCabinet.Application.Transcription;
using TrustCabinet.Application.Users;
using TrustCabinet.Domain.Audit;
using TrustCabinet.Domain.Entities;
using TrustCabinet.Domain.Enums;
using TrustCabinet.Domain.VoiceId;

namespace TrustCabinet.Application.VoiceId;

/// <summary>
/// ADR-0071, ADR-0075 — a holder of <see cref="Capability.VoiceCollector"/> ("Thu giọng mẫu hộ", by default only Quản trị
/// viên) records a person's Voice ID samples for them, at any time, with no meeting. A meeting's Secretary has no part in
/// it any more: the meeting path of ADR-0060 was removed with the system roles Chủ toạ and Thư ký (ADR-0075).
///
/// Three locks keep this to people who trust the collector with their voice:
/// <list type="bullet">
/// <item>the capability, granted by an administrator and re-read from the database on every call (the endpoint's gate);</item>
/// <item>the person's standing consent, to notice 1.4 or later (ADR-0071, ADR-0073). ADR-0104: when they never had one (a new
/// account that never signed in), the collector's confirmation below also records their agreement to the current notice,
/// on their behalf. Anyone who once had a consent (to an older notice, withdrawn, or ended by a deactivation) has been
/// asked already and decides again themself;</item>
/// <item>the person agreed to this very take: the collector confirms it with each upload (<c>personAgreed</c>), the audit
/// row keeps the confirmation, and the person's notice says so, with the way to delete the sample or withdraw (ADR-0073).</item>
/// </list>
/// A sample is bound to the person and encrypted exactly as one they took themself; the collector sees, hears and deletes
/// every proxy sample of the person, each play is audited, and the person is told each time one is taken. Samples a
/// Secretary took in a meeting before ADR-0075 stay, listed with their meeting.
/// </summary>
public sealed class VoiceCollectionService(IVoiceIdRepository repository, INotificationRepository notifications,
    IUnitOfWork unitOfWork, IVoiceEmbedder embedder, IVoiceprintProtector protector, IAuditService audit, TimeProvider clock,
    ICallerAccountQuery callers, IOptions<VoiceIdOptions> options, ILogger<VoiceCollectionService> logger)
    : IVoiceCollectionService
{
    private const string NotificationTargetType = "VoiceSample";

    /// <summary>
    /// Ends the note the person gets for each proxy sample: the collector said they agreed to this take, and the person is
    /// the one who can tell whether that is true. Deleting is one click away, on their own page.
    /// </summary>
    private const string AskedNote = "Người thu đã xác nhận bạn đồng ý cho lần thu này. Nếu bạn không đồng ý, hãy xoá mẫu ở trang "
        + "Giọng nói của tôi.";

    /// <summary>
    /// ADR-0104, ADR-0107, ADR-0110: added while the person's consent is one a collector recorded for them: it is used
    /// straight away, waits for their own answer, and lapses, erasing the samples, when none comes in time.
    /// </summary>
    private static string AwaitingNote(DateTimeOffset confirmBy)
        => $" Người thu đã đồng ý điều khoản Voice ID thay bạn. Hãy xác nhận hoặc từ chối ở trang Giọng nói của tôi trước ngày "
            + $"{VoiceIdDates.Day(confirmBy)}. Giọng mẫu được dùng ngay; quá hạn chưa xác nhận hoặc từ chối thì mọi giọng mẫu "
            + "bị xoá.";

    public async Task<VoiceOutcome> GetPersonAsync(Guid actorId, Guid userId, CancellationToken ct = default)
    {
        try
        {
            return await ReadAsync(async token =>
            {
                if (await PersonAsync(userId, token) is not { } person) return new VoiceOutcome(VoiceFailure.NotFound);
                var consent = await repository.FindActiveConsentAsync(userId, false, token);
                var consented = consent is not null && VoiceIdRules.AllowsProxyCollection(consent.NoticeVersion);
                // ADR-0104: a person who never had a consent is agreed for by the collector with the take.
                var mayCollect = consented || await NeverConsentedAsync(userId, consent, token);
                var samples = await repository.ListProxySamplesAsync(userId, token);
                var settings = options.Value;
                return new(Data: new PersonVoiceCollectionView(userId, person.FullName, consented,
                    mayCollect && !VoiceIdRules.ProxyFull(samples), VoiceIdRules.MaxProxySamples,
                    VoiceIdRules.Purpose, settings.Controller,
                    [.. samples.Select(s => new ProxySampleView(s.Id, s.CreatedAt, s.SpeechMs, s.AudioCiphertext is not null,
                        s.MeetingId, s.Meeting?.Title, s.CollectedBy?.FullName ?? "",
                        VoiceIdRules.ExpiresAt(s, settings.SampleRetentionMonths)))],
                    consent is not null && VoiceIdRules.AwaitsConfirmation(consent), settings.SampleRetentionMonths,
                    settings.ProxyConfirmationDays));
            }, ct);
        }
        catch (PersistenceException ex)
        {
            logger.LogError(ex.InnerException ?? ex, "Failed to read proxy voice samples of {UserId}", userId);
            return new(VoiceFailure.ReadFailed);
        }
    }

    public async Task<VoiceOutcome> AddForPersonAsync(Guid actorId, Guid userId, Stream audio, string contentType,
        bool personAgreed, CancellationToken ct = default)
    {
        try
        {
            if (await ReadAsync(token => PersonAsync(userId, token), ct) is null) return new(VoiceFailure.NotFound);
            // Checked before the audio goes to the worker, then again under the lock before anything is kept.
            if (!await ReadAsync(async token => await MayCollectAsync(userId,
                    await repository.FindActiveConsentAsync(userId, false, token), token), ct))
                return new(VoiceFailure.NoConsent);
            // This take is recorded only when they said yes to it, now; the same yes is their consent when they had none.
            if (!personAgreed) return new(VoiceFailure.NotConfirmed);
            if (VoiceIdRules.ProxyFull(await ReadAsync(token => repository.ListProxySamplesAsync(userId, token), ct)))
                return new(VoiceFailure.LimitReached);
        }
        catch (PersistenceException ex)
        {
            logger.LogError(ex.InnerException ?? ex, "Failed to read proxy voice samples of {UserId}", userId);
            return new(VoiceFailure.SaveFailed);
        }

        using var copy = new MemoryStream();
        await audio.CopyToAsync(copy, ct);
        var recorded = copy.ToArray();
        SpeechEmbedding embedding;
        try
        {
            copy.Position = 0;
            embedding = await embedder.EmbedAsync(copy, contentType, ct);
        }
        catch (VoiceSampleRejectedException rejected)
        {
            return new(VoiceFailure.Rejected, Reason: rejected.Reason, Errors: new Dictionary<string, string[]>
            {
                ["file"] = [VoiceIdRules.RejectionMessage(rejected.Reason)],
            });
        }
        catch (SpeechEngineException ex)
        {
            logger.LogWarning(ex, "Speech worker could not embed a sample collected for {UserId}", userId);
            return new(VoiceFailure.EngineUnavailable);
        }

        try
        {
            try
            {
                return await StoreAsync();
            }
            catch (UniqueConflictException)
            {
                // ADR-0104: the person agreed (on their page, or through another collector) while this take was being
                // embedded, and both inserted a consent; the unique index kept theirs. Store the take under it, from a clean
                // slate: the rolled-back consent and sample are still staged.
                unitOfWork.DiscardChanges();
                return await StoreAsync();
            }
        }
        catch (PersistenceException ex)
        {
            logger.LogError(ex.InnerException ?? ex, "Failed to store a voice sample collected for {UserId}", userId);
            return new(VoiceFailure.SaveFailed);
        }

        Task<VoiceOutcome> StoreAsync() => unitOfWork.ExecuteAsync(async token =>
            {
                // The person's row first, as a deactivation takes it (then their consent): one that is deactivating waits
                // for this take, then ends the consent and erases it; one already deactivated is not found.
                if (!await repository.LockActivePersonAsync(userId, token)) return new VoiceOutcome(VoiceFailure.NotFound);
                // The same row lock a withdrawal takes: a sample is never kept after the person said no.
                var consent = await repository.FindActiveConsentAsync(userId, true, token);
                if (!await MayCollectAsync(userId, consent, token)) return new(VoiceFailure.NoConsent);
                if (VoiceIdRules.ProxyFull(await repository.ListProxySamplesAsync(userId, token)))
                    return new(VoiceFailure.LimitReached);
                var now = clock.GetUtcNow();
                var consentedFor = consent is null;
                var standing = consent ?? await ConsentForAsync(actorId, userId, now, token);
                var id = Guid.CreateVersion7();
                var sample = new VoiceSample
                {
                    Id = id, UserId = userId, ConsentId = standing.Id, EmbeddingModel = embedding.Model,
                    Ciphertext = protector.Protect(embedding.Embedding, userId, id, embedding.Model),
                    SpeechMs = embedding.SpeechMs,
                    AudioCiphertext = protector.ProtectAudio(recorded, userId, id), AudioContentType = contentType,
                    CollectedById = actorId, MeetingId = null, CreatedAt = now, UpdatedAt = now,
                };
                repository.Add(sample);
                var awaiting = VoiceIdRules.AwaitsConfirmation(standing);
                var collector = (await callers.FindByIdAsync(actorId, token))?.FullName ?? "Người thu hộ";
                notifications.Add(new Notification
                {
                    Id = Guid.CreateVersion7(), UserId = userId, Type = NotificationType.VoiceSampleCollected,
                    Title = "Quản trị viên đã thu giọng mẫu của bạn",
                    Body = Clip($"{collector} đã thu giọng mẫu Voice ID của bạn. "
                        + AskedNote
                        + (awaiting ? AwaitingNote(VoiceIdRules.ConfirmBy(standing, options.Value.ProxyConfirmationDays)) : "")),
                    TargetType = NotificationTargetType, TargetId = id, CreatedAt = now, UpdatedAt = now,
                });
                await audit.RecordAsync(AuditActions.VoiceSampleAdded, AuditActions.VoiceSampleObjectType, id, actorId,
                    new { scope = "proxy", userId, meetingId = (Guid?)null, embedding.Model, embedding.SpeechMs, personAgreed,
                        consentedFor }, token);
                await unitOfWork.SaveChangesAsync(token);
                return new VoiceOutcome(Data: new ProxySampleView(id, now, embedding.SpeechMs, true, null, null, collector,
                    VoiceIdRules.ExpiresAt(sample, options.Value.SampleRetentionMonths)));
            }, TransactionMode.ReadCommitted, ct);
    }

    public async Task<VoiceSampleAudio?> PersonAudioAsync(Guid actorId, Guid userId, Guid sampleId, CancellationToken ct = default)
    {
        var sample = await ReadAsync(async token => await PersonAsync(userId, token) is null ? null
            : await repository.FindProxySampleAsync(userId, sampleId, false, token), ct);
        if (sample?.AudioCiphertext is null || sample.AudioContentType is null) return null;
        byte[] bytes;
        try
        {
            bytes = protector.UnprotectAudio(sample.AudioCiphertext, sample.UserId, sample.Id);
        }
        catch (CryptographicException ex)
        {
            logger.LogWarning(ex, "Audio of voice sample {SampleId} could not be decrypted", sampleId);
            return null;
        }
        // Someone else's biometric sample heard: on the record before a byte leaves.
        await audit.RecordAsync(AuditActions.VoiceSamplePlayed, AuditActions.VoiceSampleObjectType, sampleId, actorId,
            new { userId, sample.MeetingId }, ct);
        await unitOfWork.SaveChangesAsync(ct);
        return new(bytes, sample.AudioContentType);
    }

    public async Task<VoiceOutcome> DeletePersonSampleAsync(Guid actorId, Guid userId, Guid sampleId, CancellationToken ct = default)
    {
        try
        {
            return await ReadAsync(async token =>
            {
                if (await PersonAsync(userId, token) is null) return new VoiceOutcome(VoiceFailure.NotFound);
                // The person's own sample, or one of someone else, is answered exactly like one that does not exist.
                if (await repository.FindProxySampleAsync(userId, sampleId, true, token) is not { } sample)
                    return new(VoiceFailure.NotFound);
                repository.Remove(sample);
                await audit.RecordAsync(AuditActions.VoiceSampleDeleted, AuditActions.VoiceSampleObjectType, sampleId, actorId,
                    new { scope = "proxy", userId, sample.MeetingId, sample.CollectedById }, token);
                await unitOfWork.SaveChangesAsync(token);
                return new(Data: new { id = sampleId });
            }, ct);
        }
        catch (PersistenceException ex)
        {
            logger.LogError(ex.InnerException ?? ex, "Failed to delete voice sample {SampleId}", sampleId);
            return new(VoiceFailure.SaveFailed);
        }
    }

    /// <summary>A standing consent to 1.4 or later, or none ever (ADR-0104: the collector agrees for them with the take).</summary>
    private async Task<bool> MayCollectAsync(Guid userId, VoiceConsent? active, CancellationToken ct)
        => active is not null ? VoiceIdRules.AllowsProxyCollection(active.NoticeVersion)
            : await NeverConsentedAsync(userId, active, ct);

    private async Task<bool> NeverConsentedAsync(Guid userId, VoiceConsent? active, CancellationToken ct)
        => active is null && !await repository.HasAnyConsentAsync(userId, ct);

    /// <summary>
    /// ADR-0104 — the collector, having asked a person who never had a consent, records their agreement to the current
    /// notice for them. Audited under the collector, with <c>onBehalf</c>, so the record shows who confirmed it. ADR-0107:
    /// it is provisional: the person confirms or refuses it themself, and it lapses unconfirmed after
    /// <see cref="VoiceIdOptions.ProxyConfirmationDays"/>.
    /// </summary>
    private async Task<VoiceConsent> ConsentForAsync(Guid actorId, Guid userId, DateTimeOffset now, CancellationToken ct)
    {
        var consent = new VoiceConsent
        {
            UserId = userId, GrantedAt = now, NoticeVersion = VoiceIdRules.NoticeVersion, Purpose = VoiceIdRules.Purpose,
            // ADR-0107: provisional until the person confirms it; their samples are not matched meanwhile.
            GrantedById = actorId, CreatedAt = now, UpdatedAt = now,
        };
        repository.Add(consent);
        await audit.RecordAsync(AuditActions.VoiceConsentGranted, AuditActions.VoiceConsentObjectType, consent.Id, actorId,
            new { userId, consent.NoticeVersion, consent.Purpose, onBehalf = true }, ct);
        return consent;
    }

    /// <summary>The person, when their account exists and is active; a deactivated one has no Voice ID left (ADR-0049).</summary>
    private async Task<User?> PersonAsync(Guid userId, CancellationToken ct)
        => await callers.FindByIdAsync(userId, ct) is { IsActive: true } user ? user : null;

    /// <summary>
    /// Storage calls outside a transaction (reads, and the few writes that never had one): run as they are, only their
    /// failures translated.
    /// </summary>
    private Task<T> ReadAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken ct)
        => unitOfWork.ExecuteAsync(work, TransactionMode.None, ct);

    private static string Clip(string body) => body.Length <= 2000 ? body : body[..2000];
}
