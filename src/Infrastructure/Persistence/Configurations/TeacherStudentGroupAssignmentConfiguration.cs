using EducationAssistant.Domain.Education;
using EducationAssistant.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EducationAssistant.Infrastructure.Persistence.Configurations;

internal sealed class TeacherStudentGroupAssignmentConfiguration
    : IEntityTypeConfiguration<TeacherStudentGroupAssignment>
{
    public void Configure(EntityTypeBuilder<TeacherStudentGroupAssignment> builder)
    {
        builder.ToTable("teacher_student_group_assignments");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasColumnName("id")
            .UseIdentityByDefaultColumn();

        builder.Property(x => x.TeacherUserId)
            .HasColumnName("teacher_user_id")
            .IsRequired();

        builder.Property(x => x.StudentGroupId)
            .HasColumnName("student_group_id")
            .IsRequired();

        builder.Property(x => x.CreatedAtUtc)
            .HasColumnName("created_at_utc")
            .IsRequired();

        builder.HasIndex(x => new { x.TeacherUserId, x.StudentGroupId })
            .IsUnique();

        builder.HasIndex(x => x.StudentGroupId);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.TeacherUserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<StudentGroup>()
            .WithMany()
            .HasForeignKey(x => x.StudentGroupId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
