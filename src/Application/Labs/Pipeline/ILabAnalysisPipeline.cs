using EducationAssistant.Domain.Labs;

namespace EducationAssistant.Application.Labs.Pipeline;

public sealed record LabAnalysisPipelineRequest(
    int LabSubmissionId,
    int LabId,
    LabComponentType Component,
    string MediaType,
    byte[] FileBytes);

/// <summary>
/// Models actually used by each agent in a single pipeline run. Each agent can be
/// configured with a different model — see <c>OpenAiOptions</c>. Use <see cref="Composite"/> for cache
/// fingerprints and diagnostics where a single string is required.
/// </summary>
public sealed record PipelineModels(
    string CodeReviewer,
    string ReportReviewer,
    string Suspicion,
    string Recommendation)
{
    /// <summary>Stable, parseable string identifying the model combination of this run.</summary>
    public string Composite =>
        $"code={CodeReviewer};report={ReportReviewer};susp={Suspicion};reco={Recommendation}";
}

public sealed record LabAnalysisPipelineResult(
    string FinalJson,
    LabReviewDerivedMetrics Metrics,
    string? DocumentTitle,
    DateTimeOffset AnalyzedAtUtc,
    IReadOnlyList<SuspicionFragmentDto> SuspiciousFragments,
    PipelineModels Models,
    bool FinalCacheHit,
    IReadOnlyList<PipelineStageReport> Stages);

public interface ILabAnalysisPipeline
{
    Task<LabAnalysisPipelineResult> AnalyzeAsync(LabAnalysisPipelineRequest request, CancellationToken ct);
}
