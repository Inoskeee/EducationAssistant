using EducationAssistant.Application.Abstractions;
using Hangfire;

namespace EducationAssistant.Infrastructure.Jobs;

public sealed class HangfireLabAnalysisJobScheduler : ILabAnalysisJobScheduler
{
    private readonly IBackgroundJobClient _backgroundJobClient;

    public HangfireLabAnalysisJobScheduler(IBackgroundJobClient backgroundJobClient)
    {
        _backgroundJobClient = backgroundJobClient;
    }

    public void Enqueue(int submissionId)
    {
        _backgroundJobClient.Enqueue<LabAnalysisBackgroundJob>(job => job.ExecuteAsync(submissionId));
    }
}
