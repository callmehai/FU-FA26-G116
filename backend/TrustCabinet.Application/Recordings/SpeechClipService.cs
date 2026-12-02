using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TrustCabinet.Application.Abstractions;
using TrustCabinet.Application.Audit;
using TrustCabinet.Domain.Audit;
using TrustCabinet.Domain.Entities;
using TrustCabinet.Domain.Enums;
using TrustCabinet.Application.Meetings;
using TrustCabinet.Domain.Meetings;
using TrustCabinet.Domain.Recordings;
using TrustCabinet.Application.Transcription;
using TrustCabinet.Domain.Transcription;

namespace TrustCabinet.Application.Recordings;

/// <summary>
/// How many sentences go to the speech worker at once, across the whole server. The worker runs on a couple of CPU
/// cores; a meeting where everyone pauses together would otherwise queue a dozen requests inside it.
/// </summary>
public sealed class SpeechClipGate
{
    public SemaphoreSlim Slots { get; } = new(2, 2);

    /// <summary>How long a sentence waits for a slot before the browser is told to send it again later.</summary>
    public TimeSpan Wait { get; init; } = TimeSpan.FromSeconds(30);
}

/// <summary>
/// SCRUM-109 — the per-mic transcript. Each attendee's browser sends a sentence once they pause; the worker turns it
/// into text inside our network (ADR-0026). What is kept is the text, its audio to hear it again (ADR-0039), when it
/// was said and who said it — the owner of the mic, never a guess — and all of it goes when the recordings'
/// retention period ends. A guest's mic is captured the same way (SCRUM-129, ADR-0051), through their session.
/// </summary>
public sealed class SpeechClipService(IMeetingRepository meetings, ISpeechClipRepository clips, IUnitOfWork unitOfWork,
    ISpeechEngine engine,
    SpeechClipGate gate, ISpeechChangePublisher publisher, IAuditService audit, TimeProvider clock,
    IOptions<RecordingOptions> options, IRecordingStorage storage, ISpeechClipAudioSigner signer,
    ICombinedRecordingService combined, ILogger<SpeechClipService> logger) : ISpeechClipService
{
    public async Task<SpeechClipOutcome> ListAsync(Guid meetingId, Guid actorId, DateTimeOffset? since, CancellationToken ct = default)
    {
        try
        {
            var now = clock.GetUtcNow();
            var (meeting, failure) = await ReadAsync(token => ListenableMeetingAsync(meetingId, actorId, token), ct);
            if (meeting is null) return new(failure);
            var secretary = RecordingRules.IsSecretary(meeting, actorId);
            var officer = SpeechClipRules.RunsRecord(meeting, actorId);
            var rows = await ReadAsync(token => ReadWithNeighboursAsync(meetingId, since, token), ct);
            var marks = SpeechClipFold.Fold([.. rows.All.Select(FoldOf)]);
            var byId = rows.All.ToDictionary(r => r.Id);
            var items = rows.Shown.Select(r => View(r, marks.GetValueOrDefault(r.Id), byId, actorId, secretary, officer)).ToList();
            return new(Data: new SpeechClipList(meetingId, SpeechClipRules.Capturing(meeting), secretary, now, items, officer, RecordingRules.Export(meeting, actorId) == RecordingFailure.None, options.Value.RetentionDays));
        }
        catch (PersistenceException ex)
        {
            logger.LogError(ex.InnerException ?? ex, "Failed to list speech clips of {MeetingId}", meetingId);
            return new(SpeechClipFailure.ReadFailed);
        }
    }

    public async Task<SpeechClipOutcome> ExportAsync(Guid meetingId, Guid actorId, CancellationToken ct = default)
    {
        try
        {
            var (meeting, failure) = await ReadAsync(token => ListenableMeetingAsync(meetingId, actorId, token), ct);
            if (meeting is null) return new(failure);
            switch (RecordingRules.Export(meeting, actorId))
            {
                case RecordingFailure.ExportForbidden: return new(SpeechClipFailure.ExportForbidden);
                case RecordingFailure.SecretMeeting: return new(SpeechClipFailure.SecretMeeting);
            }
            // What the record holds: a sentence taken out of it is not exported, an overheard copy still is until then.
            var rows = (await ReadAsync(token => clips.ListRowsAsync(meetingId, token), ct))
                .Where(r => r.ExcludedAt is null).ToList();
            var now = clock.GetUtcNow();
            var started = meeting.ActualStartedAt ?? rows.FirstOrDefault()?.StartedAt ?? now;
            var text = TranscriptText.Render(meeting.Title, "ghi theo micro từng người", started, now,
                rows.Select(r => new TranscriptLine(TranscriptText.Clock(r.StartedAt), Labelled(r), r.Text)));
            await audit.RecordAsync(AuditActions.SpeechClipsExported, AuditActions.MeetingObjectType, meetingId, actorId,
                new { sentences = rows.Count }, ct);
            return new(Data: new ExportedText(TranscriptText.FileName(started), text));
        }
        catch (PersistenceException ex)
        {
            logger.LogError(ex.InnerException ?? ex, "Failed to export the speech clips of {MeetingId}", meetingId);
            return new(SpeechClipFailure.ReadFailed);
        }
    }

    public async Task<SpeechClipOutcome> CanCaptureAsync(Guid meetingId, Guid actorId, CancellationToken ct = default)
    {
        try
        {
            var (meeting, failure) = await ReadAsync(token => ListenableMeetingAsync(meetingId, actorId, token), ct);
            if (meeting is null) return new(failure);
            return SpeechClipRules.Accepts(meeting, clock.GetUtcNow()) ? new() : new(SpeechClipFailure.NotCapturing);
        }
        catch (PersistenceException ex)
        {
            logger.LogError(ex.InnerException ?? ex, "Failed to check speech capture for {MeetingId}", meetingId);
            return new(SpeechClipFailure.SaveFailed);
        }
    }

    public Task<SpeechClipOutcome> AddAsync(Guid meetingId, Guid actorId, SpeechClipUpload upload, CancellationToken ct = default)
        => AddAsync(meetingId, Speaker.Member(actorId), token => CanCaptureAsync(meetingId, actorId, token),
            // A sentence finished just as the Chair ended the meeting was still said in it, and one the browser could
            // only send later (offline, tab closed) too.
            (meeting, now, _) => Task.FromResult(RecordingRules.CanListen(meeting, actorId) && SpeechClipRules.Accepts(meeting, now)),
            upload, ct);

    /// <summary>
    /// What both kinds of speaker share: <paramref name="check"/> refuses before the worker is asked, and
    /// <paramref name="stillAccepts"/> again inside the transaction that stores the sentence.
    /// </summary>
    private async Task<SpeechClipOutcome> AddAsync(Guid meetingId, Speaker speaker,
        Func<CancellationToken, Task<SpeechClipOutcome>> check,
        Func<Meeting, DateTimeOffset, CancellationToken, Task<bool>> stillAccepts, SpeechClipUpload upload, CancellationToken ct)
    {
        // When it arrived, before the worker spent a second or two on it: the clock its SentAt is compared with.
        var received = clock.GetUtcNow();
        var errors = new Dictionary<string, string[]>();
        if (upload.ClientClipId == Guid.Empty) errors["clipId"] = ["Thiếu mã câu nói."];
        if (upload.DurationMs is <= 0 or > SpeechClipRules.MaxDurationMs)
            errors["durationMs"] = [$"Một câu dài từ 1 ms đến {SpeechClipRules.MaxDurationMs / 1000} giây."];
        if (upload.Audio.Length == 0) errors["audio"] = ["Câu nói không có âm thanh."];
        if (errors.Count > 0) return new(SpeechClipFailure.Invalid, Errors: errors);

        SpeechClipView? existing;
        PreviousClip? before;
        try
        {
            var allowed = await check(ct);
            if (allowed.Failure != SpeechClipFailure.None)
            {
                // Nothing else records a refused sentence: without this line "I spoke and nothing came" has no trace.
                logger.LogInformation("Refused a {DurationMs} ms sentence of {Speaker} in {MeetingId}: {Failure}",
                    upload.DurationMs, speaker, meetingId, allowed.Failure);
                return allowed;
            }
            // A retry of a sentence already stored (its response was lost): answer as before, transcribe nothing.
            existing = await ReadAsync(token => FindByClientIdAsync(meetingId, speaker, upload.ClientClipId, token), ct);
            if (existing is not null) return new(Data: existing);
            before = await PreviousAsync(meetingId, speaker, upload, ct);
        }
        catch (PersistenceException ex)
        {
            logger.LogError(ex.InnerException ?? ex, "Failed to read speech clips of {MeetingId}", meetingId);
            return new(SpeechClipFailure.SaveFailed);
        }

        var heard = await TranscribeAsync(upload, before?.Text, ct);
        if (heard is not { } transcribed)
        {
            logger.LogWarning("No transcriber for a {DurationMs} ms sentence of {Speaker} in {MeetingId}; the browser retries",
                upload.DurationMs, speaker, meetingId);
            return new(SpeechClipFailure.EngineUnavailable);
        }
        var (text, segments, beforeAgain) = transcribed;
        // Silence, a cough, a door, a lone "Ừ.": nothing worth a line (team test 21/11/2026). The browser drops it;
        // nothing is stored.
        if (text.Length == 0 || !ShortLineRules.KeepsClip(text))
        {
            // Who and how long only: the words are personal data and stay out of the log (team test 02/12/2026).
            logger.LogInformation("Dropped a {DurationMs} ms sentence of {Speaker} in {MeetingId}: {Why}",
                upload.DurationMs, speaker, meetingId, text.Length == 0 ? "no words heard" : "too short to keep");
            return new();
        }

        var audioPath = await StoreAudioAsync(upload, ct);
        var kept = false;
        try
        {
            var now = clock.GetUtcNow();
            var clip = await unitOfWork.ExecuteAsync(async token =>
            {
                var meeting = await meetings.FindWorkflowAsync(meetingId, false, token);
                if (meeting is null || !await stillAccepts(meeting, now, token)) return null;
                var row = new SpeechClip
                {
                    MeetingId = meetingId, SpeakerId = speaker.UserId, GuestInvitationId = speaker.GuestInvitationId,
                    ClientClipId = upload.ClientClipId,
                    StartedAt = StartedAt(upload, meeting, now, received), DurationMs = upload.DurationMs,
                    Text = text.Length > SpeechClipRules.MaxTextLength ? text[..SpeechClipRules.MaxTextLength] : text,
                    Segments = segments, CreatedAt = now, UpdatedAt = now,
                    AudioPath = audioPath, AudioContentType = audioPath is null ? null : upload.ContentType,
                    Peaks = audioPath is null ? null : SpeechClipPeaks.FromWav(upload.Audio),
                };
                clips.Add(row);
                await RepunctuateAsync(before, beforeAgain, now, token);
                await unitOfWork.SaveChangesAsync(token);
                return row;
            }, TransactionMode.ReadCommitted, ct);
            if (clip is null)
            {
                logger.LogInformation("Refused a {DurationMs} ms sentence of {Speaker} in {MeetingId}: the meeting stopped taking sentences",
                    upload.DurationMs, speaker, meetingId);
                return new(SpeechClipFailure.NotCapturing);
            }
            kept = true;
            await PublishAsync(meetingId, "ClipAdded", ct);
            return new(Data: await ReadAsync(token => FindByClientIdAsync(meetingId, speaker, upload.ClientClipId, token), ct));
        }
        catch (UniqueConflictException)
        {
            // The same sentence sent twice at once: the other request stored it.
            unitOfWork.DiscardChanges();
            return new(Data: await ReadAsync(token => FindByClientIdAsync(meetingId, speaker, upload.ClientClipId, token), ct));
        }
        catch (PersistenceException ex)
        {
            logger.LogError(ex.InnerException ?? ex, "Failed to store a speech clip of {MeetingId}", meetingId);
            return new(SpeechClipFailure.SaveFailed);
        }
        finally
        {
            // Refused, failed, or stored by a concurrent copy of the same sentence: no row points at this file.
            if (!kept) DeleteAudio(audioPath);
        }
    }

    public async Task<SpeechClipOutcome> EditAsync(Guid clipId, Guid actorId, string? text, CancellationToken ct = default)
    {
        var trimmed = text?.Trim() ?? "";
        try
        {
            return await ChangeClipAsync(clipId, actorId, async (clip, meeting, now, token) =>
            {
                if (!RecordingRules.IsSecretary(meeting, actorId)) return new(SpeechClipFailure.Forbidden);
                if (trimmed.Length is 0 or > SpeechClipRules.MaxTextLength)
                    return new(SpeechClipFailure.Invalid, Errors: new Dictionary<string, string[]>
                    {
                        ["text"] = [$"Nội dung từ 1 đến {SpeechClipRules.MaxTextLength} ký tự."],
                    });
                if (clip.Text == trimmed) return new();
                await audit.RecordAsync(AuditActions.SpeechClipEdited, AuditActions.SpeechClipObjectType, clip.Id, actorId,
                    new { clip.MeetingId, clip.SpeakerId, clip.GuestInvitationId }, token);
                clip.Text = trimmed;
                clip.EditedById = actorId;
                clip.EditedAt = now;
                clip.UpdatedAt = now;
                return new();
            }, "ClipEdited", ct);
        }
        catch (PersistenceException ex)
        {
            logger.LogError(ex.InnerException ?? ex, "Failed to edit speech clip {ClipId}", clipId);
            return new(SpeechClipFailure.SaveFailed);
        }
    }

    /// <summary>
    /// The speaker takes back what they said, or the Secretary removes a line that should not be there — a guest's too,
    /// when the guest asks after their session is over (SCRUM-129).
    /// </summary>
    public async Task<SpeechClipOutcome> DeleteAsync(Guid clipId, Guid actorId, CancellationToken ct = default)
    {
        try
        {
            string? audioPath = null, mixed = null;
            var outcome = await ChangeClipAsync(clipId, actorId, async (clip, meeting, now, token) =>
            {
                if (clip.SpeakerId != actorId && !RecordingRules.IsSecretary(meeting, actorId))
                    return new(SpeechClipFailure.Forbidden);
                await audit.RecordAsync(AuditActions.SpeechClipDeleted, AuditActions.SpeechClipObjectType, clip.Id, actorId,
                    new { clip.MeetingId, clip.SpeakerId, clip.GuestInvitationId, byOwner = clip.SpeakerId == actorId }, token);
                clips.Remove(clip);
                audioPath = clip.AudioPath;
                // The sentence is in the meeting's combined recording too: mixed again without it, or erased (ADR-0067).
                if (clip.AudioPath is not null) mixed = await combined.SourceRemovedAsync(clip.MeetingId, rebuild: true, actorId, token);
                return new();
            }, "ClipDeleted", ct);
            // After the commit: a failed delete keeps the row, and with it the way to the file.
            if (outcome.Failure == SpeechClipFailure.None)
            {
                DeleteAudio(audioPath);
                DeleteAudio(mixed);
            }
            return outcome;
        }
        catch (PersistenceException ex)
        {
            logger.LogError(ex.InnerException ?? ex, "Failed to delete speech clip {ClipId}", clipId);
            return new(SpeechClipFailure.SaveFailed);
        }
    }

    public async Task<SpeechClipOutcome> SetExclusionAsync(Guid clipId, Guid actorId, bool excluded, string? reason,
        CancellationToken ct = default)
    {
        SpeechClipExclusion? why = null;
        if (excluded)
        {
            if (!Enum.TryParse<SpeechClipExclusion>(reason, false, out var parsed) || !Enum.IsDefined(parsed))
                return new(SpeechClipFailure.Invalid, Errors: new Dictionary<string, string[]>
                {
                    ["reason"] = ["Lý do phải là Leak hoặc Other."],
                });
            why = parsed;
        }
        try
        {
            return await ChangeClipAsync(clipId, actorId, async (clip, meeting, now, token) =>
            {
                if (!SpeechClipRules.RunsRecord(meeting, actorId)) return new(SpeechClipFailure.Forbidden);
                // Already so: a double tap writes and audits nothing.
                if (clip.ExcludedAt is not null == excluded && clip.ExclusionReason == why) return new(Data: excluded);
                await audit.RecordAsync(excluded ? AuditActions.SpeechClipExcluded : AuditActions.SpeechClipRestored,
                    AuditActions.SpeechClipObjectType, clip.Id, actorId,
                    new { clip.MeetingId, clip.SpeakerId, clip.GuestInvitationId, reason = (why ?? clip.ExclusionReason)?.ToString() }, token);
                clip.ExcludedAt = excluded ? now : null;
                clip.ExcludedById = excluded ? actorId : null;
                clip.ExclusionReason = why;
                clip.UpdatedAt = now;
                return new(Data: excluded);
            }, "ClipEdited", ct);
        }
        catch (PersistenceException ex)
        {
            logger.LogError(ex.InnerException ?? ex, "Failed to change the exclusion of speech clip {ClipId}", clipId);
            return new(SpeechClipFailure.SaveFailed);
        }
    }

    // SCRUM-129, ADR-0051 — a guest's own mic. The guest is whoever holds a current session of the invitation, for the
    // meeting it names: the session, the invitation and the meeting are read again on every call, so signing out,
    // revoking the invitation or the meeting ending stop the mic at once. A guest reads only their own sentences.

    public async Task<SpeechClipOutcome> ListForGuestAsync(MeetingGuestSession guest, Guid meetingId, DateTimeOffset? since,
        CancellationToken ct = default)
    {
        try
        {
            var now = clock.GetUtcNow();
            if (!await ReadAsync(token => GuestAdmittedAsync(guest, meetingId, token), ct)) return new(SpeechClipFailure.NotFound);
            var meeting = await ReadAsync(token => meetings.FindWorkflowAsync(meetingId, false, token), ct);
            if (meeting is null) return new(SpeechClipFailure.NotFound);
            // No leak marks: they name other people's sentences, which a guest does not read.
            var items = (await ReadAsync(token => clips.ListGuestRowsAsync(meetingId, guest.InvitationId, since, token), ct)).Select(r =>
            {
                var excluded = r.ExcludedAt is not null;
                return new SpeechClipView(r.Id, r.SpeakerId, r.SpeakerName, r.StartedAt, r.DurationMs, excluded ? "" : r.Text,
                    r.UpdatedAt, r.EditedAt, null, true, excluded, HasAudio: r.HasAudio && !excluded,
                    Peaks: excluded ? null : r.Peaks, SpeakerIsGuest: true, WordStartsMs: excluded ? null : Words(r),
                    WordConfidence: excluded ? null : Scores(r));
            }).ToList();
            var capturing = SpeechClipRules.AcceptsGuest(meeting) && await ReadAsync(token => GuestNoticeConfirmedAsync(guest, token), ct);
            return new(Data: new SpeechClipList(meetingId, capturing, false, now, items, RetentionDays: options.Value.RetentionDays));
        }
        catch (PersistenceException ex)
        {
            logger.LogError(ex.InnerException ?? ex, "Failed to list a guest's speech clips of {MeetingId}", meetingId);
            return new(SpeechClipFailure.ReadFailed);
        }
    }

    public async Task<SpeechClipOutcome> CanGuestCaptureAsync(MeetingGuestSession guest, Guid meetingId, CancellationToken ct = default)
    {
        try
        {
            if (!await ReadAsync(token => GuestAdmittedAsync(guest, meetingId, token), ct)) return new(SpeechClipFailure.NotFound);
            var meeting = await ReadAsync(token => meetings.FindWorkflowAsync(meetingId, false, token), ct);
            if (meeting is null) return new(SpeechClipFailure.NotFound);
            if (!SpeechClipRules.AcceptsGuest(meeting)) return new(SpeechClipFailure.NotCapturing);
            // Never recorded before being told: the call room's pre-join notice is what the guest consented to.
            return await ReadAsync(token => GuestNoticeConfirmedAsync(guest, token), ct) ? new() : new(SpeechClipFailure.NoticeRequired);
        }
        catch (PersistenceException ex)
        {
            logger.LogError(ex.InnerException ?? ex, "Failed to check a guest's speech capture for {MeetingId}", meetingId);
            return new(SpeechClipFailure.SaveFailed);
        }
    }

    public Task<SpeechClipOutcome> AddForGuestAsync(MeetingGuestSession guest, Guid meetingId, SpeechClipUpload upload,
        CancellationToken ct = default)
        => AddAsync(meetingId, Speaker.Guest(guest.InvitationId), token => CanGuestCaptureAsync(guest, meetingId, token),
            async (meeting, _, token) => SpeechClipRules.AcceptsGuest(meeting) && await GuestAdmittedAsync(guest, meetingId, token),
            upload, ct);

    /// <summary>
    /// A guest takes back what they said while their session lasts. After it, the Secretary deletes it on their request.
    /// </summary>
    public async Task<SpeechClipOutcome> DeleteForGuestAsync(MeetingGuestSession guest, Guid clipId, CancellationToken ct = default)
    {
        try
        {
            string? audioPath = null, mixed = null;
            var outcome = await unitOfWork.ExecuteAsync(async token =>
            {
                if (!await GuestAdmittedAsync(guest, guest.MeetingId, token)) return new SpeechClipOutcome(SpeechClipFailure.NotFound);
                // Someone else's sentence does not exist for a guest.
                var clip = await clips.FindGuestClipAsync(clipId, guest.MeetingId, guest.InvitationId, token);
                if (clip is null) return new(SpeechClipFailure.NotFound);
                await audit.RecordAsync(AuditActions.SpeechClipDeleted, AuditActions.SpeechClipObjectType, clip.Id, actorId: null,
                    new { clip.MeetingId, clip.GuestInvitationId, guestSessionId = guest.SessionId, byOwner = true }, token);
                clips.Remove(clip);
                if (clip.AudioPath is not null) mixed = await combined.SourceRemovedAsync(clip.MeetingId, rebuild: true, null, token);
                await unitOfWork.SaveChangesAsync(token);
                audioPath = clip.AudioPath;
                return new();
            }, TransactionMode.ReadCommitted, ct);
            if (outcome.Failure != SpeechClipFailure.None) return outcome;
            DeleteAudio(audioPath);
            DeleteAudio(mixed);
            await PublishAsync(guest.MeetingId, "ClipDeleted", ct);
            return outcome;
        }
        catch (PersistenceException ex)
        {
            logger.LogError(ex.InnerException ?? ex, "Failed to delete speech clip {ClipId} for a guest", clipId);
            return new(SpeechClipFailure.SaveFailed);
        }
    }

    public async Task<SpeechClipOutcome> PlaybackForGuestAsync(MeetingGuestSession guest, Guid clipId, CancellationToken ct = default)
    {
        try
        {
            if (!await ReadAsync(token => GuestAdmittedAsync(guest, guest.MeetingId, token), ct)) return new(SpeechClipFailure.NotFound);
            var heard = await ReadAsync(token => clips.HasGuestAudioAsync(clipId, guest.MeetingId, guest.InvitationId, token), ct);
            return heard ? new(Data: signer.Sign(clipId, clock.GetUtcNow())) : new(SpeechClipFailure.NotFound);
        }
        catch (PersistenceException ex)
        {
            logger.LogError(ex.InnerException ?? ex, "Failed to sign playback for speech clip {ClipId} for a guest", clipId);
            return new(SpeechClipFailure.ReadFailed);
        }
    }

    /// <summary>
    /// The same sessions the guest's agenda, roster and call room accept: current, of an invitation still standing, for
    /// this meeting while it is open, and named (UC-04 step 5). A token for another meeting never gets this far.
    /// </summary>
    private async Task<bool> GuestAdmittedAsync(MeetingGuestSession guest, Guid meetingId, CancellationToken ct)
        => guest.IsValid && guest.MeetingId == meetingId
            && await clips.IsGuestSessionAdmittedAsync(guest.SessionId, guest.InvitationId, meetingId, clock.GetUtcNow(), ct);

    /// <summary>
    /// The evidence the call room keeps when a guest confirms the recording notice before joining (SCRUM-59): without
    /// it, this session never saw the notice and nothing it sends is recorded.
    /// </summary>
    private Task<bool> GuestNoticeConfirmedAsync(MeetingGuestSession guest, CancellationToken ct)
        => clips.HasGuestConfirmedNoticeAsync(guest.SessionId, ct);

    public async Task<int> EraseExpiredAsync(CancellationToken ct = default)
    {
        var cutoff = clock.GetUtcNow().AddDays(-options.Value.RetentionDays);
        var (files, erased) = await unitOfWork.ExecuteAsync(async token =>
        {
            var audio = await clips.ListAudioCreatedBeforeAsync(cutoff, token);
            return (audio, await clips.DeleteCreatedBeforeAsync(cutoff, token));
        }, TransactionMode.None, ct);
        foreach (var file in files) DeleteAudio(file);
        // PO 19/11/2026: one row per run that removed something, with no actor — the retention period did it.
        if (erased > 0)
            await audit.RecordAsync(AuditActions.SpeechClipsExpired, AuditActions.SpeechClipObjectType, null, null,
                new { rows = erased, files = files.Count, retentionDays = options.Value.RetentionDays, cutoff }, ct);
        return erased;
    }

    public async Task<SpeechClipOutcome> PlaybackAsync(Guid clipId, Guid actorId, CancellationToken ct = default)
    {
        try
        {
            var clip = await ReadAsync(token => clips.FindPlaybackAsync(clipId, token), ct);
            if (clip is null) return new(SpeechClipFailure.NotFound);
            var (meeting, failure) = await ReadAsync(token => ListenableMeetingAsync(clip.MeetingId, actorId, token), ct);
            if (meeting is null) return new(failure);
            // An excluded sentence is heard by whoever still reads its words; to everyone else it does not exist.
            if (clip.AudioPath is null || (clip.ExcludedAt is not null && !SpeechClipRules.RunsRecord(meeting, actorId)))
                return new(SpeechClipFailure.NotFound);
            return new(Data: signer.Sign(clipId, clock.GetUtcNow()));
        }
        catch (PersistenceException ex)
        {
            logger.LogError(ex.InnerException ?? ex, "Failed to sign playback for speech clip {ClipId}", clipId);
            return new(SpeechClipFailure.ReadFailed);
        }
    }

    public Task<SpeechClipAudio?> FindAudioAsync(Guid clipId, CancellationToken ct = default)
        => ReadAsync(token => clips.FindAudioAsync(clipId, token), ct);

    /// <summary>
    /// Keeps the sentence's audio beside its words. A full or failing disk loses only the audio: the words are what
    /// the minutes are written from, so the sentence is stored without it rather than refused.
    /// </summary>
    private async Task<string?> StoreAudioAsync(SpeechClipUpload upload, CancellationToken ct)
    {
        if (!SpeechClipRules.Extensions.TryGetValue(upload.ContentType, out var extension)) return null;
        try
        {
            using var audio = new MemoryStream(upload.Audio, writable: false);
            return (await storage.SaveAsync(audio, extension, SpeechClipRules.MaxClipBytes, ct)).StoragePath;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogError(ex, "Could not store the audio of a speech clip");
            return null;
        }
    }

    private void DeleteAudio(string? path)
    {
        if (path is null) return;
        try
        {
            storage.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Could not delete the audio of a speech clip at {Path}", path);
        }
    }

    /// <summary>The speaker's sentence just before this one, read ahead of it by the worker; never one a person edited.</summary>
    private sealed record PreviousClip(Guid Id, string Text);

    /// <summary>
    /// The same speaker's sentence that ended at most <see cref="SpeechClipRules.ContextGap"/> before this one began:
    /// the browser cuts a sentence at a breath, and each half punctuated alone was closed with a full stop it never had
    /// (Hải, 19/11/2026). Not one the Secretary corrected or took out of the record, nor a long one.
    /// </summary>
    private async Task<PreviousClip?> PreviousAsync(Guid meetingId, Speaker speaker, SpeechClipUpload upload,
        CancellationToken ct)
    {
        var started = upload.StartedAt.ToUniversalTime();
        var from = started - SpeechClipRules.ContextGap - TimeSpan.FromMilliseconds(SpeechClipRules.MaxDurationMs);
        var last = await ReadAsync(token => clips.FindLastRowStartedBetweenAsync(meetingId, speaker.UserId,
            speaker.GuestInvitationId, from, started, token), ct);
        if (last is null || last.EditedAt is not null || last.ExcludedAt is not null) return null;
        if (last.StartedAt.AddMilliseconds(last.DurationMs) < started - SpeechClipRules.ContextGap) return null;
        var words = last.Text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
        return words is > 0 and <= SpeechClipRules.MaxContextWords ? new(last.Id, last.Text) : null;
    }

    /// <summary>
    /// The previous sentence as the worker punctuated it again, with this one after it ("kế hoạch này." becomes "kế
    /// hoạch này" when this one goes on with "cần thêm thời gian."). Only its marks and capitals change, and only while
    /// nobody edited or excluded it meanwhile; its words, their times and the marks of overheard words stay valid.
    /// </summary>
    private async Task RepunctuateAsync(PreviousClip? before, string? again, DateTimeOffset now, CancellationToken ct)
    {
        if (before is null || again is null || again == before.Text || again.Length > SpeechClipRules.MaxTextLength) return;
        var earlier = await clips.FindAsync(before.Id, ct);
        if (earlier is not { EditedAt: null, ExcludedAt: null } || earlier.Text != before.Text
            || !SpeechClipRules.SameWords(earlier.Text, again)) return;
        earlier.Text = again;
        earlier.UpdatedAt = now;
    }

    /// <summary>
    /// The sentence's text and its segments, or null when the worker cannot be reached or is busy for too long; the
    /// browser keeps the sentence and retries. <paramref name="context"/> is the speaker's previous sentence, which comes
    /// back punctuated again (<c>Before</c>) when the worker used it.
    /// </summary>
    private async Task<(string Text, List<SpeechClipSegment> Segments, string? Before)?> TranscribeAsync(
        SpeechClipUpload upload, string? context, CancellationToken ct)
    {
        if (!engine.IsConfigured) return null;
        if (!await gate.Slots.WaitAsync(gate.Wait, ct)) return null;
        try
        {
            using var audio = new MemoryStream(upload.Audio, writable: false);
            // Diarization off: the owner of the mic is the speaker, so there is nothing to tell apart.
            var result = await engine.TranscribeAsync(audio, upload.ContentType, diarize: false, clip: true, ct, context);
            var spoken = result.Segments.Select(s => (Segment: s, Text: s.Text.Trim())).Where(s => s.Text.Length > 0).ToList();
            return (string.Join(' ', spoken.Select(s => s.Text)), [.. spoken.Select(s => new SpeechClipSegment(
                s.Segment.StartMs, s.Segment.EndMs, s.Text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length,
                s.Segment.LevelDbfs, WordTimings.Of(s.Text, s.Segment.WordStartsMs),
                WordScores.Of(s.Text, s.Segment.WordConfidence)))], context is null ? null : result.Context?.Trim());
        }
        catch (SpeechEngineException ex)
        {
            logger.LogWarning(ex, "The speech worker could not transcribe a clip");
            return null;
        }
        finally
        {
            gate.Slots.Release();
        }
    }

    /// <summary>
    /// The browser's clock, unless it is too far off the server's or puts the sentence outside the meeting; then the
    /// sentence ended when it arrived.
    /// </summary>
    private static DateTimeOffset StartedAt(SpeechClipUpload upload, Meeting meeting, DateTimeOffset now, DateTimeOffset received)
    {
        // Sent late, after the meeting ended: the sentence ended at the latest when the meeting did.
        var ended = meeting.Status == MeetingStatus.Ended && meeting.ActualEndedAt is { } at && at < now ? at : now;
        var fallback = ended.AddMilliseconds(-upload.DurationMs);
        var started = upload.StartedAt.ToUniversalTime();
        // A device whose clock runs minutes behind put every sentence minutes back in the record, where nobody looked
        // for it (a Windows laptop, team test 02/12/2026). Its offset is what separates its SentAt from our clock; the
        // upload's own transit, well under a second, is left in rather than guessed.
        if (upload.SentAt is { } sent && (received - sent).Duration() > SpeechClipRules.ClockSkewIgnored)
            started += received - sent;
        var earliest = (meeting.ActualStartedAt ?? fallback) - SpeechClipRules.ClockTolerance;
        return started < earliest || started > ended + SpeechClipRules.ClockTolerance ? fallback : started;
    }

    private async Task<SpeechClipOutcome> ChangeClipAsync(Guid clipId, Guid actorId,
        Func<SpeechClip, Meeting, DateTimeOffset, CancellationToken, Task<SpeechClipOutcome>> change, string changeType,
        CancellationToken ct)
    {
        Guid? meetingId = null;
        var outcome = await unitOfWork.ExecuteAsync(async token =>
        {
            if (!await meetings.IsUserActiveAsync(actorId, token)) return new SpeechClipOutcome(SpeechClipFailure.Inactive);
            var clip = await clips.FindAsync(clipId, token);
            if (clip is null) return new(SpeechClipFailure.NotFound);
            var meeting = await meetings.FindWorkflowAsync(clip.MeetingId, false, token);
            if (meeting is null || !RecordingRules.CanListen(meeting, actorId)) return new(SpeechClipFailure.NotFound);
            var result = await change(clip, meeting, clock.GetUtcNow(), token);
            if (result.Failure != SpeechClipFailure.None) return result;
            await unitOfWork.SaveChangesAsync(token);
            meetingId = meeting.Id;
            return result;
        }, TransactionMode.ReadCommitted, ct);
        if (meetingId is { } id) await PublishAsync(id, changeType, ct);
        return outcome;
    }

    private async Task<SpeechClipView?> FindByClientIdAsync(Guid meetingId, Speaker speaker, Guid clientClipId, CancellationToken ct)
    {
        var row = await clips.FindRowByClientIdAsync(meetingId, speaker.UserId, speaker.GuestInvitationId, clientClipId, ct);
        if (row is null) return null;
        // A retry answers as the list does for its sender: an excluded sentence keeps its words from them.
        var excluded = row.ExcludedAt is not null;
        return new SpeechClipView(row.Id, row.SpeakerId, row.SpeakerName, row.StartedAt, row.DurationMs,
            excluded ? "" : row.Text, row.UpdatedAt, row.EditedAt, row.EditedByName, true, excluded,
            HasAudio: row.HasAudio && !excluded, Peaks: excluded ? null : row.Peaks, SpeakerIsGuest: row.Guest,
            WordStartsMs: excluded ? null : Words(row), WordConfidence: excluded ? null : Scores(row));
    }

    /// <summary>Who sends a sentence: a member by their user id, or a guest by their invitation (SCRUM-129).</summary>
    private readonly record struct Speaker(Guid? UserId, Guid? GuestInvitationId)
    {
        public static Speaker Member(Guid userId) => new(userId, null);
        public static Speaker Guest(Guid invitationId) => new(null, invitationId);

        /// <summary>How a log line names the speaker: a member's user id, a guest's invitation.</summary>
        public override string ToString() => UserId is { } user ? $"user:{user}" : $"guest:{GuestInvitationId}";
    }

    /// <summary>A guest's line in the exported text says so, as the transcript on screen does.</summary>
    private static string Labelled(ClipRow r) => r.Guest ? $"{r.SpeakerName} (Khách)" : r.SpeakerName;

    private sealed record ClipRows(IReadOnlyList<ClipRow> All, IReadOnlyList<ClipRow> Shown);

    /// <summary>
    /// A full read is every sentence. A read since the last one is what changed plus the sentences close to it in
    /// time: whether a sentence was overheard depends on its neighbours, so a louder copy arriving later, or one being
    /// excluded, changes the mark on an older line that did not change itself.
    /// </summary>
    private async Task<ClipRows> ReadWithNeighboursAsync(Guid meetingId, DateTimeOffset? since, CancellationToken ct)
    {
        if (since is not { } after)
        {
            var all = await clips.ListRowsAsync(meetingId, ct);
            return new(all, all);
        }
        var changed = await clips.ListRowsChangedSinceAsync(meetingId, after, ct);
        if (changed.Count == 0) return new([], []);
        // Neighbours within the fold's clock lag of a changed sentence; a sentence lasts a minute at most.
        var reach = TimeSpan.FromMilliseconds(SpeechClipFold.LagMs + SpeechClipRules.MaxDurationMs);
        var from = changed.Min(c => c.StartedAt) - reach;
        var to = changed.Max(c => c.StartedAt.AddMilliseconds(c.DurationMs)) + reach;
        var window = await clips.ListRowsStartedBetweenAsync(meetingId, from, to, ct);
        var lag = TimeSpan.FromMilliseconds(SpeechClipFold.LagMs);
        var shown = window.Where(r => changed.Any(c => r.StartedAt <= c.StartedAt.AddMilliseconds(c.DurationMs) + lag
            && c.StartedAt <= r.StartedAt.AddMilliseconds(r.DurationMs) + lag)).ToList();
        return new(window, shown);
    }

    private static FoldClip FoldOf(ClipRow r) => new(r.Id, r.SpeakerId, r.StartedAt.ToUnixTimeMilliseconds(), r.DurationMs,
        r.Text, r.Segments ?? [], r.ExcludedAt is not null, r.EditedAt is not null);

    /// <summary>
    /// The Chair and the Secretary read and hear an excluded sentence; everyone else sees only that it was there.
    /// </summary>
    private static SpeechClipView View(ClipRow r, FoldMark? mark, Dictionary<Guid, ClipRow> byId, Guid actorId,
        bool secretary, bool officer)
    {
        var excluded = r.ExcludedAt is not null;
        return new(r.Id, r.SpeakerId, r.SpeakerName, r.StartedAt, r.DurationMs, excluded && !officer ? "" : r.Text,
            r.UpdatedAt, r.EditedAt, r.EditedByName, secretary || (!r.Guest && r.SpeakerId == actorId), excluded,
            r.ExclusionReason?.ToString(), officer ? r.ExcludedByName : null,
            mark is null || excluded ? null : Leak(r, mark, byId),
            r.HasAudio && (!excluded || officer), excluded && !officer ? null : r.Peaks, r.Guest,
            excluded && !officer ? null : Words(r), excluded && !officer ? null : Scores(r));
    }

    private static IReadOnlyList<long>? Words(ClipRow r) => WordTimings.ForClip(r.Text, r.Segments, r.EditedAt is not null);

    private static IReadOnlyList<int>? Scores(ClipRow r) => WordScores.ForClip(r.Text, r.Segments, r.EditedAt is not null);

    private static SpeechClipLeak? Leak(ClipRow r, FoldMark mark, Dictionary<Guid, ClipRow> byId)
    {
        var of = mark.LeakOf ?? mark.Spans.GroupBy(s => s.Of).OrderByDescending(g => g.Sum(s => s.EndMs - s.StartMs)).First().Key;
        if (!byId.TryGetValue(of, out var source)) return null;
        var words = new List<int[]>();
        var at = 0;
        foreach (var segment in r.Segments ?? [])
        {
            if (mark.Spans.Any(s => s.StartMs == segment.StartMs && s.EndMs == segment.EndMs)) words.Add([at, at + segment.Words]);
            at += segment.Words;
        }
        return new(source.Id, source.SpeakerId, source.SpeakerName, mark.LeakOf is not null, words);
    }

    /// <summary>A read outside any transaction, its storage failure translated (rule R8).</summary>
    private Task<T> ReadAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken ct)
        => unitOfWork.ExecuteAsync(work, TransactionMode.None, ct);

    private async Task<(Meeting? Meeting, SpeechClipFailure Failure)> ListenableMeetingAsync(Guid meetingId, Guid actorId,
        CancellationToken ct)
    {
        if (!await meetings.IsUserActiveAsync(actorId, ct)) return (null, SpeechClipFailure.Inactive);
        var meeting = await meetings.FindWorkflowAsync(meetingId, false, ct);
        return meeting is not null && RecordingRules.CanListen(meeting, actorId)
            ? (meeting, SpeechClipFailure.None) : (null, SpeechClipFailure.NotFound);
    }

    /// <summary>The write has committed; a lost event only delays the others' view until their next read.</summary>
    private async Task PublishAsync(Guid meetingId, string changeType, CancellationToken ct)
    {
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(2));
            await publisher.PublishAsync(new(Guid.CreateVersion7(), meetingId, changeType, clock.GetUtcNow()), timeout.Token);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Could not publish {ChangeType} for {MeetingId}", changeType, meetingId);
        }
    }
}
