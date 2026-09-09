using System.Text.Json;
using EducationAssistant.Application.Abstractions;
using EducationAssistant.Application.Labs.Rubric;
using EducationAssistant.Domain.Labs;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EducationAssistant.Application.Labs.Pipeline;

public sealed class LabAnalysisPipeline : ILabAnalysisPipeline
{
    private readonly IArtifactPreprocessor _preprocessor;
    private readonly ICodeReviewAgent _codeReviewer;
    private readonly IReportReviewAgent _reportReviewer;
    private readonly ISuspicionAgent _suspicionAgent;
    private readonly IStudentRecommendationAgent _recommendationAgent;
    private readonly ILaboratoryWorkRepository _labRepo;
    private readonly ILabEvaluationProfileRepository _profileRepo;
    private readonly ILabAnalysisFinalCacheRepository _finalCache;
    private readonly ILabAnalysisStageCacheRepository _stageCache;
    private readonly LabAnalysisPipelineOptions _options;
    private readonly AiSuspicionDetectionOptions _suspicionOptions;
    private readonly ILogger<LabAnalysisPipeline> _logger;

    public LabAnalysisPipeline(
        IArtifactPreprocessor preprocessor,
        ICodeReviewAgent codeReviewer,
        IReportReviewAgent reportReviewer,
        ISuspicionAgent suspicionAgent,
        IStudentRecommendationAgent recommendationAgent,
        ILaboratoryWorkRepository labRepo,
        ILabEvaluationProfileRepository profileRepo,
        ILabAnalysisFinalCacheRepository finalCache,
        ILabAnalysisStageCacheRepository stageCache,
        IOptions<LabAnalysisPipelineOptions> options,
        IOptions<AiSuspicionDetectionOptions> suspicionOptions,
        ILogger<LabAnalysisPipeline> logger)
    {
        _preprocessor = preprocessor;
        _codeReviewer = codeReviewer;
        _reportReviewer = reportReviewer;
        _suspicionAgent = suspicionAgent;
        _recommendationAgent = recommendationAgent;
        _labRepo = labRepo;
        _profileRepo = profileRepo;
        _finalCache = finalCache;
        _stageCache = stageCache;
        _options = options.Value;
        _suspicionOptions = suspicionOptions.Value;
        _logger = logger;
    }

