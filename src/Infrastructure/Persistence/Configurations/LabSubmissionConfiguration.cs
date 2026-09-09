using EducationAssistant.Domain.Labs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EducationAssistant.Infrastructure.Persistence.Configurations;

internal sealed class LabSubmissionConfiguration : IEntityTypeConfiguration<LabSubmission>
{
    public void Configure(EntityTypeBuilder<LabSubmission> builder)
    {
        builder.ToTable("lab_submission");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasColumnName("id")
            .ValueGeneratedOnAdd();

        builder.Property(x => x.StudentUserId)
            .HasColumnName("student_user_id")
            .IsRequired();

        builder.Property(x => x.LaboratoryWorkId)
            .HasColumnName("laboratory_work_id")
            .IsRequired();

        builder.Property(x => x.Component)
            .HasColumnName("component")
            .HasConversion<string>()
            .HasMaxLength(16)
            .IsRequired();

        builder.Property(x => x.AttemptNumber)
            .HasColumnName("attempt_number")
            .IsRequired();

        builder.Property(x => x.OriginalFileName)
            .HasColumnName("original_file_name")
            .IsRequired();

        builder.Property(x => x.ContentType)
            .HasColumnName("content_type");

        builder.Property(x => x.FileSizeBytes)
            .HasColumnName("file_size_bytes")
            .HasDefaultValue(0L)
            .IsRequired();

        builder.Property(x => x.Status)
            .HasColumnName("status")
            .HasConversion<string>()
            .IsRequired();

        builder.Property(x => x.ErrorMessage)
            .HasColumnName("error_message");

        builder.Property(x => x.CreatedAtUtc)
            .HasColumnName("created_at_utc")
            .HasDefaultValueSql("now()")
            .IsRequired();

        builder.Property(x => x.CompletedAtUtc)
            .HasColumnName("completed_at_utc");

        // FK to laboratory_work
        builder.HasOne(x => x.LaboratoryWork)
            .WithMany()
            .HasForeignKey(x => x.LaboratoryWorkId)
            .OnDelete(DeleteBehavior.Restrict);

        // One-to-one with result
        builder.HasOne(x => x.Result)
            .WithOne(x => x.Submission)
            .HasForeignKey<LabSubmissionResult>(x => x.LabSubmissionId)
            .OnDelete(DeleteBehavior.Cascade);

        // Unique: one attempt number per (student, lab, component)
        builder.HasIndex(x => new { x.StudentUserId, x.LaboratoryWorkId, x.Component, x.AttemptNumber })
            .IsUnique();

        // Listing submissions by student+lab+component, newest first
        builder.HasIndex(x => new { x.StudentUserId, x.LaboratoryWorkId, x.Component, x.CreatedAtUtc });

        // Teacher listing / analytics by lab
        builder.HasIndex(x => new { x.LaboratoryWorkId, x.Component });
    }
}
