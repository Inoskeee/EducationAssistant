using EducationAssistant.Application.Abstractions;
using Hangfire;

namespace EducationAssistant.Infrastructure.Jobs;

public sealed class HangfireLabRubricJobScheduler : ILabRubricJobScheduler
{
    private readonly IBackgroundJobClient _backgroundJobClient;

    public HangfireLabRubricJobScheduler(IBackgroundJobClient backgroundJobClient)
    {
        _backgroundJobClient = backgroundJobClient;
    }

    public void Enqueue(int labId)
    {
        _backgroundJobClient.Enqueue<CompileLabRubricBackgroundJob>(job => job.ExecuteAsync(labId));
    }
}
