using EducationAssistant.Domain.Labs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EducationAssistant.Infrastructure.Persistence.Configurations;

internal sealed class LaboratoryWorkConfiguration : IEntityTypeConfiguration<LaboratoryWork>
{
    public void Configure(EntityTypeBuilder<LaboratoryWork> builder)
    {
        builder.ToTable("laboratory_work");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasColumnName("id")
            .ValueGeneratedOnAdd();

        builder.Property(x => x.Number)
            .HasColumnName("number")
            .IsRequired();

        builder.HasIndex(x => x.Number)
            .IsUnique();

        builder.Property(x => x.Title)
            .HasColumnName("title")
            .IsRequired();

        builder.Property(x => x.Description)
            .HasColumnName("description");

        builder.Property(x => x.IsActive)
            .HasColumnName("is_active")
            .HasDefaultValue(true)
            .IsRequired();

        builder.Property(x => x.DeadlineUtc)
            .HasColumnName("deadline_utc");

        builder.Property(x => x.DefaultMaxAttempts)
            .HasColumnName("default_max_attempts")
            .HasDefaultValue(3)
            .IsRequired();

        builder.Property(x => x.CreatedAtUtc)
            .HasColumnName("created_at_utc")
            .HasDefaultValueSql("now()")
            .IsRequired();

        // Navigation relationships configured in child entity configurations
        builder.HasMany(x => x.StreamAssignments)
            .WithOne(x => x.LaboratoryWork)
            .HasForeignKey(x => x.LaboratoryWorkId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.AssignmentFile)
            .WithOne(x => x.LaboratoryWork)
            .HasForeignKey<LaboratoryWorkAssignmentFile>(x => x.LaboratoryWorkId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
