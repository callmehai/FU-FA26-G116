using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TrustCabinet.Application.Abstractions;
using TrustCabinet.Application.Audit;
using TrustCabinet.Application.Meetings;
using TrustCabinet.Domain.Audit;
using TrustCabinet.Domain.Entities;
using TrustCabinet.Domain.Enums;

namespace TrustCabinet.Application.Recordings;

/// <summary>
/// SCRUM-29 — recordings of a sitting. A recording is personal data of everyone who spoke (Luật BVDLCN 91/2025/QH15,
/// guided by Decree 356/2025/NĐ-CP), so three obligations are kept in data, not just promised in a document: consent is
/// confirmed before the file is kept, the purpose is stored with it, and it is erased on request or when its
/// retention period ends — the row stays as evidence that it existed and was erased.
/// </summary>
public sealed class RecordingService(IMeetingRepository meetings, IRecordingRepository recordings, IUnitOfWork unitOfWork,
    IRecordingStorage storage, IRecordingPlaybackSigner signer, IAuditService audit, ISpeechChangePublisher publisher,
    ICombinedRecordingService combined, IAudioTranscoder transcoder, IPlaybackCopies playbackCopies, TimeProvider clock,
    IOptions<RecordingOptions> options, ILogger<RecordingService> logger)
    : IRecordingService
{
    public async Task<RecordingOutcome> ListAsync(Guid meetingId, Guid actorId, CancellationToken ct = default)
    {
        try
        {
            var (meeting, failure) = await ReadAsync(token => ReadableMeetingAsync(meetingId, actorId, token), ct);
            if (meeting is null) return new(failure);
            var secretary = RecordingRules.IsSecretary(meeting, actorId);
            var export = RecordingRules.Export(meeting, actorId) == RecordingFailure.None;
            var items = await ReadAsync(token => recordings.ListAsync(meetingId, token), ct);
            return new(Data: new RecordingList(meetingId,
                secretary && RecordingRules.UploadAllowed(meeting.Status) && RecordingRules.TakesUploads(meeting.Mode),
                items.Select(r => View(r, secretary, export)).ToArray(), RecordingRules.CanRecord(meeting, actorId),
                options.Value.MaxUploadBytes));
        }
        catch (PersistenceException ex)
        {
            logger.LogError(ex.InnerException ?? ex, "Failed to list recordings of {MeetingId}", meetingId);
            return new(RecordingFailure.ReadFailed);
        }
    }

    /// <summary>Checked before the endpoint streams a single byte to disk, so a refused upload costs nothing.</summary>
    public async Task<RecordingOutcome> CanUploadAsync(Guid meetingId, Guid actorId, CancellationToken ct = default)
    {
        try
        {
            var (meeting, failure) = await ReadAsync(token => ReadableMeetingAsync(meetingId, actorId, token), ct);
            if (meeting is null) return new(failure);
            if (!RecordingRules.IsSecretary(meeting, actorId)) return new(RecordingFailure.Forbidden);
            if (!RecordingRules.HasRoom(meeting.Mode)) return new(RecordingFailure.NoRoom);
            if (!RecordingRules.TakesUploads(meeting.Mode)) return new(RecordingFailure.HybridLiveOnly);
            return RecordingRules.UploadAllowed(meeting.Status) ? new() : new(RecordingFailure.Locked);
        }
        catch (PersistenceException ex)
        {
            logger.LogError(ex.InnerException ?? ex, "Failed to check recording upload for {MeetingId}", meetingId);
            return new(RecordingFailure.SaveFailed);
        }
    }

    public async Task<RecordingOutcome> AddAsync(Guid meetingId, Guid actorId, RecordingUpload upload, CancellationToken ct = default)
    {
        var kept = false;
        try
        {
            var outcome = await unitOfWork.ExecuteAsync(async token =>
            {
                var meeting = await meetings.FindWorkflowAsync(meetingId, true, token);
                if (!await meetings.IsUserActiveAsync(actorId, token)) return new RecordingOutcome(RecordingFailure.Inactive);
                if (meeting is null || !RecordingRules.CanListen(meeting, actorId)) return new(RecordingFailure.NotFound);
                if (!RecordingRules.IsSecretary(meeting, actorId)) return new(RecordingFailure.Forbidden);
                if (!RecordingRules.HasRoom(meeting.Mode)) return new(RecordingFailure.NoRoom);
                if (!RecordingRules.TakesUploads(meeting.Mode)) return new(RecordingFailure.HybridLiveOnly);
                if (!RecordingRules.UploadAllowed(meeting.Status)) return new(RecordingFailure.Locked);
                var errors = RecordingRules.Validate(upload);
                if (errors.Count > 0) return new(RecordingFailure.Invalid, Errors: errors);

                var now = clock.GetUtcNow();
                var purpose = string.IsNullOrWhiteSpace(upload.ConsentPurpose) ? RecordingRules.DefaultPurpose : upload.ConsentPurpose.Trim();
                var recording = new Recording
                {
                    MeetingId = meetingId, Source = upload.Source, Status = RecordingStatus.Available,
                    FileName = upload.FileName, StoragePath = upload.StoragePath, ContentType = upload.ContentType,
                    ByteSize = upload.ByteSize, DurationMs = upload.DurationMs ?? 0, ConsentObtainedAt = now,
                    ConsentPurpose = purpose, RetainUntil = now.AddDays(options.Value.RetentionDays),
                    CreatedById = actorId, CreatedAt = now, UpdatedAt = now,
                    // SCRUM-31: speech to text starts on its own; TranscriptionWorker picks this up.
                    Transcript = new Transcript { CreatedAt = now, UpdatedAt = now },
                };
                recordings.Add(recording);
                await audit.RecordAsync(AuditActions.RecordingUploaded, AuditActions.RecordingObjectType, recording.Id, actorId,
                    new { meetingId, upload.FileName, upload.ByteSize, source = upload.Source.ToString(), purpose,
                        retainUntil = recording.RetainUntil }, token);
                await unitOfWork.SaveChangesAsync(token);
                return new RecordingOutcome(RecordingId: recording.Id);
            }, TransactionMode.ReadCommitted, ct);
            kept = outcome.Failure == RecordingFailure.None;
            if (kept) await PublishAsync(meetingId, ct);
            return outcome;
        }
        catch (PersistenceException ex)
        {
            logger.LogError(ex.InnerException ?? ex, "Failed to store recording for {MeetingId}", meetingId);
            return new(RecordingFailure.SaveFailed);
        }
        finally
        {
            // Whatever refused the upload, the bytes already on disk are someone's voice: do not leave them behind.
            if (!kept) DeleteQuietly(upload.StoragePath);
        }
    }

    public async Task<RecordingOutcome> PlaybackAsync(Guid recordingId, Guid actorId, CancellationToken ct = default)
    {
        try
        {
            var recording = await ReadAsync(token => recordings.FindAsync(recordingId, false, token), ct);
            if (recording is null) return new(RecordingFailure.NotFound);
            var (meeting, failure) = await ReadAsync(token => ReadableMeetingAsync(recording.MeetingId, actorId, token), ct);
            if (meeting is null) return new(failure);
            if (recording.Status != RecordingStatus.Available) return new(RecordingFailure.NotFound);
            // SCRUM-290: the audio is fetched without a token, so who listened to a Secret meeting is recorded when the link
            // is handed out, and no row means no link (as BR-011 for its documents). The player asks again every few seconds
            // while the light copy is made, and once a link expires: one row per listener and link lifetime.
            if (meeting.Sensitivity == Sensitivity.Secret && !await audit.RecordedWithinAsync(AuditActions.RecordingPlayed,
                    recording.Id, actorId, TimeSpan.FromMinutes(options.Value.PlaybackUrlMinutes), ct))
                await audit.RecordAsync(AuditActions.RecordingPlayed, AuditActions.RecordingObjectType, recording.Id, actorId,
                    new { recording.MeetingId, recording.FileName, sensitivity = meeting.Sensitivity.ToString() }, ct);
            var playback = signer.Sign(recordingId, clock.GetUtcNow());
            // ADR-0094: a WAV plays from its light copy once it is made; until then from the file, and the player asks again.
            return playbackCopies.Check(new(recording.StoragePath, recording.ContentType, recording.FileName)) switch
            {
                PlaybackCopyState.Ready => new(Data: playback with { Url = playback.Url + "&copy=1" }),
                PlaybackCopyState.Preparing => new(Data: playback with { Preparing = true }),
                _ => new(Data: playback),
            };
        }
        catch (PersistenceException ex)
        {
            logger.LogError(ex.InnerException ?? ex, "Failed to sign playback for {RecordingId}", recordingId);
            return new(RecordingFailure.ReadFailed);
        }
    }

    public async Task<RecordingOutcome> DownloadAsync(Guid recordingId, Guid actorId, CancellationToken ct = default)
    {
        try
        {
            var recording = await ReadAsync(token => recordings.FindAsync(recordingId, false, token), ct);
            if (recording is null) return new(RecordingFailure.NotFound);
            var (meeting, failure) = await ReadAsync(token => ReadableMeetingAsync(recording.MeetingId, actorId, token), ct);
            if (meeting is null) return new(failure);
            if (recording.Status != RecordingStatus.Available) return new(RecordingFailure.NotFound);
            if (RecordingRules.Export(meeting, actorId) is not RecordingFailure.None and var refused) return new(refused);
            // ADR-0069: saved as MP3. Refused here, where the screen can say why, rather than by a link that fails.
            if (!RecordingRules.IsMp3(recording.ContentType) && !await transcoder.IsAvailableAsync(ct))
                return new(RecordingFailure.Mp3Unavailable);
            // Logged when the link is handed out: the file itself is fetched by the browser without a token.
            await audit.RecordAsync(AuditActions.RecordingDownloaded, AuditActions.RecordingObjectType, recording.Id, actorId,
                new { recording.MeetingId, recording.FileName, recording.ByteSize, format = "mp3" }, ct);
            return new(Data: signer.Sign(recordingId, clock.GetUtcNow(), download: true));
        }
        catch (PersistenceException ex)
        {
            logger.LogError(ex.InnerException ?? ex, "Failed to sign a download of {RecordingId}", recordingId);
            return new(RecordingFailure.ReadFailed);
        }
    }

    public async Task<StoredRecordingFile?> FindPlayableAsync(Guid recordingId, CancellationToken ct = default)
    {
        var recording = await ReadAsync(token => recordings.FindAsync(recordingId, false, token), ct);
        return recording is { Status: RecordingStatus.Available }
            ? new(recording.StoragePath, recording.ContentType, recording.FileName) : null;
    }

    public async Task<RecordingOutcome> EraseAsync(Guid recordingId, Guid actorId, CancellationToken ct = default)
    {
        try
        {
            IReadOnlyList<string>? paths = null;
            var outcome = await unitOfWork.ExecuteAsync(async token =>
            {
                var recording = await recordings.FindAsync(recordingId, true, token);
                if (recording is null) return new RecordingOutcome(RecordingFailure.NotFound);
                var meeting = await meetings.FindWorkflowAsync(recording.MeetingId, false, token);
                if (!await meetings.IsUserActiveAsync(actorId, token)) return new(RecordingFailure.Inactive);
                if (meeting is null || !RecordingRules.CanListen(meeting, actorId)) return new(RecordingFailure.NotFound);
                if (!RecordingRules.IsSecretary(meeting, actorId)) return new(RecordingFailure.Forbidden);
                if (recording.Status == RecordingStatus.Deleted) return new(RecordingId: recording.Id);
                // A take still streaming is saved first (switching the mic off), then erased like any recording.
                if (recording.Status == RecordingStatus.Pending) return new(RecordingFailure.TakeOpen);
                paths = await MarkErasedAsync(recording, actorId, "request", token);
                return new RecordingOutcome(RecordingId: recording.Id);
            }, TransactionMode.ReadCommitted, ct);
            if (paths is not null)
            {
                foreach (var path in paths) DeleteQuietly(path);
                if (await ReadAsync(token => recordings.FindAsync(recordingId, false, token), ct) is { } erased) await PublishAsync(erased.MeetingId, ct);
            }
            return outcome;
        }
        catch (PersistenceException ex)
        {
            logger.LogError(ex.InnerException ?? ex, "Failed to erase recording {RecordingId}", recordingId);
            return new(RecordingFailure.SaveFailed);
        }
    }

    public async Task<int> EraseExpiredAsync(CancellationToken ct = default)
    {
        var erased = 0;
        foreach (var id in await ReadAsync(token => recordings.ListExpiredAsync(clock.GetUtcNow(), 50, token), ct))
        {
            IReadOnlyList<string>? paths = null;
            await unitOfWork.ExecuteAsync(async token =>
            {
                var recording = await recordings.FindAsync(id, true, token);
                if (recording is { Status: not RecordingStatus.Deleted, RetainUntil: { } until } && until < clock.GetUtcNow())
                    paths = await MarkErasedAsync(recording, null, "retention", token);
                return 0;
            }, TransactionMode.ReadCommitted, ct);
            if (paths is null) continue;
            foreach (var path in paths) DeleteQuietly(path);
            erased++;
        }
        return erased;
    }

    /// <summary>
    /// The row is kept and marked, the transcript made from it goes with the audio: a transcript is the same speech
    /// in another form. The file itself is deleted by the caller once the transaction has committed, so a rollback
    /// never leaves a row pointing at bytes that are already gone. The room mic's recording is also in the meeting's
    /// combined recording (ADR-0061), which is erased with it (ADR-0067): its file is the second one returned.
    /// </summary>
    private async Task<IReadOnlyList<string>> MarkErasedAsync(Recording recording, Guid? actorId, string reason, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var path = recording.StoragePath;
        var mixed = RecordingRules.IsRoomMic(recording)
            ? await combined.SourceRemovedAsync(recording.MeetingId, rebuild: false, actorId, ct) : null;
        recording.Status = RecordingStatus.Deleted;
        recording.DeletedAt = now;
        recording.UpdatedAt = now;
        await recordings.DeleteTranscriptAsync(recording.Id, ct);
        await audit.RecordAsync(AuditActions.RecordingErased, AuditActions.RecordingObjectType, recording.Id, actorId,
            new { recording.MeetingId, recording.FileName, reason }, ct);
        await unitOfWork.SaveChangesAsync(ct);
        return mixed is null ? [path] : [path, mixed];
    }

    /// <summary>A read outside any transaction, its storage failure translated (rule R8).</summary>
    private Task<T> ReadAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken ct)
        => unitOfWork.ExecuteAsync(work, TransactionMode.None, ct);

    private async Task<(Meeting? Meeting, RecordingFailure Failure)> ReadableMeetingAsync(Guid meetingId, Guid actorId,
        CancellationToken ct)
    {
        if (!await meetings.IsUserActiveAsync(actorId, ct)) return (null, RecordingFailure.Inactive);
        var meeting = await meetings.FindWorkflowAsync(meetingId, false, ct);
        return meeting is not null && RecordingRules.CanListen(meeting, actorId)
            ? (meeting, RecordingFailure.None) : (null, RecordingFailure.NotFound);
    }

    private async Task PublishAsync(Guid meetingId, CancellationToken ct)
    {
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(2));
            await publisher.PublishAsync(new(Guid.CreateVersion7(), meetingId, RecordingRules.RecordingsChanged, clock.GetUtcNow()),
                timeout.Token);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Could not publish recordings change for {MeetingId}", meetingId);
        }
    }

    private void DeleteQuietly(string path)
    {
        try { storage.Delete(path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The row already says Deleted, so no row points at the file: the retention job's orphan sweep deletes it.
            logger.LogError(ex, "Could not delete recording file {Path}", path);
        }
    }

    private static RecordingView View(Recording r, bool secretary, bool export) => new(r.Id, r.FileName, r.ContentType,
        r.ByteSize, r.DurationMs, r.Source.ToString(), r.Status.ToString(), r.CreatedAt, r.CreatedBy.FullName,
        r.ConsentObtainedAt, r.ConsentPurpose, r.RetainUntil, r.DeletedAt, secretary && r.Status == RecordingStatus.Available,
        r.Transcript?.Status.ToString() ?? "None", export && r.Status == RecordingStatus.Available, r.CreatedById, r.Takes,
        secretary && r.Status == RecordingStatus.Pending, r.Transcript?.ProgressPercent ?? 0, r.Transcript?.ProcessingStartedAt,
        r.Transcript?.CompletedAt);
}
