using EducationAssistant.Application.Abstractions;
using EducationAssistant.Domain.Labs;
using MediatR;
using Microsoft.Extensions.Logging;

namespace EducationAssistant.Application.Labs;

public sealed class CreateLaboratoryWorkCommandHandler
    : IRequestHandler<CreateLaboratoryWorkCommand, CreateLaboratoryWorkResult>
{
    private readonly ILaboratoryWorkRepository _labRepo;
    private readonly IStreamRepository _streamRepo;
    private readonly ILabEvaluationProfileRepository _profileRepo;
    private readonly ILabComponentConfigRepository _componentConfigRepo;
    private readonly ILabRubricJobScheduler _rubricScheduler;
    private readonly IUnitOfWork _uow;
    private readonly ILogger<CreateLaboratoryWorkCommandHandler> _logger;

    public CreateLaboratoryWorkCommandHandler(
        ILaboratoryWorkRepository labRepo,
        IStreamRepository streamRepo,
        ILabEvaluationProfileRepository profileRepo,
        ILabComponentConfigRepository componentConfigRepo,
        ILabRubricJobScheduler rubricScheduler,
        IUnitOfWork uow,
        ILogger<CreateLaboratoryWorkCommandHandler> logger)
    {
        _labRepo = labRepo;
        _streamRepo = streamRepo;
        _profileRepo = profileRepo;
        _componentConfigRepo = componentConfigRepo;
        _rubricScheduler = rubricScheduler;
        _uow = uow;
        _logger = logger;
    }

    public async Task<CreateLaboratoryWorkResult> Handle(
        CreateLaboratoryWorkCommand request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Title))
            return CreateLaboratoryWorkResult.Fail("title_required");

        if (request.AssignmentFileContent.Length == 0)
            return CreateLaboratoryWorkResult.Fail("assignment_file_required");

        if (request.AssignmentFileSizeBytes > 10 * 1024 * 1024)
            return CreateLaboratoryWorkResult.Fail("assignment_file_too_large");

        if (request.DefaultMaxAttempts <= 0)
            return CreateLaboratoryWorkResult.Fail("invalid_max_attempts");

        if (!request.CodeEnabled && !request.ReportEnabled)
            return CreateLaboratoryWorkResult.Fail("component_config_invalid");

        var stream = await _streamRepo.GetByIdAsync(request.StreamId, ct);
        if (stream is null)
            return CreateLaboratoryWorkResult.Fail("stream_not_found");

        var nextNumber = await _labRepo.GetNextNumberAsync(ct);

        var lab = LaboratoryWork.Create(
            nextNumber,
            request.Title,
            request.DescriptionHtml,
            request.DeadlineUtc,
            request.DefaultMaxAttempts);

        _labRepo.Add(lab);
        await _uow.SaveChangesAsync(ct); // flush to get lab.Id

        var streamAssignment = LaboratoryWorkStreamAssignment.Create(lab.Id, request.StreamId);
        _labRepo.AddStreamAssignment(streamAssignment);

        var file = LaboratoryWorkAssignmentFile.Create(
            lab.Id,
            request.AssignmentFileName,
            request.AssignmentFileContentType,
            request.AssignmentFileSizeBytes,
            request.AssignmentFileContent);
        _labRepo.AddAssignmentFile(file);

        var teacherPrompt = TrimPrompt(request.EvaluationPrompt);
        var fingerprint = FingerprintHelper.Compute(request.Title, request.DescriptionHtml, teacherPrompt, file.ContentHash);
        var profile = LaboratoryWorkEvaluationProfile.Create(lab.Id, teacherPrompt, fingerprint);
        _profileRepo.Add(profile);

        var componentConfig = LabComponentConfig.Create(lab.Id, request.CodeEnabled, request.ReportEnabled);
        _componentConfigRepo.Add(componentConfig);

        await _uow.SaveChangesAsync(ct);

        _rubricScheduler.Enqueue(lab.Id);

        _logger.LogInformation(
            "Laboratory work {LabId} (#{Number}) created (code={Code} report={Report}), stream {StreamId}",
            lab.Id, lab.Number, request.CodeEnabled, request.ReportEnabled, request.StreamId);

        return CreateLaboratoryWorkResult.Success(lab.Id);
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
