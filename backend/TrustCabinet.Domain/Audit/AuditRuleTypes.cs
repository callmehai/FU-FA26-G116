using TrustCabinet.Domain.Enums;
using TrustCabinet.Domain.Participants;

namespace TrustCabinet.Domain.Audit;

/// <summary>
/// The action codes this story writes. Constants rather than literals scattered across the
/// service, because a typo in one of them produces a row that no later query finds.
/// </summary>
public static class AuditActions
{
    public const string UserCreated = "user.created";
    public const string UserUpdated = "user.updated";
    public const string UserDeactivated = "user.deactivated";
    public const string UserReactivated = "user.reactivated";

    /// <summary>
    /// A Google identity was linked to an account at its first Google sign-in (ADR-0009). The
    /// actor is the account itself: nobody else was involved.
    /// </summary>
    public const string UserGoogleLinked = "user.google_linked";

    /// <summary>UC-07 — an administrator had a reset link emailed to the account.</summary>
    public const string UserPasswordResetRequested = "user.password_reset_requested";

    /// <summary>
    /// UC-07's link was used and the password changed. The actor is the account itself — the
    /// administrator only sent the link, they never learn or choose the password.
    /// </summary>
    public const string UserPasswordReset = "user.password_reset";

    /// <summary>What <c>AuditLogEntry.ObjectType</c> carries for all of the above.</summary>
    public const string UserObjectType = "User";

    /// <summary>
    /// UC-10 — an administrator changed what a role may do (SCRUM-60). <c>AuditLogEntry</c> names
    /// "changing a person's rights" as something that has to be recorded, and this changes it for
    /// everyone holding the role at once.
    /// </summary>
    public const string RolePermissionsUpdated = "role.permissions.updated";

    /// <summary>UC-11a — an administrator created a role (SCRUM-63).</summary>
    public const string RoleCreated = "role.created";

    /// <summary>UC-11b — an administrator renamed a role or changed its description.</summary>
    public const string RoleUpdated = "role.updated";

    /// <summary>
    /// UC-11c — an administrator deleted a role. Its name and capabilities travel in the details,
    /// because the cascade has removed both from the database by the time anyone reads this row.
    /// </summary>
    public const string RoleDeleted = "role.deleted";

    /// <summary>
    /// What <c>AuditLogEntry.ObjectType</c> carries for every role action above. The row's
    /// <c>ObjectId</c> is the role's id — roles are rows since ADR-0008.
    /// </summary>
    public const string RoleObjectType = "Role";

    /// <summary>SCRUM-29 — a secretary stored a recording, after confirming the participants were told.</summary>
    public const string RecordingUploaded = "recording.uploaded";

    /// <summary>
    /// The audio bytes of a recording were erased — on a secretary's request or because the retention period
    /// ran out (the details say which). The row stays, so the erasure itself can be shown to have happened.
    /// </summary>
    public const string RecordingErased = "recording.erased";

    public const string RecordingObjectType = "Recording";

    /// <summary>
    /// ADR-0067 — the retention job deleted audio files under the recordings folder that no recording or sentence points
    /// at any more (a failed delete, an upload cut off, a crash mid-mix). One row per run, with the count and bytes in the
    /// details; no actor and no object, since the files never had a row of their own.
    /// </summary>
    public const string RecordingOrphanFilesDeleted = "recording.orphan_files_deleted";

    /// <summary>What <c>AuditLogEntry.ObjectType</c> carries for <see cref="RecordingOrphanFilesDeleted"/>.</summary>
    public const string RecordingStorageObjectType = "RecordingStorage";

    // PO 19/11/2026 — every clean-up job leaves a row, so the log shows the system clears out what it no longer needs.
    // Like RecordingOrphanFilesDeleted: one row per run and kind, written only when the run removed something, with no
    // actor (the system did it) and no object id (a run removes many rows); the counts and the cutoff are in the details.

    /// <summary>ADR-0067 — the retention job deleted notifications read over 90 days ago or created over 180 days ago.</summary>
    public const string NotificationsPurged = "notification.purged";

    public const string NotificationObjectType = "Notification";

    /// <summary>ADR-0067 — the retention job deleted guests' one-time codes a day past their expiry (BR-053, BR-054).</summary>
    public const string GuestCodesPurged = "guest.codes_purged";

    public const string GuestVerificationCodeObjectType = "GuestVerificationChallenge";

    /// <summary>
    /// ADR-0067 — the retention job cleared the body, HTML and calendar attachment of emails sent or given up on over
    /// 30 days ago. The rows stay: who was sent what subject and when is still the record that it went.
    /// </summary>
    public const string EmailBodiesCleared = "email.bodies_cleared";

