using System.Text.Json;
using EducationAssistant.Application.Abstractions;
using EducationAssistant.Domain.Labs;
using MediatR;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EducationAssistant.Application.Analytics;

public sealed class GetMyAnalyticsQueryHandler : IRequestHandler<GetMyAnalyticsQuery, StudentAnalyticsResponse>
{
    private readonly ILabSubmissionRepository _submissions;
    private readonly ILaboratoryWorkRepository _labRepo;
    private readonly ILabComponentConfigRepository _componentConfigRepo;
    private readonly ILabAttemptAllowanceRepository _allowances;
    private readonly IUserRepository _users;
    private readonly ILogger<GetMyAnalyticsQueryHandler> _logger;
    private readonly LabTopicOptions _topicOptions;
    private readonly TopicWeaknessWeightsOptions _weights;

    public GetMyAnalyticsQueryHandler(
        ILabSubmissionRepository submissions,
        ILaboratoryWorkRepository labRepo,
        ILabComponentConfigRepository componentConfigRepo,
        ILabAttemptAllowanceRepository allowances,
        IUserRepository users,
        ILogger<GetMyAnalyticsQueryHandler> logger,
        IOptions<LabTopicOptions> topicOptions,
        IOptions<TopicWeaknessWeightsOptions> weights)
    {
        _submissions = submissions;
        _labRepo = labRepo;
        _componentConfigRepo = componentConfigRepo;
        _allowances = allowances;
        _users = users;
        _logger = logger;
        _topicOptions = topicOptions.Value;
        _weights = weights.Value;
    }

    public async Task<StudentAnalyticsResponse> Handle(GetMyAnalyticsQuery request, CancellationToken ct)
    {
        var users = await _users.GetByIdsAsync(new[] { request.StudentUserId }, ct);
        var user = users.FirstOrDefault();
        var streamId = user?.StreamId;

        var assignedLabs = streamId is null
            ? Array.Empty<LaboratoryWork>()
            : await _labRepo.GetAllActiveByStreamAsync(streamId.Value, ct);

        // All component submissions (any status) — needed for attempts/state.
        var allComponentSubs = await _submissions.GetAllComponentSubmissionsByStudentsAsync(
            new[] { request.StudentUserId }, ct);

        if (assignedLabs.Count == 0 && allComponentSubs.Count == 0)
            return EmptyResponse();

        var labIds = assignedLabs.Select(l => l.Id).ToList();
        var configs = labIds.Count > 0
            ? await _componentConfigRepo.GetByLabIdsAsync(labIds, ct)
            : new Dictionary<int, LabComponentConfig>();
        var allowanceMap = labIds.Count > 0
            ? await _allowances.GetExtraAttemptsByLabsAndStudentAsync(labIds, request.StudentUserId, ct)
            : new Dictionary<int, int>();

        // Group submissions by lab + component
        var subsByLabComponent = allComponentSubs
            .GroupBy(s => (LabId: s.LaboratoryWorkId, Component: s.Component))
            .ToDictionary(g => g.Key, g => g.OrderByDescending(s => s.CreatedAtUtc).ToList());

        // Build per-lab DTOs (start with assigned labs; include any extra labs the student submitted to)
        var allLabsToShow = new Dictionary<int, LaboratoryWork>();
        foreach (var lab in assignedLabs)
            allLabsToShow[lab.Id] = lab;
        foreach (var s in allComponentSubs)
        {
            if (s.LaboratoryWork != null && !allLabsToShow.ContainsKey(s.LaboratoryWorkId))
                allLabsToShow[s.LaboratoryWorkId] = s.LaboratoryWork;
        }

        var labDtos = allLabsToShow.Values
            .OrderBy(l => l.Number)
            .Select(lab => BuildLabDto(lab, subsByLabComponent, configs, allowanceMap))
            .ToList();

        var summary = BuildSummary(labDtos);
        var bestComponentSubs = ExtractBestComponentSubmissions(labDtos, subsByLabComponent);
        var insights = BuildInsights(bestComponentSubs);

        var weakTopics = ComputeWeakTopics(bestComponentSubs);
        var recommendations = TopicWeaknessCalculator.BuildRecommendations(weakTopics);

        return new StudentAnalyticsResponse(summary, labDtos, insights, weakTopics, recommendations);
    }

    // ── Per-lab DTO ─────────────────────────────────────────────────────────────

    private static StudentLabAnalyticsDto BuildLabDto(
        LaboratoryWork lab,
        IReadOnlyDictionary<(int LabId, LabComponentType Component), List<LabSubmission>> subsByLabComponent,
        IReadOnlyDictionary<int, LabComponentConfig> configs,
        IReadOnlyDictionary<int, int> allowanceMap)
    {
        configs.TryGetValue(lab.Id, out var cfg);
        var codeEnabled = cfg?.CodeEnabled ?? true;
        var reportEnabled = cfg?.ReportEnabled ?? true;

        var extra = allowanceMap.TryGetValue(lab.Id, out var e) ? e : 0;
        var attemptsAllowed = lab.DefaultMaxAttempts + extra;

        var components = new List<StudentComponentAnalyticsDto>(2);
        components.Add(BuildComponentDto(LabComponentType.Code, codeEnabled, lab.Id, attemptsAllowed, subsByLabComponent));
        components.Add(BuildComponentDto(LabComponentType.Report, reportEnabled, lab.Id, attemptsAllowed, subsByLabComponent));

        var status = ComputeLabCompletionStatus(components);

        return new StudentLabAnalyticsDto(
            lab.Id, lab.Number, lab.Title, lab.DeadlineUtc, status, components);
    }

