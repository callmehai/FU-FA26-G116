namespace TrustCabinet.Application.Audit;

/// <summary>
/// The <c>:Audit Service</c> participant of UC-06a, UC-06b, UC-06c — writes the business evidence
/// that something was done and by whom.
///
/// Not application logging. <c>AuditLogEntry</c> says it: this is append-only evidence, kept
/// because "who deactivated this person, and when?" has to be answerable months later, while
/// technical logs get rotated away and nobody treats them as authoritative.
/// </summary>
public interface IAuditService
{
    /// <summary>
    /// Records one action. <paramref name="details"/> is free-form JSON-serialisable data kept
    /// alongside the row — what changed, typically.
    ///
    /// Never put a password, a hash or a token in it: the audit log is read by more people than
    /// the users table, and it is deliberately never deleted.
    /// </summary>
    Task RecordAsync(
        string action,
        string objectType,
        Guid? objectId,
        Guid? actorId,
        object? details = null,
        CancellationToken ct = default);

    /// <summary>
    /// Whether <paramref name="actorId"/> already has a <paramref name="action"/> row about <paramref name="objectId"/>
    /// written within the last <paramref name="window"/>: for actions a screen asks for again and again, which are
    /// recorded once per window rather than once per request.
    /// </summary>
    Task<bool> RecordedWithinAsync(string action, Guid objectId, Guid actorId, TimeSpan window, CancellationToken ct = default);
}
