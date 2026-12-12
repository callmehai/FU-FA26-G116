using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TrustCabinet.Domain.Entities;
using TrustCabinet.Infrastructure.Encryption;

namespace TrustCabinet.Infrastructure.Configurations;

public class VoteChoiceConfiguration : IEntityTypeConfiguration<VoteChoice>
{
    /// <summary>
    /// ADR-0105 — the option chosen, encrypted at rest and bound to its vote and its voter
    /// (<see cref="ColumnEncryption.ProtectChoice"/>). <see cref="VoteChoice.VotingOptionId"/> is not a column: the
    /// context seals it into this one when the choice is saved (<see cref="VoteChoiceSeal"/>), so no foreign key or index can point at the option, and
    /// the service checks the option belongs to the vote before a ballot is counted.
    /// </summary>
    public const string SealedOption = "SealedOption";

    public void Configure(EntityTypeBuilder<VoteChoice> builder)
    {
        builder.Ignore(c => c.VotingOptionId);
        builder.Property<string>(SealedOption).HasColumnName("voting_option").HasColumnType("text").IsRequired()
            .HasAnnotation(ColumnEncryption.Annotation, $"{AtRestKeyRing.Votes}|vote_choices.voting_option");

        // A public vote's result reads every choice in a session.
        builder.HasOne(c => c.VotingSession)
            .WithMany(v => v.Choices)
            .HasForeignKey(c => c.VotingSessionId)
            .OnDelete(DeleteBehavior.Cascade);

        // Only public votes write here, and each row names its voter. A choice naming nobody would be a secret
        // ballot stored where it can be paired with its receipt (BR-096, BR-097), so the database refuses it.
        builder.ToTable(t => t.HasCheckConstraint(
            "ck_vote_choices_one_voter", "num_nonnulls(voter_id, guest_invitation_id) = 1"));

        builder.HasOne(c => c.Voter)
            .WithMany()
            .HasForeignKey(c => c.VoterId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(c => c.GuestInvitation)
            .WithMany()
            .HasForeignKey(c => c.GuestInvitationId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
