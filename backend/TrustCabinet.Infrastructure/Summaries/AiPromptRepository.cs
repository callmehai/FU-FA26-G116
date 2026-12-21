using Microsoft.EntityFrameworkCore;
using TrustCabinet.Application.Summaries;
using TrustCabinet.Domain.Entities;

namespace TrustCabinet.Infrastructure.Summaries;

public sealed class AiPromptRepository(TrustCabinetDbContext db) : IAiPromptRepository
{
    public async Task<IReadOnlyList<AiPrompt>> ListAsync(CancellationToken ct = default)
        => await db.AiPrompts.AsNoTracking().Include(p => p.UpdatedBy).ToListAsync(ct);

    public Task<AiPrompt?> FindAsync(string key, CancellationToken ct = default)
        => db.AiPrompts.FirstOrDefaultAsync(p => p.Key == key, ct);

    public void Add(AiPrompt prompt) => db.AiPrompts.Add(prompt);

    public void Remove(AiPrompt prompt) => db.AiPrompts.Remove(prompt);
}
