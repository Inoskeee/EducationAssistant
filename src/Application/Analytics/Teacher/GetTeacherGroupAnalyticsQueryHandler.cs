using System.Text.Json;
using EducationAssistant.Application.Abstractions;
using EducationAssistant.Domain.Labs;
using MediatR;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EducationAssistant.Application.Analytics.Teacher;

public sealed class GetTeacherGroupAnalyticsQueryHandler
    : IRequestHandler<GetTeacherGroupAnalyticsQuery, TeacherGroupAnalyticsResult>
{
    private readonly ITeacherAssignmentRepository _assignments;
    private readonly ILabSubmissionRepository _submissions;
    private readonly ILaboratoryWorkRepository _labWorks;
    private readonly ILabComponentConfigRepository _componentConfigRepo;
    private readonly ILabSubmissionSuspiciousFragmentRepository _fragments;
    private readonly ILogger<GetTeacherGroupAnalyticsQueryHandler> _logger;
    private readonly LabTopicOptions _topicOptions;
    private readonly TopicWeaknessWeightsOptions _weights;

    public GetTeacherGroupAnalyticsQueryHandler(
        ITeacherAssignmentRepository assignments,
        ILabSubmissionRepository submissions,
        ILaboratoryWorkRepository labWorks,
        ILabComponentConfigRepository componentConfigRepo,
        ILabSubmissionSuspiciousFragmentRepository fragments,
        ILogger<GetTeacherGroupAnalyticsQueryHandler> logger,
        IOptions<LabTopicOptions> topicOptions,
        IOptions<TopicWeaknessWeightsOptions> weights)
    {
        _assignments = assignments;
        _submissions = submissions;
        _labWorks = labWorks;
        _componentConfigRepo = componentConfigRepo;
        _fragments = fragments;
        _logger = logger;
        _topicOptions = topicOptions.Value;
        _weights = weights.Value;
    }

    public async Task<TeacherGroupAnalyticsResult> Handle(GetTeacherGroupAnalyticsQuery request, CancellationToken ct)
    {
        var groups = await _assignments.GetGroupsByTeacherAsync(request.TeacherUserId, ct);
        var groupInfo = groups.FirstOrDefault(g => g.GroupId == request.GroupId);
        if (groupInfo is null)
            return new TeacherGroupAnalyticsResult(Forbidden: true, Response: null);

        var students = await _assignments.GetStudentsByGroupAsync(request.GroupId, ct);
        var studentIds = students.Select(s => s.StudentId).ToList();

        var groupContext = new TeacherGroupContextDto(
            groupInfo.GroupId, groupInfo.GroupCode, groupInfo.StreamId, groupInfo.StreamCode);

        // Group entity → assigned labs are determined by stream (group → stream)
        var assignedLabs = await _labWorks.GetAllActiveByStreamAsync(groupInfo.StreamId, ct);
        var labIds = assignedLabs.Select(l => l.Id).ToList();

        if (studentIds.Count == 0)
        {
            return new TeacherGroupAnalyticsResult(Forbidden: false, Response: new TeacherGroupAnalyticsResponse(
                groupContext,
                EmptySummary(0, assignedLabs.Count),
                Array.Empty<TeacherGroupLabAnalyticsDto>(),
                Array.Empty<TeacherGroupStudentRowDto>(),
                EmptyInsights(),
                GroupWeakTopics: Array.Empty<GroupTopicWeaknessDto>(),
                ReteachRecommendations: Array.Empty<ReteachRecommendationDto>()));
        }

        var configs = labIds.Count > 0
            ? await _componentConfigRepo.GetByLabIdsAsync(labIds, ct)
            : new Dictionary<int, LabComponentConfig>();

        // ALL component submissions for the group (not just completed) — needed to know who started.
        var allComponentSubs = await _submissions.GetAllComponentSubmissionsByStudentsAsync(studentIds, ct);

        // Group submissions: by (studentId, labId, component)
        var byStudentLabComponent = allComponentSubs
            .GroupBy(s => (s.StudentUserId, s.LaboratoryWorkId, s.Component))
            .ToDictionary(g => g.Key, g => g.OrderByDescending(s => s.CreatedAtUtc).ToList());

        // Build per-lab analytics
        var labDtos = assignedLabs
            .OrderBy(l => l.Number)
            .Select(lab => BuildLabAnalytics(lab, configs, students, byStudentLabComponent))
            .ToList();

        // Per-student rows
        var studentRows = BuildStudentRows(students, assignedLabs, configs, byStudentLabComponent);

        var activeStudents = studentRows.Count(r => r.LabsStarted > 0);
        var summary = BuildGroupSummary(groupInfo.StudentsCount, activeStudents, assignedLabs.Count, labDtos, studentRows);

        // Insights: top missing criteria + suspicious fragments aggregates
        var bestPerStudentLabComp = ExtractBestSubmissions(byStudentLabComponent);
        var insights = await BuildGroupInsights(students, bestPerStudentLabComp, ct);

        // Topic weakness — same approach as before but with all best component submissions
        var groupWeakTopics = ComputeGroupWeakTopics(bestPerStudentLabComp, activeStudents);
        var reteachRecs = TopicWeaknessCalculator.BuildReteachRecommendations(groupWeakTopics);

        // Deadline (only when labId is provided)
        TeacherGroupLabFilterDto? selectedLab = null;
        TeacherLabDeadlineSummaryDto? deadlineSummary = null;
        IReadOnlyList<TeacherLabStudentDeadlineRowDto>? deadlineStudents = null;

        if (request.LabId.HasValue)
        {
            var lab = assignedLabs.FirstOrDefault(l => l.Id == request.LabId.Value)
                     ?? await _labWorks.GetByIdAsync(request.LabId.Value, ct);
            if (lab != null)
            {
                selectedLab = new TeacherGroupLabFilterDto(lab.Id, lab.Number, lab.Title, lab.DeadlineUtc);
                configs.TryGetValue(lab.Id, out var cfg);
                var codeEnabled = cfg?.CodeEnabled ?? true;
                var reportEnabled = cfg?.ReportEnabled ?? true;
                var now = DateTimeOffset.UtcNow;

                var rows = students
                    .Select(s => DeadlineCalculator.BuildStudentDeadlineRow(
                        s, lab, codeEnabled, reportEnabled, byStudentLabComponent, now))
                    .OrderBy(r => r.FullName)
                    .ToList();

                deadlineStudents = rows;
                deadlineSummary = DeadlineCalculator.BuildDeadlineSummary(rows, students.Count);
            }
        }

        return new TeacherGroupAnalyticsResult(Forbidden: false, Response: new TeacherGroupAnalyticsResponse(
            groupContext, summary, labDtos, studentRows, insights,
            selectedLab, deadlineSummary, deadlineStudents,
            groupWeakTopics, reteachRecs));
    }

    // ── Per-lab analytics ───────────────────────────────────────────────────────

    private static TeacherGroupLabAnalyticsDto BuildLabAnalytics(
        LaboratoryWork lab,
        IReadOnlyDictionary<int, LabComponentConfig> configs,
        IReadOnlyList<TeacherStudentInfo> students,
        Dictionary<(int StudentId, int LabId, LabComponentType Component), List<LabSubmission>> byStudentLabComponent)
    {
        configs.TryGetValue(lab.Id, out var cfg);
        var codeEnabled = cfg?.CodeEnabled ?? true;
        var reportEnabled = cfg?.ReportEnabled ?? true;

        var components = new List<TeacherGroupComponentAnalyticsDto>(2);
        components.Add(BuildComponentAnalytics(LabComponentType.Code, codeEnabled, lab.Id, students, byStudentLabComponent));
        components.Add(BuildComponentAnalytics(LabComponentType.Report, reportEnabled, lab.Id, students, byStudentLabComponent));

        // Per-student lab status
        var studentsStarted = students.Count(s => StudentTouchedLab(s.StudentId, lab.Id, codeEnabled, reportEnabled, byStudentLabComponent));
        var studentsCompleted = students.Count(s =>
            StudentCompletedLab(s.StudentId, lab.Id, codeEnabled, reportEnabled, byStudentLabComponent));

        var completionRate = students.Count == 0
            ? 0
            : Math.Round((double)studentsCompleted / students.Count, 2);

        // Average issues / criteria across best component submissions for this lab
        var bestResults = students
            .SelectMany(s => GetBestComponentResults(s.StudentId, lab.Id, codeEnabled, reportEnabled, byStudentLabComponent))
            .ToList();

        var avgIssues = AverageIssues(bestResults);
        var avgCriteria = AverageCriteria(bestResults);

        return new TeacherGroupLabAnalyticsDto(
            lab.Id, lab.Number, lab.Title, lab.DeadlineUtc,
            studentsStarted, studentsCompleted, completionRate,
            components, avgIssues, avgCriteria);
    }

    private static TeacherGroupComponentAnalyticsDto BuildComponentAnalytics(
        LabComponentType component,
        bool enabled,
        int labId,
        IReadOnlyList<TeacherStudentInfo> students,
        Dictionary<(int StudentId, int LabId, LabComponentType Component), List<LabSubmission>> byStudentLabComponent)
    {
        if (!enabled)
            return new TeacherGroupComponentAnalyticsDto(component.ToString(), false, 0, 0, 0, 0, 0, 0, 0);

        int submitted = 0, completed = 0, processing = 0, failed = 0, critical = 0, needsAttention = 0;

        foreach (var s in students)
        {
            if (!byStudentLabComponent.TryGetValue((s.StudentId, labId, component), out var subs) || subs.Count == 0)
                continue;

            submitted++;

            // Latest submission state
            var latest = subs[0]; // already ordered desc
            switch (latest.Status)
            {
                case LabSubmissionStatus.Processing: processing++; break;
                case LabSubmissionStatus.Failed: failed++; break;
                case LabSubmissionStatus.Completed: completed++; break;
            }

            // Best status by quality (if any completed)
            var best = SubmissionAttemptRanker.PickBest(subs);
            if (best?.Result?.ReviewStatus == "critical") critical++;
            else if (best?.Result?.ReviewStatus == "needs_attention") needsAttention++;
        }

        var rate = students.Count == 0 ? 0 : Math.Round((double)completed / students.Count, 2);

        return new TeacherGroupComponentAnalyticsDto(
            component.ToString(), true, submitted, completed, processing, failed, critical, needsAttention, rate);
    }

    private static bool StudentTouchedLab(
        int studentId, int labId, bool codeEnabled, bool reportEnabled,
        Dictionary<(int StudentId, int LabId, LabComponentType Component), List<LabSubmission>> byStudentLabComponent)
    {
        if (codeEnabled && byStudentLabComponent.TryGetValue((studentId, labId, LabComponentType.Code), out var c) && c.Count > 0) return true;
        if (reportEnabled && byStudentLabComponent.TryGetValue((studentId, labId, LabComponentType.Report), out var r) && r.Count > 0) return true;
        return false;
    }

    private static bool StudentCompletedLab(
        int studentId, int labId, bool codeEnabled, bool reportEnabled,
        Dictionary<(int StudentId, int LabId, LabComponentType Component), List<LabSubmission>> byStudentLabComponent)
    {
        if (codeEnabled && !HasCompletedComponent(studentId, labId, LabComponentType.Code, byStudentLabComponent)) return false;
        if (reportEnabled && !HasCompletedComponent(studentId, labId, LabComponentType.Report, byStudentLabComponent)) return false;
        return codeEnabled || reportEnabled;
    }

    private static bool HasCompletedComponent(
        int studentId, int labId, LabComponentType component,
        Dictionary<(int StudentId, int LabId, LabComponentType Component), List<LabSubmission>> byStudentLabComponent)
        => byStudentLabComponent.TryGetValue((studentId, labId, component), out var subs)
           && subs.Any(s => s.Status == LabSubmissionStatus.Completed && s.Result != null);

    private static IEnumerable<LabSubmissionResult> GetBestComponentResults(
        int studentId, int labId, bool codeEnabled, bool reportEnabled,
        Dictionary<(int StudentId, int LabId, LabComponentType Component), List<LabSubmission>> byStudentLabComponent)
    {
        if (codeEnabled
            && byStudentLabComponent.TryGetValue((studentId, labId, LabComponentType.Code), out var code))
        {
            var b = SubmissionAttemptRanker.PickBest(code);
            if (b?.Result != null) yield return b.Result;
        }
        if (reportEnabled
            && byStudentLabComponent.TryGetValue((studentId, labId, LabComponentType.Report), out var rep))
        {
            var b = SubmissionAttemptRanker.PickBest(rep);
            if (b?.Result != null) yield return b.Result;
        }
    }

    // ── Student rows ────────────────────────────────────────────────────────────

    private static IReadOnlyList<TeacherGroupStudentRowDto> BuildStudentRows(
        IReadOnlyList<TeacherStudentInfo> students,
        IReadOnlyList<LaboratoryWork> assignedLabs,
        IReadOnlyDictionary<int, LabComponentConfig> configs,
        Dictionary<(int StudentId, int LabId, LabComponentType Component), List<LabSubmission>> byStudentLabComponent)
    {
        var rows = new List<TeacherGroupStudentRowDto>();
        foreach (var s in students)
        {
            int labsStarted = 0, labsCompleted = 0, componentsCompleted = 0;
            int highIssues = 0, missingCriteria = 0, attemptsTotal = 0;
            DateTimeOffset? lastActivity = null;
            var statusList = new List<string?>();

            foreach (var lab in assignedLabs)
            {
                configs.TryGetValue(lab.Id, out var cfg);
                var codeEnabled = cfg?.CodeEnabled ?? true;
                var reportEnabled = cfg?.ReportEnabled ?? true;

                var touched = StudentTouchedLab(s.StudentId, lab.Id, codeEnabled, reportEnabled, byStudentLabComponent);
                if (touched) labsStarted++;
                if (StudentCompletedLab(s.StudentId, lab.Id, codeEnabled, reportEnabled, byStudentLabComponent))
                    labsCompleted++;

                foreach (var (enabled, comp) in new[] { (codeEnabled, LabComponentType.Code), (reportEnabled, LabComponentType.Report) })
                {
                    if (!enabled) continue;
                    if (!byStudentLabComponent.TryGetValue((s.StudentId, lab.Id, comp), out var subs) || subs.Count == 0) continue;

                    attemptsTotal += subs.Count;
                    var latestTime = subs[0].CompletedAtUtc ?? subs[0].CreatedAtUtc;
                    if (lastActivity is null || latestTime > lastActivity) lastActivity = latestTime;

                    var best = SubmissionAttemptRanker.PickBest(subs);
                    if (best?.Result != null)
                    {
                        componentsCompleted++;
                        highIssues += best.Result.IssuesHigh ?? 0;
                        missingCriteria += best.Result.CriteriaMissing ?? 0;
                        statusList.Add(best.Result.ReviewStatus);
                    }
                }
            }

            var trend = ComputeStudentTrend(s.StudentId, assignedLabs, configs, byStudentLabComponent);
            var risk = DetermineRiskLevel(labsStarted, statusList, highIssues, missingCriteria);

            rows.Add(new TeacherGroupStudentRowDto(
                s.StudentId, s.FullName,
                labsStarted, labsCompleted, componentsCompleted,
                highIssues, missingCriteria, attemptsTotal,
                lastActivity, trend, risk));
        }

        return rows.OrderByDescending(r => r.LabsCompleted).ThenBy(r => r.FullName).ToList();
    }

    private static string ComputeStudentTrend(
        int studentId,
        IReadOnlyList<LaboratoryWork> assignedLabs,
        IReadOnlyDictionary<int, LabComponentConfig> configs,
        Dictionary<(int StudentId, int LabId, LabComponentType Component), List<LabSubmission>> byStudentLabComponent)
    {
        var bestResults = new List<(int LabNum, LabSubmissionResult Result)>();
        foreach (var lab in assignedLabs.OrderBy(l => l.Number))
        {
            configs.TryGetValue(lab.Id, out var cfg);
            var codeEnabled = cfg?.CodeEnabled ?? true;
            var reportEnabled = cfg?.ReportEnabled ?? true;
            foreach (var r in GetBestComponentResults(studentId, lab.Id, codeEnabled, reportEnabled, byStudentLabComponent))
                bestResults.Add((lab.Number, r));
        }

        if (bestResults.Count < 2) return "not_enough_data";

        var half = bestResults.Count / 2;
        var first = bestResults.Take(Math.Max(1, half)).Select(x => x.Result).ToList();
        var last = bestResults.TakeLast(Math.Max(1, half)).Select(x => x.Result).ToList();

        var firstHigh = first.Average(r => r.IssuesHigh ?? 0);
        var lastHigh = last.Average(r => r.IssuesHigh ?? 0);
        if (last.Any(r => r.ReviewStatus == "critical") && !first.Any(r => r.ReviewStatus == "critical")) return "worsening";
        var delta = lastHigh - firstHigh;
        if (delta <= -0.5) return "improving";
        if (delta >= 0.5) return "worsening";
        return "stable";
    }

    private static string DetermineRiskLevel(int labsStarted, IReadOnlyList<string?> statuses, int highIssues, int missingCriteria)
    {
        if (labsStarted == 0) return "none";
        if (statuses.Any(s => s == "critical") || highIssues > 5 || missingCriteria > 5) return "high";
        if (statuses.Any(s => s == "needs_attention") || highIssues > 2 || missingCriteria > 2) return "medium";
        if (statuses.Any() && statuses.All(s => s == "ok")) return "ok";
        return "low";
    }

    // ── Group summary ───────────────────────────────────────────────────────────

    private static TeacherGroupSummaryDto BuildGroupSummary(
        int totalStudents,
        int activeStudents,
        int assignedLabsCount,
        IReadOnlyList<TeacherGroupLabAnalyticsDto> labs,
        IReadOnlyList<TeacherGroupStudentRowDto> rows)
    {
        var labsCovered = labs.Count(l => l.StudentsStarted > 0);
        var componentsCompleted = rows.Sum(r => r.ComponentsCompleted);
        var critical = rows.Count(r => r.RiskLevel == "high");
        var needsAttention = rows.Count(r => r.RiskLevel == "medium");
        var totalHigh = rows.Sum(r => r.HighIssuesTotal);
        var totalMissing = rows.Sum(r => r.MissingCriteriaTotal);
        var completionRate = totalStudents == 0 || assignedLabsCount == 0
            ? 0
            : Math.Round((double)rows.Sum(r => r.LabsCompleted) / (totalStudents * assignedLabsCount), 2);

        var trend = ComputeGroupTrend(rows);

        return new TeacherGroupSummaryDto(
            totalStudents, activeStudents, assignedLabsCount, labsCovered,
            componentsCompleted, critical, needsAttention,
            totalHigh, totalMissing, completionRate, trend);
    }

    private static string ComputeGroupTrend(IReadOnlyList<TeacherGroupStudentRowDto> rows)
    {
        var withTrend = rows.Where(r => r.TrendLabel != "not_enough_data").ToList();
        if (withTrend.Count == 0) return "not_enough_data";
        var improving = withTrend.Count(r => r.TrendLabel == "improving");
        var worsening = withTrend.Count(r => r.TrendLabel == "worsening");
        if (improving > worsening * 1.5) return "improving";
        if (worsening > improving * 1.5) return "worsening";
        return "stable";
    }

    private static TeacherGroupSummaryDto EmptySummary(int totalStudents, int assignedLabsCount)
        => new(totalStudents, 0, assignedLabsCount, 0, 0, 0, 0, 0, 0, 0, "not_enough_data");

    // ── Insights ────────────────────────────────────────────────────────────────

    private async Task<TeacherGroupInsightsDto> BuildGroupInsights(
        IReadOnlyList<TeacherStudentInfo> students,
        IReadOnlyList<LabSubmission> bestSubmissions,
        CancellationToken ct)
    {
        // Top missing criteria across the group
        var criterionAcc = new Dictionary<string, MissingCriterionAcc>(StringComparer.OrdinalIgnoreCase);

        foreach (var sub in bestSubmissions)
        {
            if (sub.Result?.ResultJson is not { Length: > 0 } raw) continue;
            try
            {
                var json = AnalyticsHelper.StripMarkdownFences(raw);
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;
                if (!root.TryGetProperty("review", out var review)) continue;
                if (!review.TryGetProperty("criterion_results", out var arr) || arr.ValueKind != JsonValueKind.Array)
                    continue;

                foreach (var item in arr.EnumerateArray())
                {
                    var status = item.TryGetProperty("status", out var st) ? st.GetString() : null;
                    if (status is null or "met" or "not_applicable") continue;
                    var id = item.TryGetProperty("criterion_id", out var cid) ? cid.GetString() ?? "" : "";
                    if (string.IsNullOrEmpty(id)) continue;
                    var title = item.TryGetProperty("title", out var t) ? t.GetString() ?? "" : "";

                    if (!criterionAcc.TryGetValue(id, out var acc))
                    {
                        acc = new MissingCriterionAcc { CriterionId = id, Title = title, Component = sub.Component.ToString() };
                        criterionAcc[id] = acc;
                    }
                    if (status == "missing") acc.Missing++;
                    else if (status == "partial") acc.Partial++;
                    acc.Students.Add(sub.StudentUserId);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to parse criterion_results for submission {Id}", sub.Id);
            }
        }

        var topMissing = criterionAcc.Values
            .OrderByDescending(a => a.Missing * 2 + a.Partial)
            .Take(8)
            .Select(a => new TeacherGroupTopMissingCriterionDto(
                a.CriterionId, a.Title, a.Component, a.Missing, a.Partial, a.Students.Count))
            .ToList();

        // Suspicious fragments: aggregate by submission ids
        var bestIds = bestSubmissions.Select(s => s.Id).ToList();
        var fragments = bestIds.Count > 0
            ? await _fragments.GetBySubmissionIdsAsync(bestIds, ct)
            : Array.Empty<LabSubmissionSuspiciousFragment>();

        var subToStudent = bestSubmissions.ToDictionary(s => s.Id, s => s.StudentUserId);
        var fragsByStudent = fragments
            .GroupBy(f => subToStudent.TryGetValue(f.LabSubmissionId, out var sid) ? sid : -1)
            .Where(g => g.Key != -1)
            .ToList();

        var fragHigh = fragments.Count(f => string.Equals(f.ConfidenceLevel, "high", StringComparison.OrdinalIgnoreCase));
        var fragMed = fragments.Count(f => string.Equals(f.ConfidenceLevel, "medium", StringComparison.OrdinalIgnoreCase));
        var studentNames = students.ToDictionary(s => s.StudentId, s => s.FullName);
        var topSuspicious = fragsByStudent
            .OrderByDescending(g => g.Count(f => string.Equals(f.ConfidenceLevel, "high", StringComparison.OrdinalIgnoreCase)))
            .ThenByDescending(g => g.Count())
            .Take(5)
            .Select(g => new TeacherGroupSuspiciousSummaryDto(
                g.Key,
                studentNames.TryGetValue(g.Key, out var n) ? n : $"Студент #{g.Key}",
                g.Count(),
                g.Count(f => string.Equals(f.ConfidenceLevel, "high", StringComparison.OrdinalIgnoreCase)),
                g.Count(f => string.Equals(f.ConfidenceLevel, "medium", StringComparison.OrdinalIgnoreCase))))
            .ToList();

        return new TeacherGroupInsightsDto(
            topMissing, topSuspicious, fragsByStudent.Count, fragHigh, fragMed);
    }

    private static TeacherGroupInsightsDto EmptyInsights() => new(
        Array.Empty<TeacherGroupTopMissingCriterionDto>(),
        Array.Empty<TeacherGroupSuspiciousSummaryDto>(),
        0, 0, 0);

    private sealed class MissingCriterionAcc
    {
        public string CriterionId { get; set; } = "";
        public string Title { get; set; } = "";
        public string Component { get; set; } = "";
        public int Missing { get; set; }
        public int Partial { get; set; }
        public HashSet<int> Students { get; } = new();
    }

    // ── Helpers: averages and best submissions ─────────────────────────────────

    private static AnalyticsAverageIssuesDto AverageIssues(IReadOnlyList<LabSubmissionResult> results)
    {
        if (results.Count == 0) return new(0, 0, 0, 0);
        return new AnalyticsAverageIssuesDto(
            Math.Round(results.Average(r => r.IssuesHigh ?? 0), 1),
            Math.Round(results.Average(r => r.IssuesMedium ?? 0), 1),
            Math.Round(results.Average(r => r.IssuesLow ?? 0), 1),
            Math.Round(results.Average(r => r.IssuesTotal ?? 0), 1));
    }

    private static AnalyticsAverageCriteriaDto AverageCriteria(IReadOnlyList<LabSubmissionResult> results)
    {
        if (results.Count == 0) return new(0, 0, 0, 0);
        return new AnalyticsAverageCriteriaDto(
            Math.Round(results.Average(r => r.CriteriaMet ?? 0), 1),
            Math.Round(results.Average(r => r.CriteriaPartial ?? 0), 1),
            Math.Round(results.Average(r => r.CriteriaMissing ?? 0), 1),
            Math.Round(results.Average(r => r.CriteriaUnknown ?? 0), 1));
    }

    private static IReadOnlyList<LabSubmission> ExtractBestSubmissions(
        Dictionary<(int StudentId, int LabId, LabComponentType Component), List<LabSubmission>> byStudentLabComponent)
    {
        var result = new List<LabSubmission>();
        foreach (var kvp in byStudentLabComponent)
        {
            var best = SubmissionAttemptRanker.PickBest(kvp.Value);
            if (best?.Result != null) result.Add(best);
        }
        return result;
    }

    private IReadOnlyList<GroupTopicWeaknessDto> ComputeGroupWeakTopics(
        IReadOnlyList<LabSubmission> bestSubmissions, int activeStudents)
    {
        if (bestSubmissions.Count == 0 || activeStudents == 0)
            return Array.Empty<GroupTopicWeaknessDto>();
        try
        {
            var coveredLabNums = bestSubmissions
                .Where(s => s.LaboratoryWork != null)
                .Select(s => s.LaboratoryWork!.Number).Distinct();
            var allObservedTopics = bestSubmissions
                .Where(s => s.Result?.ResultJson is { Length: > 0 })
                .SelectMany(s => TopicWeaknessCalculator.ParseTopicIssues(s.Result!.ResultJson, s.Id, _logger)
                    .Select(t => t.TopicKey))
                .Distinct(StringComparer.OrdinalIgnoreCase);
            var allowed = _topicOptions.GetAllowedTopics(coveredLabNums, allObservedTopics);
            return TopicWeaknessCalculator.CalculateGroupWeakTopics(
                bestSubmissions, activeStudents, allowed, _weights, _logger);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to compute group weak topics");
            return Array.Empty<GroupTopicWeaknessDto>();
        }
    }
}
