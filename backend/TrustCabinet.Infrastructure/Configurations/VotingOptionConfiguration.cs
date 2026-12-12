using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TrustCabinet.Domain.Entities;
using TrustCabinet.Infrastructure.Encryption;

namespace TrustCabinet.Infrastructure.Configurations;

public class VotingOptionConfiguration : IEntityTypeConfiguration<VotingOption>
{
    public void Configure(EntityTypeBuilder<VotingOption> builder)
    {
        builder.Property(o => o.Label).HasMaxLength(200).IsRequired();
        // ADR-0105: the tally is encrypted at rest, so it is added to in the application (VoteRepository.CountBallotAsync),
        // not in SQL, and no check constraint can see it.
        builder.Property(o => o.BallotCount).IsEncryptedAtRest(AtRestKeyRing.Votes, "voting_options.ballot_count");

        // Options are written once when the session is created, so unlike agenda items there is no
        // reordering to trip over the uniqueness.
        builder.HasIndex(o => new { o.VotingSessionId, o.Position }).IsUnique();

        builder.HasOne(o => o.VotingSession)
            .WithMany(v => v.Options)
            .HasForeignKey(o => o.VotingSessionId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
