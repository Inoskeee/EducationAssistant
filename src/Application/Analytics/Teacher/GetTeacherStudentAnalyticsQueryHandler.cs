using System.Text.Json;
using EducationAssistant.Application.Abstractions;
using EducationAssistant.Application.Analytics;
using EducationAssistant.Domain.Labs;
using MediatR;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EducationAssistant.Application.Analytics.Teacher;

public sealed class GetTeacherStudentAnalyticsQueryHandler
    : IRequestHandler<GetTeacherStudentAnalyticsQuery, TeacherStudentAnalyticsResult>
{
    private readonly ITeacherAssignmentRepository _assignments;
    private readonly ILabSubmissionRepository _submissions;
    private readonly ILaboratoryWorkRepository _labWorks;
    private readonly ILabComponentConfigRepository _componentConfigRepo;
    private readonly ILabAttemptAllowanceRepository _allowances;
    private readonly ILabSubmissionSuspiciousFragmentRepository _fragments;
    private readonly ILogger<GetTeacherStudentAnalyticsQueryHandler> _logger;
    private readonly LabTopicOptions _topicOptions;
    private readonly TopicWeaknessWeightsOptions _weights;

    public GetTeacherStudentAnalyticsQueryHandler(
        ITeacherAssignmentRepository assignments,
        ILabSubmissionRepository submissions,
        ILaboratoryWorkRepository labWorks,
        ILabComponentConfigRepository componentConfigRepo,
        ILabAttemptAllowanceRepository allowances,
        ILabSubmissionSuspiciousFragmentRepository fragments,
        ILogger<GetTeacherStudentAnalyticsQueryHandler> logger,
        IOptions<LabTopicOptions> topicOptions,
        IOptions<TopicWeaknessWeightsOptions> weights)
    {
        _assignments = assignments;
        _submissions = submissions;
        _labWorks = labWorks;
        _componentConfigRepo = componentConfigRepo;
        _allowances = allowances;
        _fragments = fragments;
        _logger = logger;
        _topicOptions = topicOptions.Value;
        _weights = weights.Value;
    }

    public async Task<TeacherStudentAnalyticsResult> Handle(GetTeacherStudentAnalyticsQuery request, CancellationToken ct)
    {
        var hasAccess = await _assignments.IsTeacherAssignedToGroupAsync(request.TeacherUserId, request.GroupId, ct);
        if (!hasAccess)
            return new TeacherStudentAnalyticsResult(Forbidden: true, Response: null);

        var students = await _assignments.GetStudentsByGroupAsync(request.GroupId, ct);
        var studentInfo = students.FirstOrDefault(s => s.StudentId == request.StudentId);
        if (studentInfo is null)
            return new TeacherStudentAnalyticsResult(Forbidden: true, Response: null);

        var groups = await _assignments.GetGroupsByTeacherAsync(request.TeacherUserId, ct);
        var groupInfo = groups.First(g => g.GroupId == request.GroupId);

        var studentContext = new TeacherStudentContextDto(
            studentInfo.StudentId, studentInfo.FullName, groupInfo.GroupId, groupInfo.GroupCode);

        var assignedLabs = await _labWorks.GetAllActiveByStreamAsync(groupInfo.StreamId, ct);
        var labIds = assignedLabs.Select(l => l.Id).ToList();
        var configs = labIds.Count > 0
            ? await _componentConfigRepo.GetByLabIdsAsync(labIds, ct)
            : new Dictionary<int, LabComponentConfig>();

        // All component subs across the whole group (for comparison) and for the student
        var groupComponentSubs = await _submissions.GetAllComponentSubmissionsByStudentsAsync(
            students.Select(s => s.StudentId).ToList(), ct);
        var byStudentLabComponent = groupComponentSubs
            .GroupBy(s => (s.StudentUserId, s.LaboratoryWorkId, s.Component))
            .ToDictionary(g => g.Key, g => g.OrderByDescending(s => s.CreatedAtUtc).ToList());

        // For lab list reusing student-side analytics shape
        var allowanceMap = labIds.Count > 0
            ? await _allowances.GetExtraAttemptsByLabsAndStudentAsync(labIds, request.StudentId, ct)
            : new Dictionary<int, int>();

        var allLabsToShow = new Dictionary<int, LaboratoryWork>();
        foreach (var lab in assignedLabs) allLabsToShow[lab.Id] = lab;

        var studentLabDtos = allLabsToShow.Values
            .OrderBy(l => l.Number)
            .Select(lab => BuildStudentLabAnalytics(lab, request.StudentId, configs, allowanceMap, byStudentLabComponent))
            .ToList();

        var summary = BuildStudentSummary(studentLabDtos, byStudentLabComponent, request.StudentId, assignedLabs, configs);
        var comparison = BuildComparison(request.StudentId, students, assignedLabs, configs, byStudentLabComponent);

        var bestStudentSubs = ExtractStudentBestComponentSubs(request.StudentId, assignedLabs, configs, byStudentLabComponent);
        var insights = await BuildInsights(request.StudentId, bestStudentSubs, ct);

        var weakTopics = ComputeWeakTopics(bestStudentSubs);
        var recommendations = TopicWeaknessCalculator.BuildRecommendations(weakTopics);

        // Deadline detail when labId provided
        TeacherGroupLabFilterDto? selectedLab = null;
        TeacherStudentLabDeadlineDto? selectedLabSubmission = null;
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
                selectedLabSubmission = BuildStudentLabDeadline(
                    studentInfo, lab, codeEnabled, reportEnabled, byStudentLabComponent, DateTimeOffset.UtcNow);
            }
        }

        return new TeacherStudentAnalyticsResult(Forbidden: false, Response: new TeacherStudentAnalyticsResponse(
            studentContext, summary, comparison, studentLabDtos, insights,
            selectedLab, selectedLabSubmission, weakTopics, recommendations));
    }

    // ── Per-lab analytics for one student (mirrors student handler) ─────────────

    private static StudentLabAnalyticsDto BuildStudentLabAnalytics(
        LaboratoryWork lab,
        int studentId,
        IReadOnlyDictionary<int, LabComponentConfig> configs,
        IReadOnlyDictionary<int, int> allowanceMap,
        Dictionary<(int StudentId, int LabId, LabComponentType Component), List<LabSubmission>> byStudentLabComponent)
    {
        configs.TryGetValue(lab.Id, out var cfg);
        var codeEnabled = cfg?.CodeEnabled ?? true;
        var reportEnabled = cfg?.ReportEnabled ?? true;
        var extra = allowanceMap.TryGetValue(lab.Id, out var e) ? e : 0;
        var attemptsAllowed = lab.DefaultMaxAttempts + extra;

        var components = new List<StudentComponentAnalyticsDto>(2)
        {
            BuildComponentDto(LabComponentType.Code, codeEnabled, studentId, lab.Id, attemptsAllowed, byStudentLabComponent),
            BuildComponentDto(LabComponentType.Report, reportEnabled, studentId, lab.Id, attemptsAllowed, byStudentLabComponent)
        };

        var status = ComputeLabCompletionStatus(components);
        return new StudentLabAnalyticsDto(lab.Id, lab.Number, lab.Title, lab.DeadlineUtc, status, components);
    }

    private static StudentComponentAnalyticsDto BuildComponentDto(
        LabComponentType component,
        bool enabled,
        int studentId,
        int labId,
        int attemptsAllowed,
        Dictionary<(int StudentId, int LabId, LabComponentType Component), List<LabSubmission>> byStudentLabComponent)
    {
        byStudentLabComponent.TryGetValue((studentId, labId, component), out var subs);
        subs ??= new List<LabSubmission>();

        var attemptsUsed = subs.Count;
        var remaining = Math.Max(0, attemptsAllowed - attemptsUsed);
        var latest = subs.FirstOrDefault();
        var best = SubmissionAttemptRanker.PickBest(subs);
        var br = best?.Result;
        var state = latest is null ? "not_started"
            : latest.Status switch
            {
                LabSubmissionStatus.Processing => "processing",
                LabSubmissionStatus.Failed => "failed",
                LabSubmissionStatus.Completed => "completed",
                _ => "not_started",
            };
        var lastSubmittedAt = latest?.CompletedAtUtc ?? latest?.CreatedAtUtc;

        return new StudentComponentAnalyticsDto(
            component.ToString(), enabled, state, attemptsUsed, attemptsAllowed, remaining,
            best?.Id, latest?.Id, lastSubmittedAt, br?.ReviewStatus,
            br is null ? new AnalyticsIssuesDto(0, 0, 0, 0)
                : new AnalyticsIssuesDto(br.IssuesHigh ?? 0, br.IssuesMedium ?? 0, br.IssuesLow ?? 0, br.IssuesTotal ?? 0),
            br is null ? new AnalyticsCriteriaDto(0, 0, 0, 0)
                : new AnalyticsCriteriaDto(br.CriteriaMet ?? 0, br.CriteriaPartial ?? 0, br.CriteriaMissing ?? 0, br.CriteriaUnknown ?? 0),
            br?.RecommendationsTotal ?? 0);
    }

    private static string ComputeLabCompletionStatus(IReadOnlyList<StudentComponentAnalyticsDto> components)
    {
        var enabled = components.Where(c => c.Enabled).ToList();
        if (enabled.Count == 0) return "not_started";
        var completed = enabled.Where(c => c.SubmissionState == "completed").ToList();
        var anyTouched = enabled.Any(c => c.SubmissionState != "not_started");
        if (completed.Count < enabled.Count) return anyTouched ? "in_progress" : "not_started";
        if (completed.Any(c => c.ReviewStatus == "critical")) return "critical";
        if (completed.Any(c => c.ReviewStatus == "needs_attention")) return "needs_attention";
        return "completed";
    }

    // ── Summary ────────────────────────────────────────────────────────────────

    private static TeacherStudentSummaryDto BuildStudentSummary(
        IReadOnlyList<StudentLabAnalyticsDto> labs,
        Dictionary<(int StudentId, int LabId, LabComponentType Component), List<LabSubmission>> byStudentLabComponent,
        int studentId,
        IReadOnlyList<LaboratoryWork> assignedLabs,
        IReadOnlyDictionary<int, LabComponentConfig> configs)
    {
        var labsStarted = labs.Count(l => l.LabCompletionStatus != "not_started");
        var labsCompleted = labs.Count(l => l.LabCompletionStatus is "completed" or "needs_attention" or "critical");
        var enabledComps = labs.SelectMany(l => l.Components.Where(c => c.Enabled)).ToList();
        var componentsCompleted = enabledComps.Count(c => c.SubmissionState == "completed");
        var highIssues = enabledComps.Sum(c => c.Issues.High);
        var missingCriteria = enabledComps.Sum(c => c.Criteria.Missing);
        var attempts = enabledComps.Sum(c => c.AttemptsUsed);
        var statuses = enabledComps.Where(c => c.ReviewStatus != null).Select(c => c.ReviewStatus).ToList();

        var trend = ComputeStudentTrend(studentId, assignedLabs, configs, byStudentLabComponent);
        var risk = DetermineRisk(labsStarted, statuses!, highIssues, missingCriteria);

        return new TeacherStudentSummaryDto(
            labsStarted, labsCompleted, componentsCompleted, highIssues, missingCriteria, attempts, trend, risk);
    }

    private static string ComputeStudentTrend(
        int studentId,
        IReadOnlyList<LaboratoryWork> assignedLabs,
        IReadOnlyDictionary<int, LabComponentConfig> configs,
        Dictionary<(int StudentId, int LabId, LabComponentType Component), List<LabSubmission>> byStudentLabComponent)
    {
        var bestResults = new List<LabSubmissionResult>();
        foreach (var lab in assignedLabs.OrderBy(l => l.Number))
        {
            configs.TryGetValue(lab.Id, out var cfg);
            var codeEnabled = cfg?.CodeEnabled ?? true;
            var reportEnabled = cfg?.ReportEnabled ?? true;
            foreach (var (enabled, comp) in new[] { (codeEnabled, LabComponentType.Code), (reportEnabled, LabComponentType.Report) })
            {
                if (!enabled) continue;
                if (!byStudentLabComponent.TryGetValue((studentId, lab.Id, comp), out var subs)) continue;
                var b = SubmissionAttemptRanker.PickBest(subs);
                if (b?.Result != null) bestResults.Add(b.Result);
            }
        }
        if (bestResults.Count < 2) return "not_enough_data";
        var half = bestResults.Count / 2;
        var first = bestResults.Take(Math.Max(1, half)).ToList();
        var last = bestResults.TakeLast(Math.Max(1, half)).ToList();
        if (last.Any(r => r.ReviewStatus == "critical") && !first.Any(r => r.ReviewStatus == "critical")) return "worsening";
        var delta = last.Average(r => r.IssuesHigh ?? 0) - first.Average(r => r.IssuesHigh ?? 0);
        if (delta <= -0.5) return "improving";
        if (delta >= 0.5) return "worsening";
        return "stable";
    }

    private static string DetermineRisk(int labsStarted, IReadOnlyList<string> statuses, int highIssues, int missingCriteria)
    {
        if (labsStarted == 0) return "none";
        if (statuses.Any(s => s == "critical") || highIssues > 5 || missingCriteria > 5) return "high";
        if (statuses.Any(s => s == "needs_attention") || highIssues > 2 || missingCriteria > 2) return "medium";
        if (statuses.Count > 0 && statuses.All(s => s == "ok")) return "ok";
        return "low";
    }

    // ── Comparison ──────────────────────────────────────────────────────────────

    private static TeacherStudentComparisonDto BuildComparison(
        int studentId,
        IReadOnlyList<TeacherStudentInfo> students,
        IReadOnlyList<LaboratoryWork> assignedLabs,
        IReadOnlyDictionary<int, LabComponentConfig> configs,
        Dictionary<(int StudentId, int LabId, LabComponentType Component), List<LabSubmission>> byStudentLabComponent)
    {
        var perStudent = students.ToDictionary(
            s => s.StudentId,
            s => ComputeStudentMetrics(s.StudentId, assignedLabs, configs, byStudentLabComponent));

        var studentMetrics = perStudent[studentId];

        // Group averages computed across all students with at least one started component
        var withActivity = perStudent.Values.Where(m => m.StartedComponents > 0).ToList();
        StudentMetrics groupAverage = withActivity.Count == 0
            ? new StudentMetrics(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0)
            : new StudentMetrics(
                withActivity.Average(m => m.AssignedLabs),
                withActivity.Average(m => m.LabsCompleted),
                withActivity.Average(m => m.StartedComponents),
                withActivity.Average(m => m.CompletedComponents),
                withActivity.Average(m => m.HighIssuesPerCompletedComponent),
                withActivity.Average(m => m.MediumIssuesPerCompletedComponent),
                withActivity.Average(m => m.MissingCriteriaPerCompletedComponent),
                withActivity.Average(m => m.PartialCriteriaPerCompletedComponent),
                withActivity.Average(m => m.AttemptsPerStartedComponent),
                withActivity.Average(m => m.OnTimeSubmissionRate),
                withActivity.Average(m => m.CompletionRate),
                withActivity.Average(m => m.TotalAttempts));

        return new TeacherStudentComparisonDto(
            Cmp(studentMetrics.CompletionRate, groupAverage.CompletionRate),
            Cmp(studentMetrics.HighIssuesPerCompletedComponent, groupAverage.HighIssuesPerCompletedComponent),
            Cmp(studentMetrics.MediumIssuesPerCompletedComponent, groupAverage.MediumIssuesPerCompletedComponent),
            Cmp(studentMetrics.MissingCriteriaPerCompletedComponent, groupAverage.MissingCriteriaPerCompletedComponent),
            Cmp(studentMetrics.PartialCriteriaPerCompletedComponent, groupAverage.PartialCriteriaPerCompletedComponent),
            Cmp(studentMetrics.AttemptsPerStartedComponent, groupAverage.AttemptsPerStartedComponent),
            Cmp(studentMetrics.OnTimeSubmissionRate, groupAverage.OnTimeSubmissionRate));
    }

    private static ComparisonItemDto Cmp(double s, double g)
        => new(Math.Round(s, 2), Math.Round(g, 2), Math.Round(s - g, 2));

    private sealed record StudentMetrics(
        double AssignedLabs,
        double LabsCompleted,
        double StartedComponents,
        double CompletedComponents,
        double HighIssuesPerCompletedComponent,
        double MediumIssuesPerCompletedComponent,
        double MissingCriteriaPerCompletedComponent,
        double PartialCriteriaPerCompletedComponent,
        double AttemptsPerStartedComponent,
        double OnTimeSubmissionRate,
        double CompletionRate,
        double TotalAttempts);

    private static StudentMetrics ComputeStudentMetrics(
        int studentId,
        IReadOnlyList<LaboratoryWork> assignedLabs,
        IReadOnlyDictionary<int, LabComponentConfig> configs,
        Dictionary<(int StudentId, int LabId, LabComponentType Component), List<LabSubmission>> byStudentLabComponent)
    {
        int startedComponents = 0, completedComponents = 0;
        int highIssues = 0, mediumIssues = 0, missingCriteria = 0, partialCriteria = 0;
        int totalAttempts = 0, onTimeSubmissions = 0, totalCompletedSubs = 0;
        int labsCompleted = 0, totalEnabledComponents = 0;

        foreach (var lab in assignedLabs)
        {
            configs.TryGetValue(lab.Id, out var cfg);
            var codeEnabled = cfg?.CodeEnabled ?? true;
            var reportEnabled = cfg?.ReportEnabled ?? true;
            var labCompleted = true;
            var anyEnabled = false;

            foreach (var (enabled, comp) in new[] { (codeEnabled, LabComponentType.Code), (reportEnabled, LabComponentType.Report) })
            {
                if (!enabled) { continue; }
                anyEnabled = true;
                totalEnabledComponents++;

                if (!byStudentLabComponent.TryGetValue((studentId, lab.Id, comp), out var subs) || subs.Count == 0)
                {
                    labCompleted = false;
                    continue;
                }
                startedComponents++;
                totalAttempts += subs.Count;

                var best = SubmissionAttemptRanker.PickBest(subs);
                if (best?.Result is null) { labCompleted = false; continue; }

                completedComponents++;
                highIssues += best.Result.IssuesHigh ?? 0;
                mediumIssues += best.Result.IssuesMedium ?? 0;
                missingCriteria += best.Result.CriteriaMissing ?? 0;
                partialCriteria += best.Result.CriteriaPartial ?? 0;

                var submittedAt = best.CompletedAtUtc ?? best.CreatedAtUtc;
                if (lab.DeadlineUtc.HasValue)
                {
                    totalCompletedSubs++;
                    if (submittedAt <= lab.DeadlineUtc.Value) onTimeSubmissions++;
                }
            }
            if (anyEnabled && labCompleted) labsCompleted++;
        }

        double safe(double n, double d) => d > 0 ? n / d : 0;

        return new StudentMetrics(
            assignedLabs.Count,
            labsCompleted,
            startedComponents,
            completedComponents,
            safe(highIssues, completedComponents),
            safe(mediumIssues, completedComponents),
            safe(missingCriteria, completedComponents),
            safe(partialCriteria, completedComponents),
            safe(totalAttempts, startedComponents),
            safe(onTimeSubmissions, totalCompletedSubs),
            safe(labsCompleted, assignedLabs.Count),
            totalAttempts);
    }

    // ── Insights ───────────────────────────────────────────────────────────────

    private static IReadOnlyList<LabSubmission> ExtractStudentBestComponentSubs(
        int studentId,
        IReadOnlyList<LaboratoryWork> assignedLabs,
        IReadOnlyDictionary<int, LabComponentConfig> configs,
        Dictionary<(int StudentId, int LabId, LabComponentType Component), List<LabSubmission>> byStudentLabComponent)
    {
        var result = new List<LabSubmission>();
        foreach (var lab in assignedLabs.OrderBy(l => l.Number))
        {
            configs.TryGetValue(lab.Id, out var cfg);
            var codeEnabled = cfg?.CodeEnabled ?? true;
            var reportEnabled = cfg?.ReportEnabled ?? true;
            foreach (var (enabled, comp) in new[] { (codeEnabled, LabComponentType.Code), (reportEnabled, LabComponentType.Report) })
            {
                if (!enabled) continue;
                if (!byStudentLabComponent.TryGetValue((studentId, lab.Id, comp), out var subs)) continue;
                var b = SubmissionAttemptRanker.PickBest(subs);
                if (b?.Result != null) result.Add(b);
            }
        }
        return result;
    }

    private async Task<TeacherStudentInsightsDto> BuildInsights(
        int studentId, IReadOnlyList<LabSubmission> bestSubs, CancellationToken ct)
    {
        var priorityActions = new List<StudentPriorityActionDto>();
        var problemCriteria = new List<StudentCriterionIssueDto>();

        foreach (var s in bestSubs)
        {
            if (s.Result?.ResultJson is not { Length: > 0 } raw || s.LaboratoryWork is null) continue;
            var componentName = s.Component.ToString();
            try
            {
                var json = AnalyticsHelper.StripMarkdownFences(raw);
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;
                CollectPriorityActions(root, s.LaboratoryWork.Number, s.LaboratoryWork.Title, componentName, priorityActions);
                CollectProblemCriteria(root, s.LaboratoryWork.Number, s.LaboratoryWork.Title, componentName, problemCriteria);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to parse insights for submission {Id}", s.Id);
            }
        }

        // Suspicious fragments
        var ids = bestSubs.Select(s => s.Id).ToList();
        var fragments = ids.Count > 0
            ? await _fragments.GetBySubmissionIdsAsync(ids, ct)
            : Array.Empty<LabSubmissionSuspiciousFragment>();
        var subById = bestSubs.ToDictionary(s => s.Id);
        var fragDtos = fragments
            .Select(f =>
            {
                if (!subById.TryGetValue(f.LabSubmissionId, out var sub)) return null;
                var lab = sub.LaboratoryWork;
                var teacherQ = ParseTeacherQuestions(f.TeacherQuestionsJson);
                return new TeacherStudentSuspiciousFragmentDto(
                    sub.Id,
                    lab?.Number ?? 0,
                    lab?.Title ?? "",
                    sub.Component.ToString(),
                    f.ConfidenceLevel ?? "low",
                    f.Category ?? "",
                    f.Reason ?? "",
                    f.Excerpt ?? "",
                    teacherQ);
            })
            .Where(d => d != null)
            .Cast<TeacherStudentSuspiciousFragmentDto>()
            .ToList();

        return new TeacherStudentInsightsDto(
            priorityActions.Take(15).ToList(),
            problemCriteria.Take(20).ToList(),
            fragDtos);
    }

    private static IReadOnlyList<string> ParseTeacherQuestions(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return Array.Empty<string>();
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array) return Array.Empty<string>();
            return doc.RootElement.EnumerateArray()
                .Select(e => e.GetString())
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Cast<string>()
                .ToList();
        }
        catch
        {
            return Array.Empty<string>();
        }
    }

    private static void CollectPriorityActions(
        JsonElement root, int labNumber, string labTitle, string component, List<StudentPriorityActionDto> output)
    {
        if (!root.TryGetProperty("student_view", out var sv)) return;
        if (!sv.TryGetProperty("priority_actions", out var actions) || actions.ValueKind != JsonValueKind.Array) return;
        foreach (var item in actions.EnumerateArray())
        {
            string? text = null;
            if (item.ValueKind == JsonValueKind.String) text = item.GetString();
            else if (item.ValueKind == JsonValueKind.Object)
            {
                if (item.TryGetProperty("text", out var t)) text = t.GetString();
                else if (item.TryGetProperty("title", out var ti)) text = ti.GetString();
                else if (item.TryGetProperty("action", out var a)) text = a.GetString();
            }
            if (!string.IsNullOrWhiteSpace(text))
                output.Add(new StudentPriorityActionDto(labNumber, labTitle, component, text!));
        }
    }

    private static void CollectProblemCriteria(
        JsonElement root, int labNumber, string labTitle, string component, List<StudentCriterionIssueDto> output)
    {
        if (!root.TryGetProperty("review", out var review)) return;
        if (!review.TryGetProperty("criterion_results", out var arr) || arr.ValueKind != JsonValueKind.Array) return;
        foreach (var item in arr.EnumerateArray())
        {
            var status = item.TryGetProperty("status", out var st) ? st.GetString() : null;
            if (status is null or "met" or "not_applicable") continue;
            var criterionId = item.TryGetProperty("criterion_id", out var cid) ? cid.GetString() ?? "" : "";
            var title = item.TryGetProperty("title", out var t) ? t.GetString() ?? "" : "";
            var required = item.TryGetProperty("required", out var r) && r.ValueKind == JsonValueKind.True;
            var notes = item.TryGetProperty("notes", out var n) ? n.GetString() : null;
            output.Add(new StudentCriterionIssueDto(labNumber, labTitle, component, criterionId, title, status!, required, notes));
        }
    }

    // ── Topic weakness ──────────────────────────────────────────────────────────

    private IReadOnlyList<TopicWeaknessDto> ComputeWeakTopics(IReadOnlyList<LabSubmission> bestSubs)
    {
        if (bestSubs.Count == 0) return Array.Empty<TopicWeaknessDto>();
        try
        {
            var completedLabNums = bestSubs.Select(s => s.LaboratoryWork!.Number);
            var allObservedTopics = bestSubs
                .Where(s => s.Result?.ResultJson is { Length: > 0 })
                .SelectMany(s => TopicWeaknessCalculator.ParseTopicIssues(s.Result!.ResultJson, s.Id, _logger)
                    .Select(t => t.TopicKey))
                .Distinct(StringComparer.OrdinalIgnoreCase);
            var allowed = _topicOptions.GetAllowedTopics(completedLabNums, allObservedTopics);
            return TopicWeaknessCalculator.CalculateWeakTopics(bestSubs, allowed, _weights, _logger);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to compute weak topics");
            return Array.Empty<TopicWeaknessDto>();
        }
    }

    // ── Lab deadline detail ─────────────────────────────────────────────────────

    private static TeacherStudentLabDeadlineDto BuildStudentLabDeadline(
        TeacherStudentInfo student,
        LaboratoryWork lab,
        bool codeEnabled,
        bool reportEnabled,
        IReadOnlyDictionary<(int StudentId, int LabId, LabComponentType Component), List<LabSubmission>> byStudentLabComponent,
        DateTimeOffset now)
    {
        var row = DeadlineCalculator.BuildStudentDeadlineRow(
            student, lab, codeEnabled, reportEnabled, byStudentLabComponent, now);

        // Pick best across components for the lab
        LabSubmission? best = null;
        foreach (var comp in new[] { LabComponentType.Code, LabComponentType.Report })
        {
            if (byStudentLabComponent.TryGetValue((student.StudentId, lab.Id, comp), out var subs))
            {
                var b = SubmissionAttemptRanker.PickBest(subs);
                if (b != null && (best == null || (b.CompletedAtUtc ?? b.CreatedAtUtc) > (best.CompletedAtUtc ?? best.CreatedAtUtc)))
                    best = b;
            }
        }

        return new TeacherStudentLabDeadlineDto(
            student.StudentId, student.FullName, lab.Id, lab.Number, lab.Title, lab.DeadlineUtc,
            row.SubmissionStatus, row.AttemptCount, row.LastSubmittedAtUtc,
            row.DelayDays, row.DelayWeeks,
            codeEnabled, reportEnabled, row.CodeStatus, row.ReportStatus,
            best?.Id);
    }
}
