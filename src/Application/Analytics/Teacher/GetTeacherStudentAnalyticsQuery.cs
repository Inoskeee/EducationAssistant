using EducationAssistant.Application.Analytics;
using MediatR;

namespace EducationAssistant.Application.Analytics.Teacher;

public sealed record GetTeacherStudentAnalyticsQuery(int TeacherUserId, int GroupId, int StudentId, int? LabId = null)
    : IRequest<TeacherStudentAnalyticsResult>;

public sealed record TeacherStudentAnalyticsResult(
    bool Forbidden,
    TeacherStudentAnalyticsResponse? Response);

public sealed record TeacherStudentAnalyticsResponse(
    TeacherStudentContextDto Student,
    TeacherStudentSummaryDto Summary,
    TeacherStudentComparisonDto Comparison,
    IReadOnlyList<StudentLabAnalyticsDto> Labs,
    TeacherStudentInsightsDto Insights,
    TeacherGroupLabFilterDto? SelectedLab = null,
    TeacherStudentLabDeadlineDto? SelectedLabSubmission = null,
    IReadOnlyList<TopicWeaknessDto>? WeakTopics = null,
    IReadOnlyList<TopicRecommendationDto>? Recommendations = null);

public sealed record TeacherStudentContextDto(
    int StudentId,
    string FullName,
    int GroupId,
    string GroupCode);

public sealed record TeacherStudentSummaryDto(
    int LabsStarted,
    int LabsCompleted,
    int ComponentsCompleted,
    int HighIssuesTotal,
    int MissingCriteriaTotal,
    int AttemptsTotal,
    string TrendLabel,
    string RiskLevel);

public sealed record TeacherStudentComparisonDto(
    ComparisonItemDto CompletionRate,
    ComparisonItemDto HighIssuesPerCompletedComponent,
    ComparisonItemDto MediumIssuesPerCompletedComponent,
    ComparisonItemDto MissingCriteriaPerCompletedComponent,
    ComparisonItemDto PartialCriteriaPerCompletedComponent,
    ComparisonItemDto AttemptsPerStartedComponent,
    ComparisonItemDto OnTimeSubmissionRate);

public sealed record ComparisonItemDto(double Student, double GroupAverage, double Delta);

public sealed record TeacherStudentInsightsDto(
    IReadOnlyList<StudentPriorityActionDto> PriorityActions,
    IReadOnlyList<StudentCriterionIssueDto> ProblemCriteria,
    IReadOnlyList<TeacherStudentSuspiciousFragmentDto> SuspiciousFragments);

public sealed record TeacherStudentSuspiciousFragmentDto(
    int SubmissionId,
    int LabNumber,
    string LabTitle,
    string Component,
    string ConfidenceLevel,
    string Category,
    string Reason,
    string Excerpt,
    IReadOnlyList<string> TeacherQuestions);

public sealed record TeacherStudentLabDeadlineDto(
    int StudentId,
    string FullName,
    int LabId,
    int LabNumber,
    string LabTitle,
    DateTimeOffset? DeadlineUtc,
    string SubmissionStatus,
    int AttemptCount,
    DateTimeOffset? LastSubmittedAtUtc,
    int DelayDays,
    int DelayWeeks,
    bool CodeEnabled,
    bool ReportEnabled,
    string? CodeStatus,
    string? ReportStatus,
    int? BestSubmissionId);
