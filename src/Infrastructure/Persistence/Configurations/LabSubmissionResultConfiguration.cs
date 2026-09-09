using EducationAssistant.Domain.Labs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EducationAssistant.Infrastructure.Persistence.Configurations;

internal sealed class LabSubmissionResultConfiguration : IEntityTypeConfiguration<LabSubmissionResult>
{
    public void Configure(EntityTypeBuilder<LabSubmissionResult> builder)
    {
        builder.ToTable("lab_submission_result");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasColumnName("id")
            .ValueGeneratedOnAdd();

        builder.Property(x => x.LabSubmissionId)
            .HasColumnName("lab_submission_id")
            .IsRequired();

        builder.Property(x => x.SchemaVersion)
            .HasColumnName("schema_version")
            .IsRequired();

        builder.Property(x => x.Language)
            .HasColumnName("language")
            .IsRequired();

        builder.Property(x => x.DocumentTitle)
            .HasColumnName("document_title");

        builder.Property(x => x.AnalyzedAtUtc)
            .HasColumnName("analyzed_at_utc");

        builder.Property(x => x.ResultJson)
            .HasColumnName("result_json")
            .HasColumnType("jsonb")
            .IsRequired();

        builder.Property(x => x.IssuesTotal).HasColumnName("issues_total");
        builder.Property(x => x.IssuesHigh).HasColumnName("issues_high");
        builder.Property(x => x.IssuesMedium).HasColumnName("issues_medium");
        builder.Property(x => x.IssuesLow).HasColumnName("issues_low");
        builder.Property(x => x.RecommendationsTotal).HasColumnName("recommendations_total");

        builder.Property(x => x.CriteriaMet).HasColumnName("criteria_met");
        builder.Property(x => x.CriteriaPartial).HasColumnName("criteria_partial");
        builder.Property(x => x.CriteriaMissing).HasColumnName("criteria_missing");
        builder.Property(x => x.CriteriaUnknown).HasColumnName("criteria_unknown");

        builder.Property(x => x.ReviewStatus)
            .HasColumnName("review_status")
            .HasMaxLength(30);

        builder.Property(x => x.CreatedAtUtc)
            .HasColumnName("created_at_utc")
            .HasDefaultValueSql("now()")
            .IsRequired();

        builder.Property(x => x.SuspiciousDetectionReason)
            .HasColumnName("suspicious_detection_reason")
            .HasMaxLength(50);
    }
}
