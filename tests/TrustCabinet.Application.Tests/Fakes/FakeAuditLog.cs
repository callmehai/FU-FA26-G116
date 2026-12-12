using TrustCabinet.Application.Audit;
using TrustCabinet.Domain.Entities;

namespace TrustCabinet.Application.Tests.Fakes;

/// <summary>The audit log in a list, as both its writer and its reader. Filters by actor only.</summary>
public sealed class FakeAuditLog : IAuditLogRepository, IAuditLogQuery
{
    public List<AuditLogEntry> Rows { get; } = [];
    public Dictionary<Guid, AuditLogPerson> Users { get; } = [];
    /// <summary>The object names, by the object's id.</summary>
    public Dictionary<Guid, AuditLogObject> Objects { get; } = [];
    public Dictionary<Guid, AuditLogPerson> Invitations { get; } = [];

    /// <summary>Every read, in order: <c>count</c>, <c>page</c>, <c>names</c>.</summary>
    public List<string> Reads { get; } = [];

    /// <summary>Thrown by every read, in place of answering.</summary>
    public Exception? Fail { get; set; }

    public void Add(AuditLogEntry entry) => Rows.Add(entry);

    public Task<bool> ExistsSinceAsync(string action, Guid objectId, Guid actorId, DateTimeOffset since, CancellationToken ct)
        => Task.FromResult(Rows.Any(r => r.Action == action && r.ObjectId == objectId && r.ActorId == actorId && r.OccurredAt >= since));

    public Task<AuditLogEntry?> FindAsync(Guid id, CancellationToken ct)
        => Task.FromResult(Rows.FirstOrDefault(r => r.Id == id));

    public Task<int> CountAsync(AuditLogQuery query, CancellationToken ct = default)
        => Read("count", () => Filtered(query).Count());

    public Task<List<AuditLogEntry>> FindPageAsync(AuditLogQuery query, int skip, CancellationToken ct = default)
        => Read("page", () => Filtered(query).OrderByDescending(a => a.OccurredAt).ThenByDescending(a => a.Id)
            .Skip(skip).Take(query.PageSize).ToList());

    public Task<AuditLogNames> FindNamesAsync(
        List<Guid> userIds, List<Guid> invitationIds, Guid[] entryIds, CancellationToken ct = default)
        => Read("names", () => new AuditLogNames(
            Users.Where(u => userIds.Contains(u.Key)).ToDictionary(),
            Invitations.Where(i => invitationIds.Contains(i.Key)).ToDictionary(),
            Rows.Where(a => entryIds.Contains(a.Id) && a.ObjectId is { } id && Objects.ContainsKey(id))
                .ToDictionary(a => a.Id, a => Objects[a.ObjectId!.Value])));

    private IEnumerable<AuditLogEntry> Filtered(AuditLogQuery query)
        => Rows.Where(a => query.ActorUserId is not { } actor || a.ActorId == actor);

    private Task<T> Read<T>(string name, Func<T> answer)
    {
        Reads.Add(name);
        return Fail is { } failure ? Task.FromException<T>(failure) : Task.FromResult(answer());
    }
}
