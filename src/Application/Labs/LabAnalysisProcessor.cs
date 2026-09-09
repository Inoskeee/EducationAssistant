using System.Text.Json;
using EducationAssistant.Application.Abstractions;
using EducationAssistant.Application.Labs.Pipeline;
using EducationAssistant.Domain.Labs;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EducationAssistant.Application.Labs;

public sealed class LabAnalysisProcessor : ILabAnalysisProcessor
{
    private readonly ILabAnalysisPipeline _pipeline;
    private readonly ILabSubmissionRepository _submissions;
    private readonly ILabSubmissionFileRepository _files;
    private readonly ILabSubmissionSuspiciousFragmentRepository _fragmentRepository;
    private readonly IUnitOfWork _uow;
    private readonly AiSuspicionDetectionOptions _suspicionOptions;
    private readonly ILogger<LabAnalysisProcessor> _logger;

    public LabAnalysisProcessor(
        ILabAnalysisPipeline pipeline,
        ILabSubmissionRepository submissions,
        ILabSubmissionFileRepository files,
        ILabSubmissionSuspiciousFragmentRepository fragmentRepository,
        IUnitOfWork uow,
        IOptions<AiSuspicionDetectionOptions> suspicionOptions,
        ILogger<LabAnalysisProcessor> logger)
    {
        _pipeline = pipeline;
        _submissions = submissions;
        _files = files;
        _fragmentRepository = fragmentRepository;
        _uow = uow;
        _suspicionOptions = suspicionOptions.Value;
        _logger = logger;
    }

    public async Task ProcessAsync(int submissionId, CancellationToken ct = default)
    {
        var submission = await _submissions.GetByIdWithResultAsync(submissionId, ct);
        if (submission is null)
        {
            _logger.LogWarning("LabAnalysisProcessor: submission {Id} not found", submissionId);
            return;
        }

        if (submission.Status is LabSubmissionStatus.Completed or LabSubmissionStatus.Failed)
        {
            _logger.LogInformation(
                "LabAnalysisProcessor: submission {Id} already finished with {Status}, skipping",
                submissionId, submission.Status);
            return;
        }

        var file = await _files.GetBySubmissionIdAsync(submissionId, ct);
        if (file is null)
        {
            _logger.LogError("LabAnalysisProcessor: file content for submission {Id} not found", submissionId);
            submission.Fail("file_content_not_found");
            await _uow.SaveChangesAsync(ct);
            return;
        }

        LabAnalysisPipelineResult pipelineResult;
        try
        {
            pipelineResult = await _pipeline.AnalyzeAsync(
                new LabAnalysisPipelineRequest(
                    submission.Id,
                    submission.LaboratoryWorkId,
                    submission.Component,
                    submission.ContentType ?? string.Empty,
                    file.Content),
                ct);
        }
        catch (Pipeline.LabAnalysisStageFailedException ex)
        {
            _logger.LogWarning(ex, "LabAnalysisProcessor: stage {Stage} failed for submission {Id}",
                ex.StageName, submissionId);
            submission.Fail($"stage_failed:{ex.StageName}");
            await _uow.SaveChangesAsync(ct);
            return;
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "LabAnalysisProcessor: parse error for submission {Id}", submissionId);
            submission.Fail("parse_error");
            await _uow.SaveChangesAsync(ct);
            return;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "LabAnalysisProcessor: unexpected error for submission {Id}", submissionId);
            submission.Fail("unexpected_error");
            await _uow.SaveChangesAsync(ct);
            return;
        }

        var result = LabSubmissionResult.Create(
            submission.Id,
            FinalResultBuilder.SchemaVersion,
            "ru",
            pipelineResult.DocumentTitle,
            pipelineResult.AnalyzedAtUtc,
            pipelineResult.FinalJson,
            pipelineResult.Metrics.IssuesTotal,
            pipelineResult.Metrics.IssuesHigh,
            pipelineResult.Metrics.IssuesMedium,
            pipelineResult.Metrics.IssuesLow,
            pipelineResult.Metrics.RecommendationsTotal,
            pipelineResult.Metrics.CriteriaMet,
            pipelineResult.Metrics.CriteriaPartial,
            pipelineResult.Metrics.CriteriaMissing,
            pipelineResult.Metrics.CriteriaUnknown,
            pipelineResult.Metrics.ReviewStatus);

        _submissions.AddResult(result);
        submission.Complete(DateTimeOffset.UtcNow);

        if (_suspicionOptions.Enabled)
        {
            var reason = SaveSuspiciousFragments(submission.Id, pipelineResult, result);
            result.SetSuspiciousDetectionReason(reason);
        }
        else
        {
            result.SetSuspiciousDetectionReason(SuspiciousFragmentReasonCodes.DetectionDisabled);
        }

        await _uow.SaveChangesAsync(ct);
        _logger.LogInformation(
            "LabAnalysisProcessor: submission {Id} completed (cacheHit={Cache} stages=[{Stages}])",
            submissionId, pipelineResult.FinalCacheHit,
            string.Join(",", pipelineResult.Stages.Select(s => $"{s.Name}:{s.CacheStatus}")));
    }

    private string SaveSuspiciousFragments(
        int submissionId,
        LabAnalysisPipelineResult pipelineResult,
        LabSubmissionResult result)
    {
        var fragments = pipelineResult.SuspiciousFragments;
        if (fragments.Count == 0) return SuspiciousFragmentReasonCodes.OkEmptyModelOutput;

        var aboveThreshold = fragments
            .Where(f => (double)SuspiciousFragmentParser.LevelToNumeric(f.ConfidenceLevel) >= _suspicionOptions.ConfidenceThreshold)
            .OrderByDescending(f => SuspiciousFragmentParser.LevelToNumeric(f.ConfidenceLevel))
            .ThenBy(f => f.File ?? string.Empty, StringComparer.Ordinal)
            .ThenBy(f => f.LineStart ?? 0)
            .Take(_suspicionOptions.MaxFragmentsPerSubmission)
            .ToList();

        if (aboveThreshold.Count == 0) return SuspiciousFragmentReasonCodes.EmptyAfterThreshold;

        var entities = aboveThreshold.Select(f => LabSubmissionSuspiciousFragment.Create(
            submissionId,
            f.Type,
            f.Category,
            f.ConfidenceLevel,
            SuspiciousFragmentParser.LevelToNumeric(f.ConfidenceLevel),
            f.Signals.Count > 0 ? JsonSerializer.Serialize(f.Signals) : null,
            f.Reason,
            f.Excerpt,
            f.File,
            f.Function,
            f.LineStart,
            f.LineEnd,
            f.Section,
            f.Page,
            f.TeacherQuestions.Count > 0 ? JsonSerializer.Serialize(f.TeacherQuestions) : null,
            detectorModel: pipelineResult.Models.Suspicion,
            detectorSchemaVersion: FinalResultBuilder.SchemaVersion));

        _fragmentRepository.AddRange(entities);
        return SuspiciousFragmentReasonCodes.OkWithFragments;
    }
}