    public const string EmailObjectType = "EmailMessage";

    /// <summary>
    /// SCRUM-109, BR-110 — the recording retention job deleted per-mic sentences past the retention period, with their
    /// audio. A recording past it is recorded one by one as <see cref="RecordingErased"/>; sentences are many and short.
    /// </summary>
    public const string SpeechClipsExpired = "speech_clip.expired_erased";

    /// <summary>
    /// BR-077 — the orphan purge deleted the stored bytes of document files no library or meeting document points at any
    /// more. The <c>stored_files</c> rows stay, stamped <c>PurgedAt</c>.
    /// </summary>
    public const string DocumentOrphanFilesPurged = "document.orphan_files_purged";

    public const string StoredFileObjectType = "StoredFile";

    /// <summary>
    /// ADR-0041 — the Secretary switched the room mic on (a take opened), or a take was saved: appended to the meeting's
    /// room recording, kept as the first one, or dropped because the mic heard nothing. Who closed it is the actor; the
    /// server closing a take left idle has none.
    /// </summary>
    public const string RecordingTakeStarted = "recording.take_started";
    public const string RecordingTakeSaved = "recording.take_saved";

    /// <summary>A take erased from a room recording; the details say which, how long, and how many lines went with it.</summary>
    public const string RecordingTakeDeleted = "recording.take_deleted";

    /// <summary>SCRUM-35 — a person agreed to Voice ID; the notice version and purpose they agreed to are in the details.</summary>
    public const string VoiceConsentGranted = "voice.consent_granted";

    /// <summary>A person agreed to a newer Voice ID notice while consenting already; the details name both versions.</summary>
    public const string VoiceConsentRenewed = "voice.consent_renewed";

    /// <summary>
    /// A person's Voice ID ended; the details say why (<c>withdrawn</c>, <c>accountDeactivated</c>, ADR-0107's
    /// <c>refused</c> and <c>unconfirmed</c>) and how many samples were erased with it.
    /// </summary>
    public const string VoiceConsentWithdrawn = "voice.consent_withdrawn";

    /// <summary>
    /// ADR-0107 — a person confirmed, themself, the consent a holder of "Thu giọng mẫu hộ" recorded for them; the details
    /// name that collector and the notice versions.
    /// </summary>
    public const string VoiceConsentConfirmed = "voice.consent_confirmed";

    public const string VoiceSampleAdded = "voice.sample_added";

    /// <summary>A sample deleted by its owner or a collector, or by the retention job (ADR-0107, <c>reason: "expired"</c>).</summary>
    public const string VoiceSampleDeleted = "voice.sample_deleted";

    /// <summary>
    /// ADR-0060 — a meeting's Secretary listened to a sample they took for someone else. The owner's own listening is not
    /// audited; anyone else hearing a person's biometric sample is.
    /// </summary>
    public const string VoiceSamplePlayed = "voice.sample_played";
    public const string VoiceConsentObjectType = "VoiceConsent";
    public const string VoiceSampleObjectType = "VoiceSample";

    /// <summary>A secretary said who a voice in a recording is — or cleared it. The machine's suggestion travels along.</summary>
    public const string TranscriptSpeakerAssigned = "transcript.speaker_assigned";
    public const string TranscriptSegmentSpeakerAssigned = "transcript.segment_speaker_assigned";

    /// <summary>
    /// ADR-0077 — a recording was transcribed again and the system carried the Secretary's hand corrections (names given
    /// to voices, edited lines, lines moved to another voice) into the new transcript. No actor: the system did it. The
    /// details count what was carried and list, without their text, the corrections no line of the new run matched.
    /// </summary>
    public const string TranscriptCorrectionsCarried = "transcript.corrections_carried";
    public const string TranscriptSpeakerObjectType = "TranscriptSpeaker";

    /// <summary>SCRUM-109 — the Secretary corrected the machine's text of one per-mic sentence.</summary>
    public const string SpeechClipEdited = "speech_clip.edited";

    /// <summary>A per-mic sentence was taken out — by its speaker or the Secretary (the details say which).</summary>
    public const string SpeechClipDeleted = "speech_clip.deleted";

    /// <summary>The Chair or a Secretary took a per-mic sentence out of the record, or put it back (reason in details).</summary>
    public const string SpeechClipExcluded = "speech_clip.excluded";
    public const string SpeechClipRestored = "speech_clip.restored";

    /// <summary>The Chair or a Secretary saved the per-mic transcript, a recording's transcript, or a recording's file.</summary>
    public const string SpeechClipsExported = "speech_clip.exported";
    public const string TranscriptExported = "transcript.exported";
    public const string RecordingDownloaded = "recording.downloaded";

