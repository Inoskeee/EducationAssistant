using EducationAssistant.Domain.Labs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EducationAssistant.Infrastructure.Persistence.Configurations;

internal sealed class LaboratoryWorkAssignmentFileConfiguration
    : IEntityTypeConfiguration<LaboratoryWorkAssignmentFile>
{
    public void Configure(EntityTypeBuilder<LaboratoryWorkAssignmentFile> builder)
    {
        builder.ToTable("laboratory_work_assignment_file");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasColumnName("id")
            .ValueGeneratedOnAdd();

        builder.Property(x => x.LaboratoryWorkId)
            .HasColumnName("laboratory_work_id")
            .IsRequired();

        builder.Property(x => x.FileName)
            .HasColumnName("file_name")
            .IsRequired();

        builder.Property(x => x.ContentType)
            .HasColumnName("content_type")
            .IsRequired();

        builder.Property(x => x.SizeBytes)
            .HasColumnName("size_bytes")
            .IsRequired();

        builder.Property(x => x.Content)
            .HasColumnName("content")
            .IsRequired();

        builder.Property(x => x.ContentHash)
            .HasColumnName("content_hash")
            .HasMaxLength(64);

        builder.Property(x => x.UploadedAtUtc)
            .HasColumnName("uploaded_at_utc")
            .IsRequired();

        // Unique: one assignment file per lab
        builder.HasIndex(x => x.LaboratoryWorkId)
            .IsUnique();
    }
}
