using EducationAssistant.Application.Abstractions;
using EducationAssistant.Domain.Labs;
using MediatR;
using Microsoft.Extensions.Logging;

namespace EducationAssistant.Application.Labs.Rubric;

public sealed record UpdateLabRubricCommand(
    int LabId,
    int UpdatedByUserId,
    int ExpectedRubricVersion,
    LabRubricDto Rubric) : IRequest<UpdateLabRubricResult>;

public sealed record UpdateLabRubricResult(
    UpdateLabRubricStatus Status,
    int? CurrentRubricVersion = null,
    int? NewRubricVersion = null,
    string? ContentHash = null,
    IReadOnlyList<string>? Errors = null,
    IReadOnlyList<string>? Warnings = null);

public enum UpdateLabRubricStatus
{
    Success,
    NotFound,
    ValidationFailed,
    VersionConflict,
}

public sealed class UpdateLabRubricCommandHandler
    : IRequestHandler<UpdateLabRubricCommand, UpdateLabRubricResult>
{
    private readonly ILaboratoryWorkRepository _labRepo;
    private readonly ILabEvaluationProfileRepository _profileRepo;
    private readonly IUnitOfWork _uow;
    private readonly ILogger<UpdateLabRubricCommandHandler> _logger;

    public UpdateLabRubricCommandHandler(
        ILaboratoryWorkRepository labRepo,
        ILabEvaluationProfileRepository profileRepo,
        IUnitOfWork uow,
        ILogger<UpdateLabRubricCommandHandler> logger)
    {
        _labRepo = labRepo;
        _profileRepo = profileRepo;
        _uow = uow;
        _logger = logger;
    }

    public async Task<UpdateLabRubricResult> Handle(UpdateLabRubricCommand request, CancellationToken ct)
    {
        var lab = await _labRepo.GetByIdWithAssignmentFileAsync(request.LabId, ct);
        if (lab is null)
            return new UpdateLabRubricResult(UpdateLabRubricStatus.NotFound);

        var normalization = LabRubricNormalizer.Normalize(request.Rubric);
        if (!normalization.IsValid || normalization.Rubric is null)
            return new UpdateLabRubricResult(
                UpdateLabRubricStatus.ValidationFailed,
                Errors: normalization.Errors,
                Warnings: normalization.Warnings);

        var canonicalJson = LabRubricDocument.Serialize(normalization.Rubric);

        // Defensive: also scan canonical JSON for banned fields just in case the DTO carried any.
        var bannedHits = LabRubricNormalizer.FindBannedFields(canonicalJson);
        if (bannedHits.Count > 0)
        {
            return new UpdateLabRubricResult(
                UpdateLabRubricStatus.ValidationFailed,
                Errors: bannedHits.Select(h => $"banned_field:{h}").ToList(),
                Warnings: normalization.Warnings);
        }

        var contentHash = LabRubricDocument.ComputeContentHash(canonicalJson);

        var profile = await _profileRepo.GetByLabIdAsync(request.LabId, ct);
        if (profile is null)
        {
            // Lab has no profile yet — synthesize one keyed on current sources, then save manual rubric.
            var fingerprint = FingerprintHelper.Compute(lab.Title, lab.Description, null, lab.AssignmentFile?.ContentHash);
            profile = LaboratoryWorkEvaluationProfile.Create(request.LabId, null, fingerprint);
            _profileRepo.Add(profile);

            if (request.ExpectedRubricVersion != 0)
            {
                return new UpdateLabRubricResult(
                    UpdateLabRubricStatus.VersionConflict,
                    CurrentRubricVersion: 0);
            }

            profile.UpdateRubricManually(canonicalJson, request.UpdatedByUserId, contentHash);
        }
        else
        {
            if (profile.RubricVersion != request.ExpectedRubricVersion)
            {
                return new UpdateLabRubricResult(
                    UpdateLabRubricStatus.VersionConflict,
                    CurrentRubricVersion: profile.RubricVersion);
            }

            profile.UpdateRubricManually(canonicalJson, request.UpdatedByUserId, contentHash);
        }

        await _uow.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Lab {LabId} rubric manually updated by user {UserId}, new version v{Version}",
            request.LabId, request.UpdatedByUserId, profile.RubricVersion);

        return new UpdateLabRubricResult(
            UpdateLabRubricStatus.Success,
            NewRubricVersion: profile.RubricVersion,
            ContentHash: contentHash,
            Warnings: normalization.Warnings);
    }
}
