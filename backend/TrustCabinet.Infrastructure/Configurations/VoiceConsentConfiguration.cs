using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TrustCabinet.Domain.Entities;

namespace TrustCabinet.Infrastructure.Configurations;

public class VoiceConsentConfiguration : IEntityTypeConfiguration<VoiceConsent>
{
    public void Configure(EntityTypeBuilder<VoiceConsent> builder)
    {
        builder.Property(c => c.NoticeVersion).HasMaxLength(32).IsRequired();
        builder.Property(c => c.Purpose).HasMaxLength(1000).IsRequired();

        // One standing consent per person, for both sets of samples (ADR-0060), held by the database rather than by a
        // check two requests could both pass.
        builder.HasIndex(c => c.UserId).IsUnique().HasFilter("withdrawn_at IS NULL");

        builder.HasOne(c => c.User).WithMany().HasForeignKey(c => c.UserId).OnDelete(DeleteBehavior.Restrict);

        // ADR-0107: the collector who agreed for the person, until the person confirms or refuses it themself.
        builder.HasOne(c => c.GrantedBy).WithMany().HasForeignKey(c => c.GrantedById).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(c => c.GrantedById);
    }
}
