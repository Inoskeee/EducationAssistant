using MediatR;

namespace EducationAssistant.Application.Analytics;

public sealed record GetMyAnalyticsQuery(int StudentUserId) : IRequest<StudentAnalyticsResponse>;

// ── Response root ────────────────────────────────────────────────────────────

public sealed record StudentAnalyticsResponse(
    StudentAnalyticsSummaryDto Summary,
    IReadOnlyList<StudentLabAnalyticsDto> Labs,
    StudentAnalyticsInsightsDto Insights,
    IReadOnlyList<TopicWeaknessDto> WeakTopics,
    IReadOnlyList<TopicRecommendationDto> Recommendations);

// ── Summary ──────────────────────────────────────────────────────────────────

public sealed record StudentAnalyticsSummaryDto(
    int AssignedLabs,
    int LabsStarted,
    int LabsCompleted,
    int ComponentsCompleted,
    int ComponentsWithCriticalStatus,
    int ComponentsNeedingAttention,
    int TotalHighIssues,
    int TotalMissingCriteria,
    int TotalRecommendations,
    string TrendLabel);

// ── Per-lab ──────────────────────────────────────────────────────────────────

public sealed record StudentLabAnalyticsDto(
    int LabId,
    int LabNumber,
    string LabTitle,
    DateTimeOffset? DeadlineUtc,
    string LabCompletionStatus,
    IReadOnlyList<StudentComponentAnalyticsDto> Components);

public sealed record StudentComponentAnalyticsDto(
    string Component,
    bool Enabled,
    string SubmissionState,
    int AttemptsUsed,
    int AttemptsAllowed,
    int RemainingAttempts,
    int? BestSubmissionId,
    int? LatestSubmissionId,
    DateTimeOffset? LastSubmittedAtUtc,
    string? ReviewStatus,
    AnalyticsIssuesDto Issues,
    AnalyticsCriteriaDto Criteria,
    int RecommendationsTotal);

public sealed record AnalyticsIssuesDto(int High, int Medium, int Low, int Total);

public sealed record AnalyticsCriteriaDto(int Met, int Partial, int Missing, int Unknown);

// ── Insights ─────────────────────────────────────────────────────────────────

public sealed record StudentAnalyticsInsightsDto(
    IReadOnlyList<StudentPriorityActionDto> PriorityActions,
    IReadOnlyList<StudentCriterionIssueDto> ProblemCriteria);

public sealed record StudentPriorityActionDto(
    int LabNumber,
    string LabTitle,
    string Component,
    string Text);

public sealed record StudentCriterionIssueDto(
    int LabNumber,
    string LabTitle,
    string Component,
    string CriterionId,
    string Title,
    string Status,
    bool Required,
    string? Notes);

// ── Topic weakness (student) ────────────────────────────────────────────────

public sealed record TopicWeaknessDto(
    string TopicKey,
    string TopicLabel,
    double WeaknessScore,
    int HighCount,
    int MediumCount,
    int LowCount,
    int Recurrence,
    IReadOnlyList<int> AffectedLabNumbers,
    string TrendLabel,
    string Explainability);

public sealed record TopicRecommendationDto(
    string TopicKey,
    string TopicLabel,
    IReadOnlyList<string> Actions,
    string SuccessCriteria);

// ── Topic weakness (group) — shared so TopicWeaknessCalculator can use them ──

public sealed record GroupTopicWeaknessDto(
    string TopicKey,
    string TopicLabel,
    double GroupImpactScore,
    double ShareOfStudentsAffected,
    double AverageSeverityScore,
    string TrendLabel,
    IReadOnlyList<int> AffectedStudentIds,
    string Explainability);

public sealed record ReteachRecommendationDto(
    string TopicKey,
    string TopicLabel,
    string Priority,
    string Why,
    IReadOnlyList<int> StudentsAtRiskIds);