    private static StudentComponentAnalyticsDto BuildComponentDto(
        LabComponentType component,
        bool enabled,
        int labId,
        int attemptsAllowed,
        IReadOnlyDictionary<(int LabId, LabComponentType Component), List<LabSubmission>> subsByLabComponent)
    {
        subsByLabComponent.TryGetValue((labId, component), out var subs);
        subs ??= new List<LabSubmission>();

        var attemptsUsed = subs.Count;
        var remaining = Math.Max(0, attemptsAllowed - attemptsUsed);
        var latest = subs.FirstOrDefault();
        var best = SubmissionAttemptRanker.PickBest(subs);
        var bestResult = best?.Result;

        var state = SubmissionState(latest);
        var lastSubmittedAt = latest?.CompletedAtUtc ?? latest?.CreatedAtUtc;

        var issues = bestResult is null
            ? new AnalyticsIssuesDto(0, 0, 0, 0)
            : new AnalyticsIssuesDto(
                bestResult.IssuesHigh ?? 0,
                bestResult.IssuesMedium ?? 0,
                bestResult.IssuesLow ?? 0,
                bestResult.IssuesTotal ?? 0);

        var criteria = bestResult is null
            ? new AnalyticsCriteriaDto(0, 0, 0, 0)
            : new AnalyticsCriteriaDto(
                bestResult.CriteriaMet ?? 0,
                bestResult.CriteriaPartial ?? 0,
                bestResult.CriteriaMissing ?? 0,
                bestResult.CriteriaUnknown ?? 0);

        return new StudentComponentAnalyticsDto(
            component.ToString(),
            enabled,
            state,
            attemptsUsed,
            attemptsAllowed,
            remaining,
            best?.Id,
            latest?.Id,
            lastSubmittedAt,
            bestResult?.ReviewStatus,
            issues,
            criteria,
            bestResult?.RecommendationsTotal ?? 0);
    }

    private static string SubmissionState(LabSubmission? latest)
    {
        if (latest is null) return "not_started";
        return latest.Status switch
        {
            LabSubmissionStatus.Processing => "processing",
            LabSubmissionStatus.Failed => "failed",
            LabSubmissionStatus.Completed => "completed",
            _ => "not_started",
        };
    }

    private static string ComputeLabCompletionStatus(IReadOnlyList<StudentComponentAnalyticsDto> components)
    {
        var enabled = components.Where(c => c.Enabled).ToList();
        if (enabled.Count == 0) return "not_started";

        var enabledCompleted = enabled.Where(c => c.SubmissionState == "completed").ToList();
        var anyTouched = enabled.Any(c => c.SubmissionState != "not_started");

        if (enabledCompleted.Count < enabled.Count)
            return anyTouched ? "in_progress" : "not_started";

        // All enabled components have a completed submission.
        if (enabledCompleted.Any(c => c.ReviewStatus == "critical")) return "critical";
        if (enabledCompleted.Any(c => c.ReviewStatus == "needs_attention")) return "needs_attention";
        return "completed";
    }

    // ── Summary ─────────────────────────────────────────────────────────────────

    private static StudentAnalyticsSummaryDto BuildSummary(IReadOnlyList<StudentLabAnalyticsDto> labs)
    {
        var assignedLabs = labs.Count;
        var labsStarted = labs.Count(l => l.LabCompletionStatus != "not_started");
        var labsCompleted = labs.Count(l =>
            l.LabCompletionStatus is "completed" or "needs_attention" or "critical");

        var enabledComponents = labs.SelectMany(l => l.Components.Where(c => c.Enabled)).ToList();
        var componentsCompleted = enabledComponents.Count(c => c.SubmissionState == "completed");
        var componentsCritical = enabledComponents.Count(c => c.ReviewStatus == "critical");
        var componentsNeedsAttention = enabledComponents.Count(c => c.ReviewStatus == "needs_attention");

        var totalHigh = enabledComponents.Sum(c => c.Issues.High);
        var totalMissing = enabledComponents.Sum(c => c.Criteria.Missing);
        var totalRecs = enabledComponents.Sum(c => c.RecommendationsTotal);

        var trend = ComputeStudentTrend(labs);

        return new StudentAnalyticsSummaryDto(
            assignedLabs, labsStarted, labsCompleted,
            componentsCompleted, componentsCritical, componentsNeedsAttention,
            totalHigh, totalMissing, totalRecs, trend);
    }

