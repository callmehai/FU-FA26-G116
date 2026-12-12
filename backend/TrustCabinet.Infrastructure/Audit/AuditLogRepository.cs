using Microsoft.EntityFrameworkCore;
using TrustCabinet.Application.Audit;
using TrustCabinet.Domain.Entities;

namespace TrustCabinet.Infrastructure.Audit;

public sealed class AuditLogRepository(TrustCabinetDbContext db) : IAuditLogRepository
{
    public void Add(AuditLogEntry entry) => db.AuditLog.Add(entry);

    public Task<bool> ExistsSinceAsync(string action, Guid objectId, Guid actorId, DateTimeOffset since, CancellationToken ct)
        => db.AuditLog.AnyAsync(a => a.ObjectId == objectId && a.Action == action && a.ActorId == actorId
            && a.OccurredAt >= since, ct);

    public Task<AuditLogEntry?> FindAsync(Guid id, CancellationToken ct)
        => db.AuditLog.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id, ct);
}
