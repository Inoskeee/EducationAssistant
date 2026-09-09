using EducationAssistant.Domain.Labs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EducationAssistant.Infrastructure.Persistence.Configurations;

internal sealed class LabAttemptAllowanceConfiguration : IEntityTypeConfiguration<LabAttemptAllowance>
{
    public void Configure(EntityTypeBuilder<LabAttemptAllowance> builder)
    {
        builder.ToTable("lab_attempt_allowance");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasColumnName("id")
            .ValueGeneratedOnAdd();

        builder.Property(x => x.LaboratoryWorkId)
            .HasColumnName("laboratory_work_id")
            .IsRequired();

        builder.Property(x => x.StudentUserId)
            .HasColumnName("student_user_id")
            .IsRequired();

        builder.Property(x => x.ExtraAttempts)
            .HasColumnName("extra_attempts")
            .IsRequired();

        builder.Property(x => x.Reason)
            .HasColumnName("reason");

        builder.Property(x => x.CreatedByUserId)
            .HasColumnName("created_by_user_id")
            .IsRequired();

        builder.Property(x => x.CreatedAtUtc)
            .HasColumnName("created_at_utc")
            .IsRequired();

        // Unique: one allowance row per (lab, student) — update ExtraAttempts to increase
        builder.HasIndex(x => new { x.LaboratoryWorkId, x.StudentUserId })
            .IsUnique();
    }
}