    /// <summary>
    /// SCRUM-290 — a link to listen to a Secret meeting's recording was handed out: the audio is fetched by the browser
    /// without a token, so this is the only trace of who listened. Once per listener, recording and link lifetime.
    /// </summary>
    public const string RecordingPlayed = "recording.played";

    /// <summary>A Secretary corrected a transcript segment, or queued a finished transcript to be made again.</summary>
    public const string TranscriptSegmentEdited = "transcript.segment_edited";
    public const string TranscriptRerun = "transcript.rerun";
    public const string SpeechClipObjectType = "SpeechClip";

    public const string MeetingObjectType = "Meeting";

    /// <summary>
    /// SCRUM-28 — the meeting ended with a vote still a draft, so the system deleted it (PO 08/11/2026). No actor: the
    /// system did it; the Chair who ended the meeting, the meeting and what the draft said travel in the details,
    /// because the row they describe is gone by the time anyone reads this one.
    /// </summary>
    public const string VoteDraftDeletedOnMeetingEnd = "vote.draft_deleted_on_meeting_end";

    /// <summary>
    /// ADR-0067 — the same for a meeting that was cancelled (by its organizer or by the system, BR-029): a draft of a
    /// meeting that will never start can never be opened. The details carry <c>cancelledById</c> instead of
    /// <c>endedById</c>.
    /// </summary>
    public const string VoteDraftDeletedOnMeetingCancel = "vote.draft_deleted_on_meeting_cancel";

    /// <summary>What <c>AuditLogEntry.ObjectType</c> carries for the action above; the <c>ObjectId</c> is the vote's id.</summary>
    public const string VoteObjectType = "VotingSession";

    /// <summary>
    /// UC-35b — a document of a Secret meeting was opened in the viewer (BR-009–BR-011). A Secret meeting's documents
    /// cannot be downloaded (BR-081).
    /// </summary>
    public const string DocumentViewed = "document.viewed";

    /// <summary>
    /// UC-35b AF-1, ADR-0089 — an internal user downloaded a document of an Internal meeting (BR-010). A Guest cannot
    /// (MSG485), and a Normal meeting's downloads are not audited.
    /// </summary>
    public const string DocumentDownloaded = "document.downloaded";

    /// <summary>
    /// What <c>AuditLogEntry.ObjectType</c> carries for the two above. The <c>ObjectId</c> is the
    /// MeetingDocument, since that is what the reader opened; the meeting goes in the details.
    /// </summary>
    public const string MeetingDocumentObjectType = "MeetingDocument";

    /// <summary>
    /// PO 27/10/2026 — an administrator read a deactivated person's personal library, to recover their documents.
    /// The <c>ObjectId</c> is the owner; the details say which folder was listed or which document was opened.
    /// </summary>
    public const string PersonalLibraryRead = "library.read";

    /// <summary>
    /// SCRUM-59 — a verified guest was given a room token after confirming the recording notice. There is no actor
    /// (guests are not users); the <c>ObjectId</c> is the guest session, the details carry the meeting, invitation,
    /// self-declared name and the notice, and the row's IP is the guest's. The visit itself is in <c>call_participants</c>.
    /// </summary>
    public const string CallGuestAdmitted = "call.guest_admitted";

    public const string GuestSessionObjectType = "GuestSession";

    /// <summary>
    /// BR-009–BR-011 — a password or Google sign-in succeeded. The actor and the object are the account; the details carry the
    /// method, never the password or a token.
    /// </summary>
    public const string SignedIn = "auth.signed_in";

    /// <summary>
    /// BR-009–BR-011 — a sign-in to an existing account was refused: wrong password, or the account is deactivated. The actor
    /// is the account the attempt was made in the name of, so filtering by that account shows its failed attempts too;
    /// whoever typed the password is not known. An email matching no account is not recorded — it may be a password
    /// typed into the wrong box.
    /// </summary>
    public const string SignInFailed = "auth.sign_in_failed";

    /// <summary>BR-009–BR-011 — a Guest typed the right one-time code (UC-04). No actor; the invitation is in the details.</summary>
    public const string GuestVerified = "guest.verified";

    /// <summary>BR-009–BR-011 — the Chair approved minutes, which issues them (BR-137, BR-138); a correction is issued the same way.</summary>
    public const string MinutesIssued = "minutes.issued";

    /// <summary>
    /// SCRUM-36, UC-61 — the Chair or the Secretary reviewed the AI draft after confirming they had read it (Lộc 30/11/2026).
    /// The <c>ObjectId</c> is the meeting (one draft per meeting); the details name the draft and a hash of the text reviewed.
    /// </summary>
    public const string SummaryReviewed = "summary.reviewed";