    public async Task<LabAnalysisPipelineResult> AnalyzeAsync(LabAnalysisPipelineRequest request, CancellationToken ct)
    {
        // 1. Preprocess artifact (deterministic).
        var artifact = _preprocessor.Preprocess(request.FileBytes, request.MediaType, request.Component);

        // 2. Build runtime context.
        var lab = await _labRepo.GetByIdAsync(request.LabId, ct);
        var profile = await _profileRepo.GetByLabIdAsync(request.LabId, ct);
        var storedRubricJson = profile?.CompileStatus == RubricCompileStatus.Ready ? profile.CompiledRubricJson : null;
        var effectiveRubricJson = LabRubricRuntimeFilter.FilterEnabledCriteria(storedRubricJson, _logger);
        var teacherPrompt = profile?.TeacherPrompt;
        // Manual edits update RubricContentHash; SourceFingerprint only reflects raw lab inputs.
        // Falling back to fingerprint preserves cache identity for AI-only rubrics on which the hash hasn't been backfilled.
        var rubricIdentity = profile?.RubricContentHash
                             ?? profile?.SourceFingerprint
                             ?? "no_rubric";
        var teacherPromptHash = PipelineCacheKey.HashStringNullable(teacherPrompt);
        var componentLabel = ComponentLabel(request.Component);
        var models = new PipelineModels(
            _codeReviewer.Model,
            _reportReviewer.Model,
            _suspicionAgent.Model,
            _recommendationAgent.Model);
        var modelsComposite = models.Composite;

        var context = new LabRuntimeContext(
            lab?.Number ?? 0,
            lab?.Title ?? string.Empty,
            request.Component,
            effectiveRubricJson,
            teacherPrompt,
            lab?.Description);

        // 3. Final cache check. Composite model fingerprint ensures any per-agent model swap
        // invalidates the final cache (otherwise changing only one agent's model would still
        // serve a stale composite result).
        var finalKey = PipelineCacheKey.ForFinal(
            request.LabId, componentLabel, artifact.NormalizedArtifactHash,
            rubricIdentity, teacherPromptHash,
            FinalResultBuilder.PromptVersion, modelsComposite, _options.Profile);

        if (_options.FinalCacheEnabled)
        {
            var cached = await _finalCache.GetByKeyAsync(finalKey, ct);
            if (cached is not null)
            {
                _logger.LogInformation(
                    "LabAnalysisPipeline: final cache HIT for submission {SubmissionId} key={Key}",
                    request.LabSubmissionId, finalKey);
                var fragments = ExtractFragmentsFromJson(cached.ResultJson);
                var stages = new List<PipelineStageReport>
                {
                    new("final_cache", "hit", FinalResultBuilder.PromptVersion),
                };
                var metrics = new LabReviewDerivedMetrics(
                    cached.IssuesTotal, cached.IssuesHigh, cached.IssuesMedium, cached.IssuesLow,
                    cached.RecommendationsTotal,
                    cached.CriteriaMet, cached.CriteriaPartial, cached.CriteriaMissing, cached.CriteriaUnknown,
                    cached.ReviewStatus);
                return new LabAnalysisPipelineResult(
                    cached.ResultJson, metrics, cached.DocumentTitle, cached.AnalyzedAtUtc,
                    fragments, models, FinalCacheHit: true, stages);
            }
        }

        // 4. Run review stages with stage cache.
        var stageReports = new List<PipelineStageReport>();
        ReviewAgentOutput? codeReview = null;
        ReviewAgentOutput? reportReview = null;

        if (request.Component == LabComponentType.Code)
        {
            codeReview = await RunStageAsync<ReviewAgentOutput>(
                stageName: "code_reviewer",
                request, artifact, componentLabel, models.CodeReviewer,
                _codeReviewer.PromptVersion,
                inputHashSource: BuildReviewerInputHash("code", artifact, rubricIdentity, teacherPromptHash),
                run: () => _codeReviewer.ReviewAsync(new ReviewAgentInput(context, artifact), ct),
                stageReports: stageReports,
                ct);
        }
        if (request.Component == LabComponentType.Report)
        {
            reportReview = await RunStageAsync<ReviewAgentOutput>(
                stageName: "report_reviewer",
                request, artifact, componentLabel, models.ReportReviewer,
                _reportReviewer.PromptVersion,
                inputHashSource: BuildReviewerInputHash("report", artifact, rubricIdentity, teacherPromptHash),
                run: () => _reportReviewer.ReviewAsync(new ReviewAgentInput(context, artifact), ct),
                stageReports: stageReports,
                ct);
        }

        // 5. Optional suspicion detector.
        SuspicionAgentOutput? suspicion = null;
        if (_suspicionOptions.Enabled)
        {
            suspicion = await RunStageAsync<SuspicionAgentOutput>(
                stageName: "suspicion_detector",
                request, artifact, componentLabel, models.Suspicion,
                _suspicionAgent.PromptVersion,
                inputHashSource: BuildReviewerInputHash($"suspicion-{_suspicionOptions.TeacherHintsMode}", artifact, "0", "0"),
                run: () => _suspicionAgent.DetectAsync(new SuspicionAgentInput(context, artifact, _suspicionOptions.TeacherHintsMode), ct),
                stageReports: stageReports,
                ct);
        }
        else
        {
            stageReports.Add(new PipelineStageReport("suspicion_detector", "skipped", _suspicionAgent.PromptVersion));
        }

        // 6. Deterministic aggregation.
        var aggregated = DeterministicAggregator.Aggregate(codeReview, reportReview, _options);

        // 7. Recommendation writer (compact facts only).
        var recommendationInput = new StudentRecommendationInput(
            context,
            request.Component,
            aggregated.CompactIssues,
            aggregated.CompactCriteria,
            StudentSummaryHint: BuildSummaryHint(aggregated));

        var recommendation = await RunStageAsync<StudentRecommendationOutput>(
            stageName: "recommendation_writer",
            request, artifact, componentLabel, models.Recommendation,
            _recommendationAgent.PromptVersion,
            inputHashSource: BuildRecommendationInputHash(recommendationInput),
            run: () => _recommendationAgent.WriteAsync(recommendationInput, ct),
            stageReports: stageReports,
            ct);

        // 8. Build final v3.0 JSON.
        var (json, metricsFinal, documentTitle, analyzedAt) = FinalResultBuilder.Build(
            context, artifact, aggregated, recommendation, suspicion, stageReports, models);

        // 9. Persist final cache. Use the composite model fingerprint here so cache lookups
        // by model field stay consistent with the final cache key.
        if (_options.FinalCacheEnabled)
        {
            var entry = LabAnalysisFinalCache.Create(
                finalKey, request.LabId, componentLabel, artifact.NormalizedArtifactHash,
                FinalResultBuilder.PromptVersion, modelsComposite, _options.Profile,
                json, metricsFinal.ReviewStatus,
                metricsFinal.IssuesTotal, metricsFinal.IssuesHigh, metricsFinal.IssuesMedium, metricsFinal.IssuesLow,
                metricsFinal.RecommendationsTotal,
                metricsFinal.CriteriaMet, metricsFinal.CriteriaPartial, metricsFinal.CriteriaMissing, metricsFinal.CriteriaUnknown,
                documentTitle, analyzedAt);
            await _finalCache.AddAsync(entry, ct);
        }

        return new LabAnalysisPipelineResult(
            json, metricsFinal, documentTitle, analyzedAt,
            suspicion?.Fragments ?? Array.Empty<SuspicionFragmentDto>(),
            models, FinalCacheHit: false, stageReports);
    }

