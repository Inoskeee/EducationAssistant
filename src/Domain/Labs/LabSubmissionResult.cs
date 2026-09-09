namespace EducationAssistant.Domain.Labs;

public sealed class LabSubmissionResult
{
    private LabSubmissionResult() { }

    public int Id { get; private set; }
    public int LabSubmissionId { get; private set; }
    public string SchemaVersion { get; private set; } = string.Empty;
    public string Language { get; private set; } = string.Empty;
    public string? DocumentTitle { get; private set; }
    public DateTimeOffset? AnalyzedAtUtc { get; private set; }
    public string ResultJson { get; private set; } = string.Empty;

    // Backend-derived issue counts (computed from review.issue_items)
    public int? IssuesTotal { get; private set; }
    public int? IssuesHigh { get; private set; }
    public int? IssuesMedium { get; private set; }
    public int? IssuesLow { get; private set; }
    public int? RecommendationsTotal { get; private set; }

    // Backend-derived criterion summary (computed from review.criterion_results)
    public int? CriteriaMet { get; private set; }
    public int? CriteriaPartial { get; private set; }
    public int? CriteriaMissing { get; private set; }
    public int? CriteriaUnknown { get; private set; }

    // Categorical review status (no numeric score)
    public string? ReviewStatus { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }
    public string? SuspiciousDetectionReason { get; private set; }

    // Navigation property
    public LabSubmission? Submission { get; private set; }

    public void SetSuspiciousDetectionReason(string? reason)
        => SuspiciousDetectionReason = reason;

    public static LabSubmissionResult Create(
        int labSubmissionId,
        string schemaVersion,
        string language,
        string? documentTitle,
        DateTimeOffset? analyzedAtUtc,
        string resultJson,
        int? issuesTotal,
        int? issuesHigh,
        int? issuesMedium,
        int? issuesLow,
        int? recommendationsTotal,
        int? criteriaMet,
        int? criteriaPartial,
        int? criteriaMissing,
        int? criteriaUnknown,
        string? reviewStatus)
    {
        return new LabSubmissionResult
        {
            LabSubmissionId = labSubmissionId,
            SchemaVersion = schemaVersion,
            Language = language,
            DocumentTitle = documentTitle,
            AnalyzedAtUtc = analyzedAtUtc,
            ResultJson = resultJson,
            IssuesTotal = issuesTotal,
            IssuesHigh = issuesHigh,
            IssuesMedium = issuesMedium,
            IssuesLow = issuesLow,
            RecommendationsTotal = recommendationsTotal,
            CriteriaMet = criteriaMet,
            CriteriaPartial = criteriaPartial,
            CriteriaMissing = criteriaMissing,
            CriteriaUnknown = criteriaUnknown,
            ReviewStatus = reviewStatus,
            CreatedAtUtc = DateTimeOffset.UtcNow,
        };
    }
}
