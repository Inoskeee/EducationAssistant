using EducationAssistant.Domain.Labs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EducationAssistant.Infrastructure.Persistence.Configurations;

internal sealed class LabAnalysisFinalCacheConfiguration : IEntityTypeConfiguration<LabAnalysisFinalCache>
{
    public void Configure(EntityTypeBuilder<LabAnalysisFinalCache> builder)
    {
        builder.ToTable("lab_analysis_final_cache");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedOnAdd();

        builder.Property(x => x.CacheKey)
            .HasColumnName("cache_key")
            .HasMaxLength(128)
            .IsRequired();
        builder.HasIndex(x => x.CacheKey).IsUnique();

        builder.Property(x => x.LabId).HasColumnName("lab_id").IsRequired();

        builder.Property(x => x.Component)
            .HasColumnName("component")
            .HasMaxLength(16);

        builder.Property(x => x.ArtifactHash)
            .HasColumnName("artifact_hash")
            .HasMaxLength(128)
            .IsRequired();

        builder.Property(x => x.PromptVersion)
            .HasColumnName("prompt_version")
            .HasMaxLength(64)
            .IsRequired();

        builder.Property(x => x.Model)
            .HasColumnName("model")
            .HasMaxLength(256)
            .IsRequired();

        builder.Property(x => x.Profile)
            .HasColumnName("profile")
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(x => x.ResultJson)
            .HasColumnName("result_json")
            .HasColumnType("jsonb")
            .IsRequired();

        builder.Property(x => x.ReviewStatus)
            .HasColumnName("review_status")
            .HasMaxLength(30)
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

        builder.Property(x => x.DocumentTitle).HasColumnName("document_title");
        builder.Property(x => x.AnalyzedAtUtc).HasColumnName("analyzed_at_utc").IsRequired();
        builder.Property(x => x.CreatedAtUtc)
            .HasColumnName("created_at_utc")
            .HasDefaultValueSql("now()")
            .IsRequired();
    }
}
