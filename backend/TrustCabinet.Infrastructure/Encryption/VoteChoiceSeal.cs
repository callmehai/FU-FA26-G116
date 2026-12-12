using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using TrustCabinet.Domain.Entities;
using TrustCabinet.Infrastructure.Configurations;

namespace TrustCabinet.Infrastructure.Encryption;

/// <summary>
/// ADR-0105 — keeps <see cref="VoteChoice.VotingOptionId"/> working as a plain property although the column holds it sealed
/// to the vote and voter: <see cref="Seal"/> encrypts it into the shadow column before a new choice is saved, and the
/// interceptor opens it again on every choice read, tracked or not. Done in the context rather than in the repository so
/// any writer of a choice (a test fixture included) seals it.
/// </summary>
internal sealed class VoteChoiceSeal : IMaterializationInterceptor
{
    public static readonly VoteChoiceSeal Instance = new();

    public static void Seal(DbContext db)
    {
        foreach (var entry in db.ChangeTracker.Entries<VoteChoice>().Where(e => e.State == EntityState.Added))
        {
            var choice = entry.Entity;
            entry.Property<string>(VoteChoiceConfiguration.SealedOption).CurrentValue = ColumnEncryption.ProtectChoice(
                choice.VotingOptionId, choice.VotingSessionId, Voter(choice));
        }
    }

    public object InitializedInstance(MaterializationInterceptionData materializationData, object entity)
    {
        if (entity is VoteChoice choice)
        {
            choice.VotingOptionId = ColumnEncryption.UnprotectChoice(
                materializationData.GetPropertyValue<string>(VoteChoiceConfiguration.SealedOption),
                choice.VotingSessionId, Voter(choice));
        }
        return entity;
    }

    private static Guid Voter(VoteChoice choice)
        => choice.VoterId ?? choice.GuestInvitationId ?? throw new InvalidOperationException("A choice names its voter.");
}
