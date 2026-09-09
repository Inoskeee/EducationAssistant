namespace EducationAssistant.Domain.Labs;

public sealed class LabAnalysisFinalCache
{
    private LabAnalysisFinalCache() { }

    public int Id { get; private set; }
    public string CacheKey { get; private set; } = string.Empty;
    public int LabId { get; private set; }
    public string? Component { get; private set; }
    public string ArtifactHash { get; private set; } = string.Empty;
    public string PromptVersion { get; private set; } = string.Empty;
    public string Model { get; private set; } = string.Empty;
    public string Profile { get; private set; } = string.Empty;
    public string ResultJson { get; private set; } = string.Empty;
    public string ReviewStatus { get; private set; } = string.Empty;
    public int IssuesTotal { get; private set; }
    public int IssuesHigh { get; private set; }
    public int IssuesMedium { get; private set; }
    public int IssuesLow { get; private set; }
    public int RecommendationsTotal { get; private set; }
    public int CriteriaMet { get; private set; }
    public int CriteriaPartial { get; private set; }
    public int CriteriaMissing { get; private set; }
    public int CriteriaUnknown { get; private set; }
    public string? DocumentTitle { get; private set; }
    public DateTimeOffset AnalyzedAtUtc { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }

    public static LabAnalysisFinalCache Create(
        string cacheKey,
        int labId,
        string? component,
        string artifactHash,
        string promptVersion,
        string model,
        string profile,
        string resultJson,
        string reviewStatus,
        int issuesTotal, int issuesHigh, int issuesMedium, int issuesLow,
        int recommendationsTotal,
        int criteriaMet, int criteriaPartial, int criteriaMissing, int criteriaUnknown,
        string? documentTitle,
        DateTimeOffset analyzedAtUtc)
    {
        return new LabAnalysisFinalCache
        {
            CacheKey = cacheKey,
            LabId = labId,
            Component = component,
            ArtifactHash = artifactHash,
            PromptVersion = promptVersion,
            Model = model,
            Profile = profile,
            ResultJson = resultJson,
            ReviewStatus = reviewStatus,
            IssuesTotal = issuesTotal,
            IssuesHigh = issuesHigh,
            IssuesMedium = issuesMedium,
            IssuesLow = issuesLow,
            RecommendationsTotal = recommendationsTotal,
            CriteriaMet = criteriaMet,
            CriteriaPartial = criteriaPartial,
            CriteriaMissing = criteriaMissing,
            CriteriaUnknown = criteriaUnknown,
            DocumentTitle = documentTitle,
            AnalyzedAtUtc = analyzedAtUtc,
            CreatedAtUtc = DateTimeOffset.UtcNow,
        };
    }
}
