using TrustCabinet.Application.Abstractions;
using TrustCabinet.Application.Audit;
using TrustCabinet.Domain.Audit;
using TrustCabinet.Domain.Entities;

namespace TrustCabinet.Application.VoiceId;

/// <summary>
/// SCRUM-35 — the one way a person's Voice ID ends, whoever ends it. Takes the consent row for update, the lock a new
/// sample and a running transcription's matching also take, so nothing about the person is stored after it. One consent
/// covers both sets of samples, so both go: the ones the person recorded and the ones Secretaries recorded (ADR-0060).
/// ADR-0107: also the way an on-behalf consent ends when the person refuses it or lets the confirmation period pass.
/// </summary>
public sealed class VoiceIdErasure(IVoiceIdRepository repository, IUnitOfWork unitOfWork, IAuditService audit, TimeProvider clock) : IVoiceIdErasure
{
    public async Task<bool> EndAsync(Guid userId, Guid? actorId, VoiceIdEndReason reason, CancellationToken ct)
    {
        var consent = await repository.FindActiveConsentAsync(userId, true, ct);
        if (consent is null) return false;
        var now = clock.GetUtcNow();
        var erased = await repository.DeleteSamplesAsync(consent.Id, ct);
        var suggestions = await repository.ClearSuggestionsAsync(userId, now, ct);
        consent.WithdrawnAt = now;
        consent.UpdatedAt = now;
        await audit.RecordAsync(AuditActions.VoiceConsentWithdrawn, AuditActions.VoiceConsentObjectType, consent.Id, actorId,
            new
            {
                reason = reason switch
                {
                    VoiceIdEndReason.AccountDeactivated => "accountDeactivated",
                    VoiceIdEndReason.Refused => "refused",
                    VoiceIdEndReason.Unconfirmed => "unconfirmed",
                    _ => "withdrawn",
                },
                userId, erasedSamples = erased, clearedSuggestions = suggestions,
            }, ct);
        await unitOfWork.SaveChangesAsync(ct);
        return true;
    }
}
