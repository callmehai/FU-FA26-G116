using TrustCabinet.Domain.Entities.Common;

namespace TrustCabinet.Domain.Entities;

/// <summary>
/// A person's consent to Voice ID (SCRUM-35): the system may keep their voice samples and use them to suggest
/// their name for a voice in the meetings they attend.
///
/// A voice used to recognise someone is biometric data — sensitive personal data under Luật BVDLCN 91/2025/QH15
/// and Nghị định 356/2025/NĐ-CP. So the consent is its own record, separate from consent to being recorded,
/// given by the person themself, with the notice they read and the purpose they agreed to stored next to it. One exception
/// (ADR-0104): for a person who never had a consent, a holder of "Thu giọng mẫu hộ" who asked them records it with a take;
/// the audit row names that collector (<c>onBehalf</c>). ADR-0107: such a consent is provisional (<see cref="GrantedById"/>
/// set, <see cref="ConfirmedAt"/> null) until the person confirms it themself, and it ends, erasing the samples, when they
/// refuse or let the confirmation period pass. ADR-0110: the samples are matched meanwhile like any other.
/// Withdrawing it is final for that row and erases every sample taken under it; agreeing again creates a new row.
///
/// One consent covers both sets of samples a person can hold (ADR-0060): the ones they record themself and the ones the
/// Secretary of a meeting they attend records for them on the room's mic (ADR-0060). Withdrawing it erases both.
/// </summary>
public class VoiceConsent : Entity
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    public DateTimeOffset GrantedAt { get; set; }

    /// <summary>Which wording of the notice was shown, so a later change of wording does not rewrite what was agreed.</summary>
    public required string NoticeVersion { get; set; }

    public required string Purpose { get; set; }

    /// <summary>
    /// ADR-0104, ADR-0107: the holder of "Thu giọng mẫu hộ" who recorded this consent for the person with a take; null when
    /// the person agreed themself.
    /// </summary>
    public Guid? GrantedById { get; set; }
    public User? GrantedBy { get; set; }

    /// <summary>
    /// ADR-0107: when the person confirmed, themself, a consent <see cref="GrantedById"/> recorded for them. Null for a
    /// consent they gave themself, and while an on-behalf one still awaits them.
    /// </summary>
    public DateTimeOffset? ConfirmedAt { get; set; }

    /// <summary>Null while the consent stands. Set once; a withdrawn consent is never revived.</summary>
    public DateTimeOffset? WithdrawnAt { get; set; }
}
