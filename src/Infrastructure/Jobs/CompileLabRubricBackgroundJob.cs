using EducationAssistant.Application.Abstractions;
using Hangfire;

namespace EducationAssistant.Infrastructure.Jobs;

public sealed class CompileLabRubricBackgroundJob
{
    private readonly ILabRubricCompiler _compiler;

    public CompileLabRubricBackgroundJob(ILabRubricCompiler compiler)
    {
        _compiler = compiler;
    }

    [AutomaticRetry(Attempts = 2, DelaysInSeconds = new[] { 60, 300 })]
    public async Task ExecuteAsync(int labId)
    {
        await _compiler.CompileAsync(labId);
    }
}
