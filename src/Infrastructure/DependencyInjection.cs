using EducationAssistant.Application.Abstractions;
using EducationAssistant.Application.Labs;
using EducationAssistant.Infrastructure.Jobs;
using EducationAssistant.Infrastructure.Persistence;
using EducationAssistant.Infrastructure.Persistence.Repositories;
using EducationAssistant.Infrastructure.Persistence.Seeding;
using EducationAssistant.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EducationAssistant.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Postgres")
                               ?? throw new InvalidOperationException("ConnectionString 'Postgres' is missing");

        services.AddDbContext<EducationAssistantDbContext>(options =>
            options.UseNpgsql(connectionString, o => o.MigrationsAssembly("Infrastructure.Migrations")));

        services.AddOptions<DatabaseOptions>().BindConfiguration(DatabaseOptions.SectionName);
        services.AddScoped<DemoDataSeeder>();

        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IStreamRepository, StreamRepository>();
        services.AddScoped<IStudentGroupRepository, StudentGroupRepository>();
        services.AddScoped<ILaboratoryWorkRepository, LaboratoryWorkRepository>();
        services.AddScoped<ILabSubmissionRepository, LabSubmissionRepository>();
        services.AddScoped<ILabSubmissionFileRepository, LabSubmissionFileRepository>();
        services.AddScoped<ILabAttemptAllowanceRepository, LabAttemptAllowanceRepository>();
        services.AddScoped<ITeacherAssignmentRepository, TeacherAssignmentRepository>();
        services.AddScoped<ILabEvaluationProfileRepository, LabEvaluationProfileRepository>();
        services.AddScoped<ILabSubmissionSuspiciousFragmentRepository, LabSubmissionSuspiciousFragmentRepository>();
        services.AddScoped<ILabComponentConfigRepository, LabComponentConfigRepository>();
        services.AddScoped<ILabAnalysisStageCacheRepository, LabAnalysisStageCacheRepository>();
        services.AddScoped<ILabAnalysisFinalCacheRepository, LabAnalysisFinalCacheRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();

        services.AddScoped<ILabAnalysisProcessor, LabAnalysisProcessor>();
        services.AddScoped<ILabAnalysisJobScheduler, HangfireLabAnalysisJobScheduler>();
        services.AddScoped<ILabRubricJobScheduler, HangfireLabRubricJobScheduler>();

        return services;
    }
}
