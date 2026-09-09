using EducationAssistant.Domain.Labs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EducationAssistant.Infrastructure.Persistence.Configurations;

internal sealed class LaboratoryWorkEvaluationProfileConfiguration
    : IEntityTypeConfiguration<LaboratoryWorkEvaluationProfile>
{
    public void Configure(EntityTypeBuilder<LaboratoryWorkEvaluationProfile> builder)
    {
        builder.ToTable("laboratory_work_evaluation_profile");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasColumnName("id")
            .ValueGeneratedOnAdd();

        builder.Property(x => x.LaboratoryWorkId)
            .HasColumnName("laboratory_work_id")
            .IsRequired();

        builder.HasIndex(x => x.LaboratoryWorkId)
            .IsUnique();

        builder.Property(x => x.TeacherPrompt)
            .HasColumnName("teacher_prompt");

        builder.Property(x => x.CompiledRubricJson)
            .HasColumnName("compiled_rubric_json")
            .HasColumnType("jsonb");

        builder.Property(x => x.RubricVersion)
            .HasColumnName("rubric_version")
            .HasDefaultValue(0)
            .IsRequired();

        builder.Property(x => x.SourceFingerprint)
            .HasColumnName("source_fingerprint")
            .HasMaxLength(64)
            .IsRequired();

        builder.Property(x => x.CompiledAtUtc)
            .HasColumnName("compiled_at_utc");

        builder.Property(x => x.CompileStatus)
            .HasColumnName("compile_status")
            .HasConversion<string>()
            .IsRequired();

        builder.Property(x => x.CompileError)
            .HasColumnName("compile_error");

        builder.Property(x => x.IsRubricManuallyEdited)
            .HasColumnName("is_rubric_manually_edited")
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(x => x.RubricUpdatedAtUtc)
            .HasColumnName("rubric_updated_at_utc");

        builder.Property(x => x.RubricUpdatedByUserId)
            .HasColumnName("rubric_updated_by_user_id");

        builder.Property(x => x.RubricContentHash)
            .HasColumnName("rubric_content_hash")
            .HasMaxLength(64);

        builder.HasOne(x => x.LaboratoryWork)
            .WithOne()
            .HasForeignKey<LaboratoryWorkEvaluationProfile>(x => x.LaboratoryWorkId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
