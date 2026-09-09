using EducationAssistant.Domain.Labs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EducationAssistant.Infrastructure.Persistence.Configurations;

internal sealed class LabSubmissionFileConfiguration : IEntityTypeConfiguration<LabSubmissionFile>
{
    public void Configure(EntityTypeBuilder<LabSubmissionFile> builder)
    {
        builder.ToTable("lab_submission_file");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasColumnName("id")
            .ValueGeneratedOnAdd();

        builder.Property(x => x.LabSubmissionId)
            .HasColumnName("lab_submission_id")
            .IsRequired();

        builder.Property(x => x.Content)
            .HasColumnName("content")
            .HasColumnType("bytea")
            .IsRequired();

        // 1:1 with LabSubmission; cascade delete so file is removed with submission
        builder.HasOne(x => x.Submission)
            .WithOne()
            .HasForeignKey<LabSubmissionFile>(x => x.LabSubmissionId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
