using EducationAssistant.Application.Abstractions;
using EducationAssistant.Domain.Labs;
using MediatR;
using Microsoft.Extensions.Logging;

namespace EducationAssistant.Application.Labs;

public sealed class UpdateLaboratoryWorkCommandHandler
    : IRequestHandler<UpdateLaboratoryWorkCommand, UpdateLaboratoryWorkResult>
{
    private readonly ILaboratoryWorkRepository _labRepo;
    private readonly IStreamRepository _streamRepo;
    private readonly ILabEvaluationProfileRepository _profileRepo;
    private readonly ILabComponentConfigRepository _componentConfigRepo;
    private readonly ILabRubricJobScheduler _rubricScheduler;
    private readonly IUnitOfWork _uow;
    private readonly ILogger<UpdateLaboratoryWorkCommandHandler> _logger;

    public UpdateLaboratoryWorkCommandHandler(
        ILaboratoryWorkRepository labRepo,
        IStreamRepository streamRepo,
        ILabEvaluationProfileRepository profileRepo,
        ILabComponentConfigRepository componentConfigRepo,
        ILabRubricJobScheduler rubricScheduler,
        IUnitOfWork uow,
        ILogger<UpdateLaboratoryWorkCommandHandler> logger)
    {
        _labRepo = labRepo;
        _streamRepo = streamRepo;
        _profileRepo = profileRepo;
        _componentConfigRepo = componentConfigRepo;
        _rubricScheduler = rubricScheduler;
        _uow = uow;
        _logger = logger;
    }

    public async Task<UpdateLaboratoryWorkResult> Handle(
        UpdateLaboratoryWorkCommand request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Title))
            return new UpdateLaboratoryWorkResult(false, "title_required");

        if (request.DefaultMaxAttempts <= 0)
            return new UpdateLaboratoryWorkResult(false, "invalid_max_attempts");

        if (request.AssignmentFileContent is { Length: > 10 * 1024 * 1024 })
            return new UpdateLaboratoryWorkResult(false, "assignment_file_too_large");

        if (!request.CodeEnabled && !request.ReportEnabled)
            return new UpdateLaboratoryWorkResult(false, "component_config_invalid");

        var lab = await _labRepo.GetByIdWithDetailsAsync(request.LabId, ct);
        if (lab is null)
            return new UpdateLaboratoryWorkResult(false, "not_found");

        var stream = await _streamRepo.GetByIdAsync(request.StreamId, ct);
        if (stream is null)
            return new UpdateLaboratoryWorkResult(false, "stream_not_found");

        lab.Update(request.Title, request.DescriptionHtml, request.DeadlineUtc, request.DefaultMaxAttempts);

        var currentStreamId = lab.StreamAssignments.FirstOrDefault()?.StreamId;
        if (currentStreamId != request.StreamId)
        {
            _labRepo.RemoveStreamAssignments(lab.StreamAssignments);
            _labRepo.AddStreamAssignment(LaboratoryWorkStreamAssignment.Create(lab.Id, request.StreamId));
        }

        if (request.AssignmentFileContent is not null)
        {
            if (lab.AssignmentFile is not null)
            {
                lab.AssignmentFile.Replace(
                    request.AssignmentFileName!,
                    request.AssignmentFileContentType!,
                    request.AssignmentFileSizeBytes!.Value,
                    request.AssignmentFileContent);
            }
            else
            {
                _labRepo.AddAssignmentFile(LaboratoryWorkAssignmentFile.Create(
                    lab.Id,
                    request.AssignmentFileName!,
                    request.AssignmentFileContentType!,
                    request.AssignmentFileSizeBytes!.Value,
                    request.AssignmentFileContent));
            }
        }

        var teacherPrompt = TrimPrompt(request.EvaluationPrompt);
        var fileHash = lab.AssignmentFile?.ContentHash;
        var fingerprint = FingerprintHelper.Compute(request.Title, request.DescriptionHtml, teacherPrompt, fileHash);

        var profile = await _profileRepo.GetByLabIdAsync(request.LabId, ct);
        bool shouldCompile;
        if (profile is null)
        {
            profile = LaboratoryWorkEvaluationProfile.Create(request.LabId, teacherPrompt, fingerprint);
            _profileRepo.Add(profile);
            shouldCompile = true;
        }
        else
        {
            shouldCompile = profile.UpdateAndCheckChanged(teacherPrompt, fingerprint);
        }

        // Upsert component config
        var componentConfig = await _componentConfigRepo.GetByLabIdAsync(request.LabId, ct);
        if (componentConfig is null)
        {
            _componentConfigRepo.Add(LabComponentConfig.Create(request.LabId, request.CodeEnabled, request.ReportEnabled));
        }
        else
        {
            componentConfig.Update(request.CodeEnabled, request.ReportEnabled);
        }

        await _uow.SaveChangesAsync(ct);

        if (shouldCompile)
        {
            _rubricScheduler.Enqueue(request.LabId);
            _logger.LogInformation("Laboratory work {LabId} content changed, rubric compile enqueued", request.LabId);
        }

        _logger.LogInformation(
            "Laboratory work {LabId} (#{Number}) updated (code={Code} report={Report})",
            lab.Id, lab.Number, request.CodeEnabled, request.ReportEnabled);

        return new UpdateLaboratoryWorkResult(true, null);
    }

    private static string? TrimPrompt(string? prompt)
    {
        if (string.IsNullOrWhiteSpace(prompt)) return null;
        var trimmed = prompt.Trim();
        return trimmed.Length > LabAnalysisLimits.MaxEvaluationPromptChars
            ? trimmed[..LabAnalysisLimits.MaxEvaluationPromptChars]
            : trimmed;
    }
}
