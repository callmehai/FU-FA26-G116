using TrustCabinet.Domain.Entities;

namespace TrustCabinet.Application.Audit;

/// <summary>Writes the audit log. Append-only: nothing here updates or deletes a row (BR-012).</summary>
public interface IAuditLogRepository
{
    /// <summary>Stages the row; it is written by the next <c>IUnitOfWork.SaveChangesAsync</c>.</summary>
    void Add(AuditLogEntry entry);

    /// <summary>Whether a row of the action, object and actor was written at or after <paramref name="since"/>.</summary>
    Task<bool> ExistsSinceAsync(string action, Guid objectId, Guid actorId, DateTimeOffset since, CancellationToken ct);

    /// <summary>One row by its id, untracked; null when there is none.</summary>
    Task<AuditLogEntry?> FindAsync(Guid id, CancellationToken ct);
}
