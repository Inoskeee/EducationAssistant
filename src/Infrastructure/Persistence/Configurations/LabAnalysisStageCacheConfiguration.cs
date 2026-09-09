using EducationAssistant.Domain.Labs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EducationAssistant.Infrastructure.Persistence.Configurations;

internal sealed class LabAnalysisStageCacheConfiguration : IEntityTypeConfiguration<LabAnalysisStageCache>
{
    public void Configure(EntityTypeBuilder<LabAnalysisStageCache> builder)
    {
        builder.ToTable("lab_analysis_stage_cache");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedOnAdd();

        builder.Property(x => x.CacheKey)
            .HasColumnName("cache_key")
            .HasMaxLength(128)
            .IsRequired();
        builder.HasIndex(x => x.CacheKey).IsUnique();

        builder.Property(x => x.StageName)
            .HasColumnName("stage_name")
            .HasMaxLength(64)
            .IsRequired();

        builder.Property(x => x.LabId)
            .HasColumnName("lab_id")
            .IsRequired();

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

        builder.Property(x => x.InputHash)
            .HasColumnName("input_hash")
            .HasMaxLength(128)
            .IsRequired();

        builder.Property(x => x.ResultJson)
            .HasColumnName("result_json")
            .HasColumnType("jsonb")
            .IsRequired();

        builder.Property(x => x.CreatedAtUtc)
            .HasColumnName("created_at_utc")
            .HasDefaultValueSql("now()")
            .IsRequired();
    }
}
