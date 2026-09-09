namespace EducationAssistant.Application.Labs;

public sealed record LabReviewDerivedMetrics(
    int IssuesTotal,
    int IssuesHigh,
    int IssuesMedium,
    int IssuesLow,
    int RecommendationsTotal,
    int CriteriaMet,
    int CriteriaPartial,
    int CriteriaMissing,
    int CriteriaUnknown,
    string ReviewStatus);
