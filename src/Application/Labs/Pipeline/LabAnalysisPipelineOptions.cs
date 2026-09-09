namespace EducationAssistant.Application.Labs.Pipeline;

public sealed class LabAnalysisPipelineOptions
{
    public const string SectionName = "LabAnalysisPipeline";

    public string Profile { get; init; } = "standard"; // standard | fast | deep — fast/deep map to standard for now
    public bool FinalCacheEnabled { get; init; } = true;
    public bool StageCacheEnabled { get; init; } = true;
    public int MaxCodeArtifactChars { get; init; } = 120_000;
    public int MaxReportTextChars { get; init; } = 80_000;
    public int MaxReviewFactsCharsForRecommendations { get; init; } = 20_000;
    public int MaxIssuesForRecommendations { get; init; } = 12;
    public int MaxEvidenceQuoteChars { get; init; } = 500;
    public int MaxFilesInZip { get; init; } = 60;
    public int MaxFileSizeBytes { get; init; } = 200 * 1024;
    public int StageRetryAttempts { get; init; } = 1; // one repair retry on invalid JSON
}
