using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TrustCabinet.Domain.Entities;
using TrustCabinet.Domain.Summaries;
using TrustCabinet.Infrastructure.Encryption;

namespace TrustCabinet.Infrastructure.Configurations;

public class MeetingMinutesConfiguration : IEntityTypeConfiguration<MeetingMinutes>
{
    public void Configure(EntityTypeBuilder<MeetingMinutes> builder)
    {
        // Sanitized HTML (ADR-0055), within MinutesLimits.Content: the service checks the length, as the encrypted column
        // is longer than the text (ADR-0105). So does the reason it was returned for.
        builder.Property(m => m.Content).IsEncryptedAtRest(AtRestKeyRing.Minutes, "meeting_minutes.content");
        builder.Property(m => m.RejectionReason).IsEncryptedAtRest(AtRestKeyRing.Minutes, "meeting_minutes.rejection_reason");
        builder.Property(m => m.Status).HasConversion<string>().HasMaxLength(32).IsRequired();

        // A meeting can have several revisions, but only one of each number.
        builder.HasIndex(m => new { m.MeetingId, m.RevisionNumber }).IsUnique();

        builder.HasOne(m => m.Meeting)
            .WithMany(m => m.Minutes)
            .HasForeignKey(m => m.MeetingId)
            .OnDelete(DeleteBehavior.Cascade);

        // Restrict on the self-reference: a correction must never be able to erase the revision it
        // corrects, because the issued text is the thing people relied on.
        builder.HasOne(m => m.Supersedes)
            .WithMany()
            .HasForeignKey(m => m.SupersedesId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(m => m.CreatedBy)
            .WithMany()
            .HasForeignKey(m => m.CreatedById)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(m => m.LastEditedBy)
            .WithMany()
            .HasForeignKey(m => m.LastEditedById)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(m => m.ApprovedBy)
            .WithMany()
            .HasForeignKey(m => m.ApprovedById)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(m => m.SubmittedBy)
            .WithMany()
            .HasForeignKey(m => m.SubmittedById)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(m => m.ReturnedBy)
            .WithMany()
            .HasForeignKey(m => m.ReturnedById)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
