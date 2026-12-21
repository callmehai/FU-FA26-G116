using TrustCabinet.Application.Summaries;
using TrustCabinet.Domain.Entities;

namespace TrustCabinet.Application.Tests.Fakes;

/// <summary>The reworded AI instructions in memory, one row per key as the unique index keeps it.</summary>
public sealed class FakeAiPromptRepository : IAiPromptRepository
{
    public List<AiPrompt> Rows { get; } = [];

    public Task<IReadOnlyList<AiPrompt>> ListAsync(CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<AiPrompt>>([.. Rows]);

    public Task<AiPrompt?> FindAsync(string key, CancellationToken ct = default)
        => Task.FromResult(Rows.SingleOrDefault(r => r.Key == key));

    public void Add(AiPrompt prompt) => Rows.Add(prompt);

    public void Remove(AiPrompt prompt) => Rows.Remove(prompt);
}
