using EducationAssistant.Domain.Labs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EducationAssistant.Infrastructure.Persistence.Configurations;

internal sealed class LabSubmissionSuspiciousFragmentConfiguration
    : IEntityTypeConfiguration<LabSubmissionSuspiciousFragment>
{
    public void Configure(EntityTypeBuilder<LabSubmissionSuspiciousFragment> builder)
    {
        builder.ToTable("lab_submission_suspicious_fragment");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasColumnName("id")
            .ValueGeneratedOnAdd();

        builder.Property(x => x.LabSubmissionId)
            .HasColumnName("lab_submission_id")
            .IsRequired();

        builder.Property(x => x.FragmentType)
            .HasColumnName("fragment_type")
            .HasMaxLength(10)
            .IsRequired();

        builder.Property(x => x.Category)
            .HasColumnName("category")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(x => x.ConfidenceLevel)
            .HasColumnName("confidence_level")
            .HasMaxLength(16)
            .IsRequired();

        builder.Property(x => x.Confidence)
            .HasColumnName("confidence")
            .HasPrecision(4, 3)
            .IsRequired();

        builder.Property(x => x.SignalsJson)
            .HasColumnName("signals_json")
            .HasColumnType("text");

        builder.Property(x => x.Reason)
            .HasColumnName("reason")
            .IsRequired();

        builder.Property(x => x.Excerpt)
            .HasColumnName("excerpt")
            .IsRequired();

        builder.Property(x => x.FilePath)
            .HasColumnName("file_path");

        builder.Property(x => x.FunctionName)
            .HasColumnName("function_name")
            .HasMaxLength(200);

        builder.Property(x => x.LineStart)
            .HasColumnName("line_start");

        builder.Property(x => x.LineEnd)
            .HasColumnName("line_end");

        builder.Property(x => x.Section)
            .HasColumnName("section");

        builder.Property(x => x.Page)
            .HasColumnName("page");

        builder.Property(x => x.TeacherQuestionsJson)
            .HasColumnName("teacher_questions_json")
            .HasColumnType("text");

        builder.Property(x => x.DetectorModel)
            .HasColumnName("detector_model");

        builder.Property(x => x.DetectorSchemaVersion)
            .HasColumnName("detector_schema_version");

        builder.Property(x => x.DetectedAtUtc)
            .HasColumnName("detected_at_utc")
            .HasDefaultValueSql("now()")
            .IsRequired();

        builder.HasOne(x => x.Submission)
            .WithMany()
            .HasForeignKey(x => x.LabSubmissionId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => x.LabSubmissionId);
        builder.HasIndex(x => new { x.LabSubmissionId, x.Confidence });
    }
}
