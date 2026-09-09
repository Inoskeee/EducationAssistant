using EducationAssistant.Domain.Education;
using EducationAssistant.Domain.Labs;
using EducationAssistant.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace EducationAssistant.Infrastructure.Persistence;

public sealed class EducationAssistantDbContext : DbContext
{
    public EducationAssistantDbContext(DbContextOptions<EducationAssistantDbContext> options) : base(options) { }

    public DbSet<User> Users => Set<User>();
    public DbSet<Domain.Education.Stream> Streams => Set<Domain.Education.Stream>();
    public DbSet<StudentGroup> StudentGroups => Set<StudentGroup>();
    public DbSet<TeacherStudentGroupAssignment> TeacherStudentGroupAssignments => Set<TeacherStudentGroupAssignment>();
    public DbSet<LaboratoryWork> LaboratoryWorks => Set<LaboratoryWork>();
    public DbSet<LaboratoryWorkStreamAssignment> LaboratoryWorkStreamAssignments => Set<LaboratoryWorkStreamAssignment>();
    public DbSet<LaboratoryWorkAssignmentFile> LaboratoryWorkAssignmentFiles => Set<LaboratoryWorkAssignmentFile>();
    public DbSet<LabSubmission> LabSubmissions => Set<LabSubmission>();
    public DbSet<LabSubmissionResult> LabSubmissionResults => Set<LabSubmissionResult>();
    public DbSet<LabSubmissionFile> LabSubmissionFiles => Set<LabSubmissionFile>();
    public DbSet<LabAttemptAllowance> LabAttemptAllowances => Set<LabAttemptAllowance>();
    public DbSet<LaboratoryWorkEvaluationProfile> LaboratoryWorkEvaluationProfiles => Set<LaboratoryWorkEvaluationProfile>();
    public DbSet<LabSubmissionSuspiciousFragment> LabSubmissionSuspiciousFragments => Set<LabSubmissionSuspiciousFragment>();
    public DbSet<LabComponentConfig> LabComponentConfigs => Set<LabComponentConfig>();
    public DbSet<LabAnalysisStageCache> LabAnalysisStageCaches => Set<LabAnalysisStageCache>();
    public DbSet<LabAnalysisFinalCache> LabAnalysisFinalCaches => Set<LabAnalysisFinalCache>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(EducationAssistantDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }
}
