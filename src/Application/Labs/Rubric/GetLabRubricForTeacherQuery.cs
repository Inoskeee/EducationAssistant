using EducationAssistant.Application.Abstractions;
using EducationAssistant.Domain.Labs;
using MediatR;
using Microsoft.Extensions.Logging;

namespace EducationAssistant.Application.Labs.Rubric;

public sealed record GetLabRubricForTeacherQuery(int LabId) : IRequest<GetLabRubricForTeacherResult>;

public sealed record GetLabRubricForTeacherResult(
    bool Found,
    bool ParseError,
    TeacherLabRubricResponse? Response);

public sealed record TeacherLabRubricResponse(
    int LabId,
    int LabNumber,
    string LabTitle,
    string CompileStatus,                  // Pending | Ready | Failed | Missing
    string? CompileError,
    int RubricVersion,
    DateTimeOffset? CompiledAtUtc,
    bool IsRubricManuallyEdited,
    DateTimeOffset? RubricUpdatedAtUtc,
    string? RubricContentHash,
    LabRubricDto? Rubric);

public sealed class GetLabRubricForTeacherQueryHandler
    : IRequestHandler<GetLabRubricForTeacherQuery, GetLabRubricForTeacherResult>
{
    private readonly ILaboratoryWorkRepository _labRepo;
    private readonly ILabEvaluationProfileRepository _profileRepo;
    private readonly ILogger<GetLabRubricForTeacherQueryHandler> _logger;

    public GetLabRubricForTeacherQueryHandler(
        ILaboratoryWorkRepository labRepo,
        ILabEvaluationProfileRepository profileRepo,
        ILogger<GetLabRubricForTeacherQueryHandler> logger)
    {
        _labRepo = labRepo;
        _profileRepo = profileRepo;
        _logger = logger;
    }

    public async Task<GetLabRubricForTeacherResult> Handle(GetLabRubricForTeacherQuery request, CancellationToken ct)
    {
        var lab = await _labRepo.GetByIdForTeacherAsync(request.LabId, ct);
        if (lab is null) return new GetLabRubricForTeacherResult(false, false, null);

        var profile = await _profileRepo.GetByLabIdAsync(request.LabId, ct);

        if (profile is null)
        {
            return new GetLabRubricForTeacherResult(true, false, new TeacherLabRubricResponse(
                lab.Id, lab.Number, lab.Title,
                CompileStatus: "Missing",
                CompileError: null,
                RubricVersion: 0,
                CompiledAtUtc: null,
                IsRubricManuallyEdited: false,
                RubricUpdatedAtUtc: null,
                RubricContentHash: null,
                Rubric: null));
        }

        LabRubricDto? rubric = null;
        var parseError = false;
        if (profile.CompileStatus == RubricCompileStatus.Ready
            && !string.IsNullOrWhiteSpace(profile.CompiledRubricJson))
        {
            try
            {
                rubric = LabRubricDocument.Parse(profile.CompiledRubricJson!);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Rubric for lab {LabId} could not be parsed", request.LabId);
                parseError = true;
            }
        }

        var response = new TeacherLabRubricResponse(
            lab.Id, lab.Number, lab.Title,
            CompileStatus: profile.CompileStatus.ToString(),
            CompileError: profile.CompileError,
            RubricVersion: profile.RubricVersion,
            CompiledAtUtc: profile.CompiledAtUtc,
            IsRubricManuallyEdited: profile.IsRubricManuallyEdited,
            RubricUpdatedAtUtc: profile.RubricUpdatedAtUtc,
            RubricContentHash: profile.RubricContentHash,
            Rubric: rubric);

        return new GetLabRubricForTeacherResult(true, parseError, response);
    }
}
