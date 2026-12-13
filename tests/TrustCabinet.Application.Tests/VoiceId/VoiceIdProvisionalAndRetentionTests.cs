using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using TrustCabinet.Application.Abstractions;
using TrustCabinet.Application.Tests.Fakes;
using TrustCabinet.Application.VoiceId;
using TrustCabinet.Domain.Audit;
using TrustCabinet.Domain.Entities;
using TrustCabinet.Domain.Enums;
using TrustCabinet.Domain.VoiceId;

namespace TrustCabinet.Application.Tests.VoiceId;

/// <summary>
/// ADR-0107 (PO 12/12/2026) — a consent a collector recorded for a person waits for the person's own answer, and every
/// sample is kept for a limited time: confirmed, refused, lapsed after 30 days, expired after 6 months, warned 14 days
/// before.
/// </summary>
public sealed class VoiceIdProvisionalAndRetentionTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 12, 8, 0, 0, TimeSpan.Zero);

    private readonly Guid _person = Guid.CreateVersion7();
    private readonly Guid _collector = Guid.CreateVersion7();
    private readonly FakeVoiceIdRepository _repository = new();
    private readonly FakeNotificationRepository _notifications = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeAuditService _audit = new();
    private readonly ManualClock _clock = new(Now);
    private readonly VoiceIdOptions _options = new() { Controller = "Nhóm vận hành" };

    private VoiceIdService Person() => new(_repository, _unitOfWork, Erasure(), new FakeVoiceEmbedder(),
        new FakeVoiceprintProtector(), _audit, _clock, Options.Create(_options), NullLogger<VoiceIdService>.Instance);

    private VoiceIdRetentionService Retention() => new(_repository, Erasure(), _notifications, _unitOfWork, _audit, _clock,
        Options.Create(_options), NullLogger<VoiceIdRetentionService>.Instance);

    private VoiceIdErasure Erasure() => new(_repository, _unitOfWork, _audit, _clock);

    private VoiceConsent OnBehalf(DateTimeOffset grantedAt, DateTimeOffset? confirmedAt = null)
    {
        var consent = new VoiceConsent
        {
            UserId = _person, GrantedAt = grantedAt, NoticeVersion = "1.5", Purpose = VoiceIdRules.Purpose,
            GrantedById = _collector, ConfirmedAt = confirmedAt, CreatedAt = grantedAt, UpdatedAt = grantedAt,
        };
        _repository.Consents.Add(consent);
        return consent;
    }

    private VoiceConsent OwnConsent()
    {
        var consent = new VoiceConsent
        {
            UserId = _person, GrantedAt = Now.AddYears(-1), NoticeVersion = VoiceIdRules.NoticeVersion, Purpose = VoiceIdRules.Purpose,
        };
        _repository.Consents.Add(consent);
        return consent;
    }

    private VoiceSample Sample(VoiceConsent consent, DateTimeOffset recordedAt, Guid? collector = null)
    {
        var sample = new VoiceSample
        {
            UserId = _person, ConsentId = consent.Id, EmbeddingModel = "test-model", Ciphertext = [0xE0],
            CollectedById = collector, CreatedAt = recordedAt, UpdatedAt = recordedAt,
            CollectedBy = collector is { } id ? new User { Id = id, FullName = "Người thu", Email = "t@x.local" } : null,
        };
        _repository.Samples.Add(sample);
        return sample;
    }

    [Fact]
    public void Samples_of_an_on_behalf_consent_are_matched_before_and_after_it_is_confirmed_and_never_once_withdrawn()
    {
        // ADR-0110: the confirmation only decides whether the consent lapses after the period, not whether it is used.
        var consent = OnBehalf(Now.AddDays(-1));
        Assert.True(VoiceIdRules.AwaitsConfirmation(consent));
        Assert.True(VoiceIdRules.UsableForMatching(consent));

        consent.ConfirmedAt = Now;

        Assert.False(VoiceIdRules.AwaitsConfirmation(consent));
        Assert.True(VoiceIdRules.UsableForMatching(consent));
        Assert.True(VoiceIdRules.UsableForMatching(OwnConsentFor(Guid.CreateVersion7())));

        consent.WithdrawnAt = Now;
        Assert.False(VoiceIdRules.UsableForMatching(consent));
    }

    private static VoiceConsent OwnConsentFor(Guid userId)
        => new() { UserId = userId, GrantedAt = Now, NoticeVersion = VoiceIdRules.NoticeVersion, Purpose = VoiceIdRules.Purpose };

    [Fact]
    public async Task The_person_is_asked_while_the_period_runs_with_who_recorded_them_and_until_when()
    {
        var consent = OnBehalf(Now.AddDays(-3));
        _repository.Samples.Add(new VoiceSample
        {
            UserId = _person, ConsentId = consent.Id, EmbeddingModel = "test-model", Ciphertext = [0xE0],
            CollectedById = _collector, CollectedBy = new User { Id = _collector, FullName = "Người thu", Email = "t@x.local" },
            CreatedAt = Now.AddDays(-3),
        });

        var view = Assert.IsType<VoiceConfirmationView>((await Person().GetConfirmationAsync(_person)).Data);

        Assert.True(view.Pending);
        Assert.Equal(Now.AddDays(27), view.ConfirmBy);
        Assert.Equal((1, "Người thu"), (view.SampleCount, Assert.Single(view.CollectedBy)));
        Assert.Equal((VoiceIdRules.NoticeVersion, 6, 30), (view.NoticeVersion, view.RetentionMonths, view.ConfirmationDays));
        var profile = Assert.IsType<VoiceProfile>((await Person().GetAsync(_person)).Data);
        Assert.True(profile.Consent!.AwaitsConfirmation);
    }

    [Fact]
    public async Task A_consent_the_person_gave_themself_asks_nothing()
    {
        OwnConsent();

        var view = Assert.IsType<VoiceConfirmationView>((await Person().GetConfirmationAsync(_person)).Data);

        Assert.False(view.Pending);
        Assert.Equal(0, view.SampleCount);
    }

    [Fact]
    public async Task Confirming_keeps_the_samples_renews_the_notice_and_is_audited_under_the_lock()
    {
        var consent = OnBehalf(Now.AddDays(-2));
        Sample(consent, Now.AddDays(-2), _collector);

        var outcome = await Person().ConfirmAsync(_person, VoiceIdRules.NoticeVersion);

        Assert.Equal(VoiceFailure.None, outcome.Failure);
        Assert.Single(_repository.Samples);
        Assert.Equal((Now, VoiceIdRules.NoticeVersion, (DateTimeOffset?)null), (consent.ConfirmedAt, consent.NoticeVersion, consent.WithdrawnAt));
        Assert.True(VoiceIdRules.UsableForMatching(consent));
        Assert.Equal([$"lock consent {_person}"], _repository.Steps);
        Assert.Equal([AuditActions.VoiceConsentConfirmed], _audit.Actions);
        Assert.Contains($"grantedById = {_collector}", _audit.Details[0]?.ToString());
        Assert.Equal(((Guid?)consent.Id, (Guid?)_person), _audit.Subjects[0]);
        Assert.Equal((1, 1), (_unitOfWork.Commits, _unitOfWork.Saves));
        Assert.False(Assert.IsType<VoiceProfile>(outcome.Data).Consent!.AwaitsConfirmation);
    }

    [Fact]
    public async Task Confirming_an_older_wording_than_the_one_shown_is_refused()
    {
        OnBehalf(Now.AddDays(-2));

        Assert.Equal(VoiceFailure.Invalid, (await Person().ConfirmAsync(_person, "1.5")).Failure);
        Assert.Empty(_audit.Actions);
    }

    [Fact]
    public async Task Agreeing_on_the_persons_own_page_confirms_an_on_behalf_consent_too()
    {
        var consent = OnBehalf(Now.AddDays(-2));

        Assert.Equal(VoiceFailure.None, (await Person().GrantAsync(_person, VoiceIdRules.NoticeVersion)).Failure);

        Assert.Equal(Now, consent.ConfirmedAt);
        Assert.Single(_repository.Consents);
        Assert.Equal([AuditActions.VoiceConsentConfirmed], _audit.Actions);
    }

    [Fact]
    public async Task Refusing_erases_every_sample_by_the_withdrawal_path_in_one_transaction()
    {
        var consent = OnBehalf(Now.AddDays(-2));
        Sample(consent, Now.AddDays(-2), _collector);
        Sample(consent, Now.AddDays(-1), _collector);

        var outcome = await Person().RefuseAsync(_person);

        Assert.Equal(VoiceFailure.None, outcome.Failure);
        Assert.Empty(_repository.Samples);
        Assert.Equal(Now, consent.WithdrawnAt);
        Assert.Equal([$"lock consent {_person}", $"lock consent {_person}", "delete samples", "clear suggestions"], _repository.Steps);
        Assert.Equal([AuditActions.VoiceConsentWithdrawn], _audit.Actions);
        Assert.Contains("reason = refused", _audit.Details[0]?.ToString());
        Assert.Contains("erasedSamples = 2", _audit.Details[0]?.ToString());
        Assert.Equal([TransactionMode.ReadCommitted, TransactionMode.None], _unitOfWork.Modes);
    }

    [Fact]
    public async Task Nothing_to_confirm_or_refuse_without_an_on_behalf_consent_and_an_own_consent_is_never_refused_this_way()
    {
        Assert.Equal(VoiceFailure.NothingToConfirm, (await Person().ConfirmAsync(_person, VoiceIdRules.NoticeVersion)).Failure);
        var own = OwnConsent();
        Sample(own, Now.AddDays(-1));

        Assert.Equal(VoiceFailure.NothingToConfirm, (await Person().RefuseAsync(_person)).Failure);
        Assert.Equal(VoiceFailure.NothingToConfirm, (await Person().ConfirmAsync(_person, VoiceIdRules.NoticeVersion)).Failure);
        Assert.Single(_repository.Samples);
        Assert.Null(own.WithdrawnAt);
    }

    [Fact]
    public async Task The_person_records_no_sample_of_their_own_before_confirming()
    {
        OnBehalf(Now.AddDays(-1));

        Assert.Equal(VoiceFailure.NoConsent, (await Person().AddSampleAsync(_person, new MemoryStream([1]), "audio/webm")).Failure);
    }

    [Fact]
    public async Task An_on_behalf_consent_unconfirmed_for_30_days_ends_erasing_its_samples_and_the_person_is_told()
    {
        var young = OnBehalf(Now.AddDays(-29));
        Sample(young, Now.AddDays(-29), _collector);

        Assert.Equal(0, (await Retention().RunAsync()).LapsedConsents);
        Assert.Null(young.WithdrawnAt);

        _clock.Advance(TimeSpan.FromDays(1));
        var run = await Retention().RunAsync();

        Assert.Equal(1, run.LapsedConsents);
        Assert.Empty(_repository.Samples);
        Assert.Equal(Now.AddDays(1), young.WithdrawnAt);
        Assert.Equal([AuditActions.VoiceConsentWithdrawn], _audit.Actions);
        Assert.Contains("reason = unconfirmed", _audit.Details[0]?.ToString());
        Assert.Null(_audit.Subjects[0].ActorId);
        var notice = Assert.Single(_notifications.Added);
        Assert.Equal((_person, NotificationType.VoiceConsentLapsed, "VoiceId", (Guid?)_person),
            (notice.UserId, notice.Type, notice.TargetType, notice.TargetId));
        // The person can no longer answer it.
        Assert.False(Assert.IsType<VoiceConfirmationView>((await Person().GetConfirmationAsync(_person)).Data).Pending);
    }

    [Fact]
    public async Task A_confirmed_on_behalf_consent_never_lapses()
    {
        var consent = OnBehalf(Now.AddDays(-60), confirmedAt: Now.AddDays(-50));
        Sample(consent, Now.AddDays(-60), _collector);

        Assert.Equal(0, (await Retention().RunAsync()).LapsedConsents);

        Assert.Single(_repository.Samples);
        Assert.Null(consent.WithdrawnAt);
        Assert.Empty(_notifications.Added);
    }

    [Fact]
    public async Task A_sample_six_months_old_is_deleted_with_an_audit_row_each_and_the_consent_stays()
    {
        var consent = OwnConsent();
        var old = Sample(consent, Now.AddMonths(-6));
        var proxy = Sample(consent, Now.AddMonths(-7), _collector);
        var fresh = Sample(consent, Now.AddMonths(-6).AddDays(1));
        fresh.ExpiryWarnedAt = Now.AddDays(-13);

        var run = await Retention().RunAsync();

        Assert.Equal(2, run.ExpiredSamples);
        Assert.Equal([fresh.Id], _repository.Samples.Select(s => s.Id));
        Assert.Null(consent.WithdrawnAt);
        Assert.Equal([AuditActions.VoiceSampleDeleted, AuditActions.VoiceSampleDeleted], _audit.Actions);
        Assert.Equal([proxy.Id, old.Id], _audit.Subjects.Select(s => s.ObjectId!.Value));
        Assert.All(_audit.Details, d => Assert.Contains("reason = expired", d?.ToString()));
        Assert.All(_audit.Subjects, s => Assert.Null(s.ActorId));
        Assert.Contains($"lock consent {_person}", _repository.Steps);
        var notice = Assert.Single(_notifications.Added);
        Assert.Equal(NotificationType.VoiceSampleExpired, notice.Type);
        Assert.StartsWith("2 giọng mẫu", notice.Body);
    }

    [Fact]
    public async Task The_person_is_warned_once_14_days_before_a_sample_expires_and_not_earlier()
    {
        var consent = OwnConsent();
        var sample = Sample(consent, Now.AddMonths(-6).AddDays(15));

        Assert.Equal(0, (await Retention().RunAsync()).WarnedPeople);
        Assert.Empty(_notifications.Added);

        _clock.Advance(TimeSpan.FromDays(1));
        Assert.Equal(1, (await Retention().RunAsync()).WarnedPeople);
        _clock.Advance(TimeSpan.FromDays(1));
        Assert.Equal(0, (await Retention().RunAsync()).WarnedPeople);

        var notice = Assert.Single(_notifications.Added);
        Assert.Equal((NotificationType.VoiceSampleExpiring, "VoiceId", (Guid?)_person), (notice.Type, notice.TargetType, notice.TargetId));
        Assert.Contains("thu giọng mẫu mới", notice.Body);
        Assert.Equal(Now.AddDays(1), sample.ExpiryWarnedAt);
        Assert.Single(_repository.Samples);
    }

    [Fact]
    public async Task The_periods_come_from_the_options()
    {
        _options.SampleRetentionMonths = 1;
        _options.ProxyConfirmationDays = 2;
        var consent = OnBehalf(Now.AddDays(-2));
        Sample(consent, Now.AddDays(-2), _collector);
        var other = Guid.CreateVersion7();
        var own = OwnConsentFor(other);
        _repository.Consents.Add(own);
        _repository.Samples.Add(new VoiceSample
        {
            UserId = other, ConsentId = own.Id, EmbeddingModel = "test-model", Ciphertext = [0xE0], CreatedAt = Now.AddMonths(-1),
        });

        var run = await Retention().RunAsync();

        Assert.Equal((1, 1), (run.LapsedConsents, run.ExpiredSamples));
        Assert.Empty(_repository.Samples);
        Assert.Null(own.WithdrawnAt);
    }
}
