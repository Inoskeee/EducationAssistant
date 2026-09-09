using EducationAssistant.Application.Abstractions;
using EducationAssistant.Domain.Labs;
using MediatR;
using Microsoft.Extensions.Logging;

namespace EducationAssistant.Application.Labs;

public sealed class SubmitLabComponentCommandHandler
    : IRequestHandler<SubmitLabComponentCommand, SubmitLabComponentResult>
{
    private readonly ILaboratoryWorkRepository _labRepo;
    private readonly ILabComponentConfigRepository _componentConfigRepo;
    private readonly ILabSubmissionRepository _submissions;
    private readonly ILabSubmissionFileRepository _files;
    private readonly ILabAttemptAllowanceRepository _allowances;
    private readonly ILabAnalysisJobScheduler _scheduler;
    private readonly IUnitOfWork _uow;
    private readonly ILogger<SubmitLabComponentCommandHandler> _logger;

    public SubmitLabComponentCommandHandler(
        ILaboratoryWorkRepository labRepo,
        ILabComponentConfigRepository componentConfigRepo,
        ILabSubmissionRepository submissions,
        ILabSubmissionFileRepository files,
        ILabAttemptAllowanceRepository allowances,
        ILabAnalysisJobScheduler scheduler,
        IUnitOfWork uow,
        ILogger<SubmitLabComponentCommandHandler> logger)
    {
        _labRepo = labRepo;
        _componentConfigRepo = componentConfigRepo;
        _submissions = submissions;
        _files = files;
        _allowances = allowances;
        _scheduler = scheduler;
        _uow = uow;
        _logger = logger;
    }

    public async Task<SubmitLabComponentResult> Handle(SubmitLabComponentCommand request, CancellationToken ct)
    {
        if (request.FileBytes.Length == 0)
            return SubmitLabComponentResult.Fail("file_empty");

        var formatError = ValidateFormat(request.Component, request.MediaType);
        if (formatError is not null)
            return SubmitLabComponentResult.Fail(formatError);

        LabSubmission submission = null!;
        string? limitError = null;

        await _uow.ExecuteInSerializableTransactionAsync(async innerCt =>
        {
            var lab = await _labRepo.GetByIdAsync(request.LaboratoryWorkId, innerCt);
            if (lab is null) { limitError = "lab_not_found"; return; }

            var config = await _componentConfigRepo.GetByLabIdAsync(request.LaboratoryWorkId, innerCt);
            if (config is null) { limitError = "lab_not_configured"; return; }

            var componentEnabled = request.Component switch
            {
                LabComponentType.Code => config.CodeEnabled,
                LabComponentType.Report => config.ReportEnabled,
                _ => false,
            };
            if (!componentEnabled) { limitError = "component_not_enabled"; return; }

            var allowance = await _allowances.GetByLabAndStudentAsync(request.LaboratoryWorkId, request.StudentUserId, innerCt);
            var effectiveMax = lab.DefaultMaxAttempts + (allowance?.ExtraAttempts ?? 0);
            var maxAttempt = await _submissions.GetMaxAttemptNumberByComponentAsync(
                request.StudentUserId, request.LaboratoryWorkId, request.Component, innerCt);

            if (maxAttempt >= effectiveMax) { limitError = "attempt_limit_reached"; return; }

            submission = LabSubmission.Create(
                request.StudentUserId,
                request.LaboratoryWorkId,
                maxAttempt + 1,
                request.OriginalFileName,
                request.MediaType,
                request.FileSizeBytes,
                request.Component);

            _submissions.Add(submission);
            await _uow.SaveChangesAsync(innerCt);
        }, ct);

        if (limitError is not null)
            return SubmitLabComponentResult.Fail(limitError);

        var file = LabSubmissionFile.Create(submission.Id, request.FileBytes);
        _files.Add(file);
        await _uow.SaveChangesAsync(ct);

        _scheduler.Enqueue(submission.Id);
        _logger.LogInformation(
            "Component analysis job enqueued: submissionId={SubmissionId} component={Component}",
            submission.Id, request.Component);

        return SubmitLabComponentResult.Accepted(submission.Id);
    }

    private static string? ValidateFormat(LabComponentType component, string? mediaType)
    {
        if (string.IsNullOrEmpty(mediaType))
            return "invalid_format_for_component";

        if (component == LabComponentType.Code)
        {
            if (mediaType is not ("application/zip" or "application/x-zip-compressed" or "application/x-zip" or "application/octet-stream"))
                return "invalid_format_for_component";
        }
        else if (component == LabComponentType.Report)
        {
            if (mediaType is not ("application/pdf" or
                "application/vnd.openxmlformats-officedocument.wordprocessingml.document"))
                return "invalid_format_for_component";
        }

        return null;
    }
}
