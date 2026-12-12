using TrustCabinet.Domain.Entities;

namespace TrustCabinet.Domain.VoiceId;

public static class VoiceIdRules
{
    /// <summary>
    /// Bump when the wording below changes: consent is to the words a person actually read. 1.1 (ADR-0042): the sample
    /// recording is kept too, encrypted, for its owner to hear back. A sample's audio is kept only under a consent to
    /// 1.1 or later; a person who agreed to 1.0 renews to have it kept. 1.2 (ADR-0048): the machine fills in the name
    /// on a sure match (ADR-0045), only for a person whose consent is to 1.2 or later; for the others it still only
    /// suggests. 1.3 (ADR-0060): the same consent lets the Secretary of a meeting the person attends record their samples
    /// on the room's mic (ADR-0060); a person who agreed to an earlier notice renews before a Secretary can. 1.4
    /// (ADR-0071): anyone an administrator gave "Thu giọng mẫu hộ" may record them at any time, with no meeting; a person
    /// who agreed to 1.3 is still recorded in their meetings, and renews before anyone can outside them. 1.5 (ADR-0075):
    /// a meeting's Secretary no longer records anyone; only a holder of "Thu giọng mẫu hộ" does, asking the person before
    /// each take (ADR-0073). Narrower than 1.4, so a consent to 1.4 still allows proxy samples (<see cref="ProxyNoticeVersion"/>).
    /// 1.6 (ADR-0107): the notice says how long a sample is kept (at most six months, then deleted, with a warning before)
    /// and that a consent a collector recorded for the person waits for the person's own confirmation. Both apply to every
    /// consent whatever its version: they only keep less, for less long. 1.7 (ADR-0110): a consent a collector recorded
    /// for the person is used straight away; the person's confirmation only stops it being deleted after the period.
    /// </summary>
    public const string NoticeVersion = "1.7";

    /// <summary>The first notice under which a sample's recording is kept.</summary>
    public const string AudioNoticeVersion = "1.1";

    /// <summary>The first notice under which the machine names a sure match by itself.</summary>
    public const string AutoAssignNoticeVersion = "1.2";

    /// <summary>The first notice that named a meeting's Secretary recording the person's samples (ADR-0060). History only:
    /// since 2026-11-22 no proxy sample is taken under it, see <see cref="ProxyNoticeVersion"/>.</summary>
    public const string CollectionNoticeVersion = "1.3";

    /// <summary>
    /// The first notice under which anyone may record the person's samples for them (ADR-0071), in a meeting or not. One
    /// rule for every proxy sample (2026-11-22, Lộc's report of 21/11): before it a person who agreed to 1.3 was refused
    /// on the users screen ("has not agreed to the new terms") yet recorded from the meeting screen, which read as a way
    /// round the consent step. They renew once, on their own "Giọng nói của tôi" page, like every notice bump before.
    /// </summary>
    public const string ProxyNoticeVersion = "1.4";

    public static bool AllowsProxyCollection(string noticeVersion)
        => string.CompareOrdinal(noticeVersion, ProxyNoticeVersion) >= 0;

    /// <summary>
    /// ADR-0107: a consent a collector recorded for the person (ADR-0104) that the person has not yet confirmed themself.
    /// It ends, erasing its samples, when the person refuses or lets the period pass. ADR-0110: its samples are matched
    /// meanwhile like any other.
    /// </summary>
    public static bool AwaitsConfirmation(VoiceConsent consent)
        => consent.GrantedById is not null && consent.ConfirmedAt is null && consent.WithdrawnAt is null;

    /// <summary>
    /// The samples of a consent still standing name their owner. ADR-0110 (PO, 12/12/2026) reverses ADR-0107 point 1: an
    /// on-behalf consent that waits for the person's confirmation is used straight away too; what the confirmation decides
    /// is only whether it is deleted after <c>VoiceId:ProxyConfirmationDays</c>.
    /// </summary>
    public static bool UsableForMatching(VoiceConsent consent) => consent.WithdrawnAt is null;

    /// <summary>ADR-0107: the end of the period an on-behalf consent waits for the person's confirmation.</summary>
    public static DateTimeOffset ConfirmBy(VoiceConsent consent, int confirmationDays) => consent.GrantedAt.AddDays(confirmationDays);

    /// <summary>ADR-0107: when a sample is deleted, whoever recorded it: a voice changes, and is kept no longer than needed.</summary>
    public static DateTimeOffset ExpiresAt(VoiceSample sample, int retentionMonths) => ExpiresAt(sample.CreatedAt, retentionMonths);

    public static DateTimeOffset ExpiresAt(DateTimeOffset recordedAt, int retentionMonths) => recordedAt.AddMonths(retentionMonths);

    public const string Purpose =
        "Nhận ra người phát biểu trong bản gỡ băng của các cuộc họp tôi tham dự (gợi ý tên, tự điền tên khi giọng khớp "
        + "rõ), để Thư ký lập biên bản. Giọng mẫu do tôi tự thu, hoặc do người được quản trị viên giao quyền \"Thu giọng mẫu "
        + "hộ\" thu bất kỳ lúc nào sau khi hỏi ý tôi.";

    public const int MaxSamples = 5;
    /// <summary>
    /// Proxy samples that may be kept for one person, whoever collects them: 5, as many as the person may record
    /// themselves (Lộc 23/11/2026; was 50 since PO 2026-11-21). ADR-0075 dropped the per-collector share.
    /// </summary>
    public const int MaxProxySamples = 5;

    /// <summary>True when no more proxy samples may be kept for the person.</summary>
    public static bool ProxyFull(IReadOnlyCollection<VoiceSample> proxySamples) => proxySamples.Count >= MaxProxySamples;
    public const int MaxSampleBytes = 10 * 1024 * 1024;

    public static string RejectionMessage(string reason) => reason switch
    {
        "too_short" => "Giọng mẫu quá ngắn — cần ít nhất 6 giây có tiếng nói. Hãy đọc hết đoạn văn mẫu.",
        "too_quiet" => "Tiếng quá nhỏ — hãy nói to hơn hoặc ngồi gần micro hơn.",
        "clipped" => "Tiếng bị rè vì quá to — hãy để micro xa hơn một chút.",
        "multiple_speakers" => "Nghe như có hơn một người nói — hãy ghi ở nơi yên tĩnh, chỉ mình bạn nói.",
        "too_long" => "Giọng mẫu quá dài — tối đa 60 giây.",
        "unreadable_audio" => "Không đọc được tệp âm thanh.",
        _ => "Giọng mẫu chưa đạt. Hãy ghi lại.",
    };
}
