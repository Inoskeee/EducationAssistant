using EducationAssistant.Application.Analytics;
using MediatR;

namespace EducationAssistant.Application.Analytics.Teacher;

public sealed record GetTeacherGroupAnalyticsQuery(int TeacherUserId, int GroupId, int? LabId = null)
    : IRequest<TeacherGroupAnalyticsResult>;

public sealed record TeacherGroupAnalyticsResult(
    bool Forbidden,
    TeacherGroupAnalyticsResponse? Response);

public sealed record TeacherGroupAnalyticsResponse(
    TeacherGroupContextDto Group,
    TeacherGroupSummaryDto Summary,
    IReadOnlyList<TeacherGroupLabAnalyticsDto> Labs,
    IReadOnlyList<TeacherGroupStudentRowDto> Students,
    TeacherGroupInsightsDto Insights,
    TeacherGroupLabFilterDto? SelectedLab = null,
    TeacherLabDeadlineSummaryDto? DeadlineSummary = null,
    IReadOnlyList<TeacherLabStudentDeadlineRowDto>? DeadlineStudents = null,
    IReadOnlyList<GroupTopicWeaknessDto>? GroupWeakTopics = null,
    IReadOnlyList<ReteachRecommendationDto>? ReteachRecommendations = null);

public sealed record TeacherGroupContextDto(
    int GroupId,
    string GroupCode,
    int StreamId,
    string StreamCode);

public sealed record TeacherGroupSummaryDto(
    int StudentsCount,
    int ActiveStudentsCount,
    int AssignedLabsCount,
    int LabsCovered,
    int ComponentsCompleted,
    int StudentsWithCriticalStatus,
    int StudentsNeedingAttention,
    int TotalHighIssues,
    int TotalMissingCriteria,
    double CompletionRate,
    string TrendLabel);

public sealed record TeacherGroupLabAnalyticsDto(
    int LabId,
    int LabNumber,
    string LabTitle,
    DateTimeOffset? DeadlineUtc,
    int StudentsStarted,
    int StudentsCompletedAllEnabledComponents,
    double CompletionRate,
    IReadOnlyList<TeacherGroupComponentAnalyticsDto> Components,
    AnalyticsAverageIssuesDto AverageIssues,
    AnalyticsAverageCriteriaDto AverageCriteria);

public sealed record TeacherGroupComponentAnalyticsDto(
    string Component,
    bool Enabled,
    int SubmittedCount,
    int CompletedCount,
    int ProcessingCount,
    int FailedCount,
    int CriticalCount,
    int NeedsAttentionCount,
    double CompletionRate);

public sealed record AnalyticsAverageIssuesDto(double High, double Medium, double Low, double Total);
public sealed record AnalyticsAverageCriteriaDto(double Met, double Partial, double Missing, double Unknown);

public sealed record TeacherGroupStudentRowDto(
    int StudentId,
    string FullName,
    int LabsStarted,
    int LabsCompleted,
    int ComponentsCompleted,
    int HighIssuesTotal,
    int MissingCriteriaTotal,
    int AttemptsTotal,
    DateTimeOffset? LastActivityUtc,
    string TrendLabel,
    string RiskLevel);

public sealed record TeacherGroupInsightsDto(
    IReadOnlyList<TeacherGroupTopMissingCriterionDto> TopMissingCriteria,
    IReadOnlyList<TeacherGroupSuspiciousSummaryDto> SuspiciousFragmentsTopStudents,
    int StudentsWithSuspiciousFragments,
    int SuspiciousFragmentsHigh,
    int SuspiciousFragmentsMedium);

public sealed record TeacherGroupTopMissingCriterionDto(
    string CriterionId,
    string Title,
    string Component,
    int MissingCount,
    int PartialCount,
    int AffectedStudentsCount);

public sealed record TeacherGroupSuspiciousSummaryDto(
    int StudentId,
    string FullName,
    int FragmentsTotal,
    int FragmentsHigh,
    int FragmentsMedium);

public sealed record TeacherGroupLabFilterDto(
    int LabId,
    int LabNumber,
    string LabTitle,
    DateTimeOffset? DeadlineUtc);

public sealed record TeacherLabDeadlineSummaryDto(
    int TotalStudents,
    int SubmittedCount,
    int PartiallySubmittedCount,
    int NotSubmittedCount,
    int SubmittedOnTimeCount,
    int SubmittedLateCount,
    int OverdueNotSubmittedCount,
    int NotDueYetNotSubmittedCount,
    double SubmissionRate,
    double OnTimeRate,
    double LateRate,
    double? AverageDelayDays,
    double? AverageDelayWeeks,
    double AverageAttemptCount);

public sealed record TeacherLabStudentDeadlineRowDto(
    int StudentId,
    string FullName,
    string SubmissionStatus,
    DateTimeOffset? DeadlineUtc,
    DateTimeOffset? LastSubmittedAtUtc,
    int AttemptCount,
    int DelayDays,
    int DelayWeeks,
    bool CodeEnabled,
    bool ReportEnabled,
    string? CodeStatus,
    string? ReportStatus);
