using EducationAssistant.Domain.Labs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EducationAssistant.Infrastructure.Persistence.Configurations;

internal sealed class LaboratoryWorkStreamAssignmentConfiguration
    : IEntityTypeConfiguration<LaboratoryWorkStreamAssignment>
{
    public void Configure(EntityTypeBuilder<LaboratoryWorkStreamAssignment> builder)
    {
        builder.ToTable("laboratory_work_stream_assignment");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasColumnName("id")
            .ValueGeneratedOnAdd();

        builder.Property(x => x.LaboratoryWorkId)
            .HasColumnName("laboratory_work_id")
            .IsRequired();

        builder.Property(x => x.StreamId)
            .HasColumnName("stream_id")
            .IsRequired();

        builder.Property(x => x.AssignedAtUtc)
            .HasColumnName("assigned_at_utc")
            .IsRequired();

        builder.HasOne(x => x.Stream)
            .WithMany()
            .HasForeignKey(x => x.StreamId)
            .OnDelete(DeleteBehavior.Restrict);

        // Unique: one lab can be assigned to each stream only once
        builder.HasIndex(x => new { x.LaboratoryWorkId, x.StreamId })
            .IsUnique();

        builder.HasIndex(x => x.StreamId);
    }
}