    private static string ComputeStudentTrend(IReadOnlyList<StudentLabAnalyticsDto> labs)
    {
        var completedComponents = labs
            .Where(l => l.LabCompletionStatus is "completed" or "needs_attention" or "critical")
            .OrderBy(l => l.LabNumber)
            .SelectMany(l => l.Components.Where(c => c.Enabled && c.ReviewStatus != null))
            .ToList();

        if (completedComponents.Count < 2) return "not_enough_data";

        var half = completedComponents.Count / 2;
        var first = completedComponents.Take(Math.Max(1, half)).ToList();
        var last = completedComponents.TakeLast(Math.Max(1, half)).ToList();

        double avg(IEnumerable<StudentComponentAnalyticsDto> xs, Func<StudentComponentAnalyticsDto, int> f)
            => xs.Average(f);

        var firstHigh = avg(first, c => c.Issues.High);
        var lastHigh = avg(last, c => c.Issues.High);
        var firstMissing = avg(first, c => c.Criteria.Missing);
        var lastMissing = avg(last, c => c.Criteria.Missing);

        var hasCriticalRecent = last.Any(c => c.ReviewStatus == "critical");
        if (hasCriticalRecent && !first.Any(c => c.ReviewStatus == "critical")) return "worsening";

        var deltaHigh = lastHigh - firstHigh;
        var deltaMissing = lastMissing - firstMissing;

        if (deltaHigh <= -0.5 || deltaMissing <= -0.5) return "improving";
        if (deltaHigh >= 0.5 || deltaMissing >= 0.5) return "worsening";
        return "stable";
    }

    // ── Insights ────────────────────────────────────────────────────────────────

    private static IReadOnlyList<LabSubmission> ExtractBestComponentSubmissions(
        IReadOnlyList<StudentLabAnalyticsDto> labDtos,
        IReadOnlyDictionary<(int LabId, LabComponentType Component), List<LabSubmission>> subsByLabComponent)
    {
        var result = new List<LabSubmission>();
        foreach (var lab in labDtos)
        {
            foreach (var comp in lab.Components.Where(c => c.Enabled && c.BestSubmissionId.HasValue))
            {
                var key = (lab.LabId, Enum.Parse<LabComponentType>(comp.Component));
                if (subsByLabComponent.TryGetValue(key, out var subs))
                {
                    var best = subs.FirstOrDefault(s => s.Id == comp.BestSubmissionId);
                    if (best?.Result != null) result.Add(best);
                }
            }
        }
        return result;
    }

    private StudentAnalyticsInsightsDto BuildInsights(IReadOnlyList<LabSubmission> bestSubs)
    {
        var priorityActions = new List<StudentPriorityActionDto>();
        var problemCriteria = new List<StudentCriterionIssueDto>();

        foreach (var s in bestSubs)
        {
            if (s.Result?.ResultJson is not { Length: > 0 } raw || s.LaboratoryWork is null)
                continue;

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
                _logger.LogWarning(ex, "Failed to parse student insights for submission {Id}", s.Id);
            }
        }

        return new StudentAnalyticsInsightsDto(
            priorityActions.Take(10).ToList(),
            problemCriteria.Take(15).ToList());
    }

    private static void CollectPriorityActions(
        JsonElement root, int labNumber, string labTitle, string component, List<StudentPriorityActionDto> output)
    {
        if (!root.TryGetProperty("student_view", out var sv)) return;
        if (!sv.TryGetProperty("priority_actions", out var actions) || actions.ValueKind != JsonValueKind.Array)
            return;

        foreach (var item in actions.EnumerateArray())
        {
            string? text = null;
            if (item.ValueKind == JsonValueKind.String)
                text = item.GetString();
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
        if (!review.TryGetProperty("criterion_results", out var arr) || arr.ValueKind != JsonValueKind.Array)
            return;

        foreach (var item in arr.EnumerateArray())
        {
            var status = item.TryGetProperty("status", out var st) ? st.GetString() : null;
            if (status is null or "met" or "not_applicable") continue;

            var criterionId = item.TryGetProperty("criterion_id", out var cid) ? cid.GetString() ?? "" : "";
            var title = item.TryGetProperty("title", out var t) ? t.GetString() ?? "" : "";
            var required = item.TryGetProperty("required", out var r) && r.ValueKind == JsonValueKind.True;
            var notes = item.TryGetProperty("notes", out var n) ? n.GetString() : null;

            output.Add(new StudentCriterionIssueDto(
                labNumber, labTitle, component, criterionId, title, status!, required, notes));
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
                .SelectMany(s => TopicWeaknessCalculator.ParseTopicIssues(
                    s.Result!.ResultJson, s.Id, _logger)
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

    // ── Empty response ─────────────────────────────────────────────────────────

    private static StudentAnalyticsResponse EmptyResponse() => new(
        new StudentAnalyticsSummaryDto(0, 0, 0, 0, 0, 0, 0, 0, 0, "not_enough_data"),
        Array.Empty<StudentLabAnalyticsDto>(),
        new StudentAnalyticsInsightsDto(
            Array.Empty<StudentPriorityActionDto>(),
            Array.Empty<StudentCriterionIssueDto>()),
        Array.Empty<TopicWeaknessDto>(),
        Array.Empty<TopicRecommendationDto>());
}