    private async Task<TOutput> RunStageAsync<TOutput>(
        string stageName,
        LabAnalysisPipelineRequest request,
        Artifact artifact,
        string componentLabel,
        string model,
        string promptVersion,
        string inputHashSource,
        Func<Task<TOutput>> run,
        List<PipelineStageReport> stageReports,
        CancellationToken ct)
        where TOutput : class
    {
        var inputHash = ArtifactPreprocessor.ComputeSha256Hex(inputHashSource);
        var stageKey = PipelineCacheKey.ForStage(
            stageName, request.LabId, componentLabel, artifact.NormalizedArtifactHash,
            inputHash, promptVersion, model, _options.Profile);

        if (_options.StageCacheEnabled)
        {
            var cached = await _stageCache.GetByKeyAsync(stageKey, ct);
            if (cached is not null)
            {
                _logger.LogInformation("Stage {Stage}: cache HIT key={Key}", stageName, stageKey);
                stageReports.Add(new PipelineStageReport(stageName, "hit", promptVersion));
                var fromCache = JsonSerializer.Deserialize<TOutput>(cached.ResultJson);
                if (fromCache is not null) return fromCache;
            }
        }

        var output = await run();
        stageReports.Add(new PipelineStageReport(stageName, "miss", promptVersion));

        if (_options.StageCacheEnabled)
        {
            var serialized = JsonSerializer.Serialize(output);
            var entry = LabAnalysisStageCache.Create(
                stageKey, stageName, request.LabId, componentLabel,
                artifact.NormalizedArtifactHash, promptVersion, model, inputHash, serialized);
            await _stageCache.AddAsync(entry, ct);
        }
        return output;
    }

    private static string BuildReviewerInputHash(string tag, Artifact artifact, string rubricIdentity, string teacherPromptHash)
        => string.Join('|', tag, artifact.NormalizedArtifactHash, rubricIdentity, teacherPromptHash);

    private static string BuildRecommendationInputHash(StudentRecommendationInput input)
    {
        return string.Join('|',
            input.Context.LabNumber.ToString(),
            input.Component.ToString(),
            string.Join(",", input.Issues.Select(i => i.IssueId + ":" + i.Severity + ":" + i.TopicKey)),
            string.Join(",", input.Criteria.Select(c => c.CriterionId + ":" + c.Status)));
    }

    private static string ComponentLabel(LabComponentType component)
        => component == LabComponentType.Code ? "code" : "report";

    private static string BuildSummaryHint(AggregatedReview aggregated)
    {
        var parts = new List<string>();
        if (aggregated.Metrics.IssuesHigh > 0) parts.Add($"high={aggregated.Metrics.IssuesHigh}");
        if (aggregated.Metrics.IssuesMedium > 0) parts.Add($"medium={aggregated.Metrics.IssuesMedium}");
        if (aggregated.Metrics.IssuesLow > 0) parts.Add($"low={aggregated.Metrics.IssuesLow}");
        if (aggregated.Metrics.CriteriaMissing > 0) parts.Add($"missing={aggregated.Metrics.CriteriaMissing}");
        if (parts.Count == 0) parts.Add("замечаний нет");
        return "Распределение проблем: " + string.Join(", ", parts) + $". Статус: {aggregated.Metrics.ReviewStatus}.";
    }

    private static IReadOnlyList<SuspicionFragmentDto> ExtractFragmentsFromJson(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("teacher_view", out var tv)) return Array.Empty<SuspicionFragmentDto>();
            if (!tv.TryGetProperty("suspicious_fragments", out var arr) || arr.ValueKind != JsonValueKind.Array)
                return Array.Empty<SuspicionFragmentDto>();

            var list = new List<SuspicionFragmentDto>();
            foreach (var f in arr.EnumerateArray())
            {
                var location = f.TryGetProperty("location", out var loc) ? loc : default;
                list.Add(new SuspicionFragmentDto(
                    GetString(f, "type") ?? "code",
                    GetString(f, "category") ?? "consistency",
                    GetString(f, "confidence_level") ?? "low",
                    GetStringArray(f, "signals"),
                    GetString(f, "reason") ?? string.Empty,
                    GetString(f, "excerpt") ?? string.Empty,
                    GetString(location, "file"),
                    GetString(location, "function"),
                    GetInt(location, "line_start"),
                    GetInt(location, "line_end"),
                    GetString(location, "section"),
                    GetInt(location, "page"),
                    GetStringArray(f, "teacher_questions")));
            }
            return list;
        }
        catch
        {
            return Array.Empty<SuspicionFragmentDto>();
        }
    }

    private static string? GetString(JsonElement el, string key)
        => el.ValueKind == JsonValueKind.Object && el.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String
            ? v.GetString() : null;

    private static int? GetInt(JsonElement el, string key)
        => el.ValueKind == JsonValueKind.Object && el.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var i)
            ? i : null;

    private static IReadOnlyList<string> GetStringArray(JsonElement el, string key)
    {
        if (el.ValueKind != JsonValueKind.Object) return Array.Empty<string>();
        if (!el.TryGetProperty(key, out var arr) || arr.ValueKind != JsonValueKind.Array) return Array.Empty<string>();
        var list = new List<string>();
        foreach (var item in arr.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.String && item.GetString() is { } s) list.Add(s);
        }
        return list;
    }
}
