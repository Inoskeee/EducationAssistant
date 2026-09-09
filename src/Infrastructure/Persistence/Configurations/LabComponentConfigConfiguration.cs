using EducationAssistant.Domain.Labs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EducationAssistant.Infrastructure.Persistence.Configurations;

internal sealed class LabComponentConfigConfiguration : IEntityTypeConfiguration<LabComponentConfig>
{
    public void Configure(EntityTypeBuilder<LabComponentConfig> builder)
    {
        builder.ToTable("lab_component_config");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedOnAdd();

        builder.Property(x => x.LaboratoryWorkId).HasColumnName("laboratory_work_id").IsRequired();
        builder.Property(x => x.CodeEnabled).HasColumnName("code_enabled").IsRequired();
        builder.Property(x => x.ReportEnabled).HasColumnName("report_enabled").IsRequired();

        builder.HasOne(x => x.LaboratoryWork)
            .WithMany()
            .HasForeignKey(x => x.LaboratoryWorkId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => x.LaboratoryWorkId).IsUnique();
    }
}
