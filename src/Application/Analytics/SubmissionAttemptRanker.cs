using EducationAssistant.Domain.Labs;

namespace EducationAssistant.Application.Analytics;

public static class SubmissionAttemptRanker
{
    // Lower is better. ok < has_remarks < needs_attention < critical < unknown.
    private static int ReviewStatusRank(string? status) => status switch
    {
        "ok" => 0,
        "has_remarks" => 1,
        "needs_attention" => 2,
        "critical" => 3,
        _ => 4, // null / unknown / future values
    };

    public static LabSubmission? PickBest(IEnumerable<LabSubmission> submissions)
        => submissions
            .Where(s => s.Status == LabSubmissionStatus.Completed && s.Result != null)
            .OrderBy(s => ReviewStatusRank(s.Result!.ReviewStatus))
            .ThenBy(s => s.Result!.IssuesHigh ?? int.MaxValue)
            .ThenBy(s => s.Result!.IssuesMedium ?? int.MaxValue)
            .ThenBy(s => s.Result!.IssuesLow ?? int.MaxValue)
            .ThenBy(s => s.Result!.CriteriaMissing ?? int.MaxValue)
            .ThenBy(s => s.Result!.CriteriaPartial ?? int.MaxValue)
            .ThenByDescending(s => s.Result!.CriteriaMet ?? 0)
            .ThenByDescending(s => s.CompletedAtUtc ?? DateTimeOffset.MinValue)
            .FirstOrDefault();
}
