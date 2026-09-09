using EducationAssistant.Application.Labs;
using Hangfire;

namespace EducationAssistant.Infrastructure.Jobs;

public sealed class LabAnalysisBackgroundJob
{
    private readonly ILabAnalysisProcessor _processor;

    public LabAnalysisBackgroundJob(ILabAnalysisProcessor processor)
    {
        _processor = processor;
    }

    [AutomaticRetry(Attempts = 3, DelaysInSeconds = new[] { 30, 120, 300 })]
    public async Task ExecuteAsync(int submissionId)
    {
        await _processor.ProcessAsync(submissionId);
    }
}
