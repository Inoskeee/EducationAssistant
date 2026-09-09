using EducationAssistant.Domain.Education;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EducationAssistant.Infrastructure.Persistence.Configurations;

internal sealed class StreamConfiguration : IEntityTypeConfiguration<Domain.Education.Stream>
{
    public void Configure(EntityTypeBuilder<Domain.Education.Stream> builder)
    {
        builder.ToTable("streams");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasColumnName("id")
            .UseIdentityByDefaultColumn();

        builder.Property(x => x.Code)
            .HasColumnName("code")
            .HasMaxLength(100)
            .IsRequired();

        builder.HasIndex(x => x.Code)
            .IsUnique();

        builder.Property(x => x.IsActive)
            .HasColumnName("is_active")
            .HasDefaultValue(true);

        builder.Property(x => x.CreatedAtUtc)
            .HasColumnName("created_at_utc")
            .IsRequired();

        builder.HasMany(x => x.Groups)
            .WithOne()
            .HasForeignKey(g => g.StreamId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