    /// <summary>
    /// SCRUM-36, UC-58 — the Chair or the Secretary asked the AI for a draft (Lộc 12/12/2026). The <c>ObjectId</c> is the
    /// meeting; the details name the draft and the request time, which is how the log finds what the AI was given for that
    /// draft (ADR-0109). The input itself stays encrypted on the draft; the log copies none of it.
    /// </summary>
    public const string SummaryRequested = "summary.requested";

    /// <summary>UC-69, UC-71, ADR-0089 — someone downloaded the minutes of an Internal meeting as Word or PDF (BR-010).</summary>
    public const string MinutesDownloaded = "minutes.downloaded";

    public const string MinutesObjectType = "MeetingMinutes";

    /// <summary>
    /// ADR-0115 — an administrator reworded one instruction the AI draft gives the model, or put it back to the default.
    /// The details carry the text before and after: it changes every draft written afterwards.
    /// </summary>
    public const string AiPromptUpdated = "ai_prompt.updated";

    public const string AiPromptReset = "ai_prompt.reset";

    /// <summary>The <c>ObjectType</c> of both; the <c>ObjectId</c> is the <c>ai_prompts</c> row.</summary>
    public const string AiPromptObjectType = "AiPrompt";

    /// <summary>The Secretary saved attendance (UC-44); every changed entry, before and after, is in the details.</summary>
    public const string MeetingAttendanceRecorded = "meeting.attendance.recorded";

    /// <summary>
    /// A participant change, followed by the <c>ParticipantOperation</c> name as written since SCRUM-123
    /// ("meeting.participants.AddGuest"). Kept PascalCase: rows already stored carry it.
    /// </summary>
    public static string MeetingParticipants(ParticipantOperation operation) => "meeting.participants." + operation;

    /// <summary>
    /// BR-022, BR-023 — the code of the audit row written with each <c>MeetingStatusHistory</c> row, one per lifecycle action.
    /// </summary>
    public static string MeetingHistory(MeetingHistoryAction action) => action switch
    {
        MeetingHistoryAction.Create => "meeting.created",
        MeetingHistoryAction.SubmitForApproval => "meeting.submitted_for_approval",
        MeetingHistoryAction.Approve => "meeting.approved",
        MeetingHistoryAction.Reject => "meeting.rejected",
        MeetingHistoryAction.ReturnToDraft => "meeting.returned_to_draft",
        MeetingHistoryAction.Publish => "meeting.published",
        MeetingHistoryAction.TransferOrganizer => "meeting.organizer_transferred",
        MeetingHistoryAction.Reschedule => "meeting.rescheduled",
        MeetingHistoryAction.Start => "meeting.started",
        MeetingHistoryAction.End => "meeting.ended",
        MeetingHistoryAction.Cancel => "meeting.cancelled",
        MeetingHistoryAction.AutoCancel => "meeting.auto_cancelled",
        MeetingHistoryAction.AutoEnd => "meeting.auto_ended",
        _ => "meeting.status_changed",
    };

    /// <summary>
    /// SCRUM-142 — every step of a calendar share (BR-009–BR-011). The <c>ObjectId</c> is the share; the details name both people,
    /// the level and the range, before and after for a change, and the reason for a stop. A system close has no actor.
    /// </summary>
    public const string CalendarShareRequested = "calendar_share.requested";
    public const string CalendarShareShared = "calendar_share.shared";
    public const string CalendarShareAccepted = "calendar_share.accepted";
    public const string CalendarShareDeclined = "calendar_share.declined";
    public const string CalendarShareChangeRequested = "calendar_share.change_requested";
    public const string CalendarShareChangeAccepted = "calendar_share.change_accepted";
    public const string CalendarShareChangeDeclined = "calendar_share.change_declined";
    public const string CalendarShareUpdated = "calendar_share.updated";
    public const string CalendarShareWithdrawn = "calendar_share.withdrawn";
    public const string CalendarShareChangeWithdrawn = "calendar_share.change_withdrawn";
    public const string CalendarShareEnded = "calendar_share.ended";
    public const string CalendarShareStopped = "calendar_share.stopped";
    /// <summary>A share past its end date (BR-142, BR-143) closed when a new share of the same pair was sent. No notification.</summary>
    public const string CalendarShareClosedAfterEndDate = "calendar_share.closed_after_end_date";
    public const string CalendarShareObjectType = "CalendarShare";

    /// <summary>
    /// SCRUM-38, UC-79b — a user exported the meeting report to Excel (BR-009–BR-011). No object id: the report is not a row.
    /// The details carry the period; viewing the report on screen is not recorded.
    /// </summary>
    public const string ReportExported = "report.exported";

    public const string ReportObjectType = "Report";
}
