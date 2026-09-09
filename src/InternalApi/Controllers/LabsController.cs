using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using EducationAssistant.Application.Labs;
using EducationAssistant.Application.Labs.Rubric;
using EducationAssistant.Domain.Labs;
using EducationAssistant.Domain.Users;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EducationAssistant.InternalApi.Controllers;

[ApiController]
[Route("api/labs")]
public sealed class LabsController : ControllerBase
{
    private readonly IMediator _mediator;

    public LabsController(IMediator mediator) => _mediator = mediator;

    // ── Student: list labs assigned to their stream ───────────────────────────

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<LabWorkDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<LabWorkDto>>> GetLabWorks(CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (userId is null) return Unauthorized();

        var role = GetCurrentUserRole();

        if (role is UserRole.Teacher or UserRole.Administrator)
        {
            var allLabs = await _mediator.Send(new GetLabWorksQuery(), ct);
            return Ok(allLabs.Select(l => new LabWorkDto(
                l.Id, l.Number, l.Title, l.Description, l.IsActive, l.DeadlineUtc,
                l.DefaultMaxAttempts, l.AssignmentFile is not null,
                null, null, null, false, true, true, 0, 0)).ToList());
        }

        var streamId = GetCurrentUserStreamId();
        if (streamId is null) return Unauthorized();

        var dtos = await _mediator.Send(new GetStudentLabWorksQuery(userId.Value, streamId.Value), ct);
        return Ok(dtos.Select(d => new LabWorkDto(
            d.Id, d.Number, d.Title, d.Description, d.IsActive, d.DeadlineUtc,
            d.DefaultMaxAttempts, d.HasAssignmentFile,
            d.AttemptsUsed, d.AttemptsAllowed, d.RemainingAttempts, d.CanSubmit,
            d.CodeEnabled, d.ReportEnabled, d.CodeAttemptsUsed, d.ReportAttemptsUsed)).ToList());
    }

    // ── Teacher: full lab management list ────────────────────────────────────

    [HttpGet("teacher")]
    [ProducesResponseType(typeof(IReadOnlyList<TeacherLabWorkApiDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<TeacherLabWorkApiDto>>> GetTeacherLabWorks(CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (userId is null) return Unauthorized();

        var role = GetCurrentUserRole();
        if (role is not (UserRole.Teacher or UserRole.Administrator))
            return Forbid();

        var labs = await _mediator.Send(new GetTeacherLabWorksQuery(), ct);
        return Ok(labs.Select(l => new TeacherLabWorkApiDto(
            l.Id, l.Number, l.Title, l.Description, l.IsActive, l.DeadlineUtc,
            l.DefaultMaxAttempts, l.HasAssignmentFile,
            l.AssignedStreams.Select(s => new LabStreamApiDto(s.StreamId, s.StreamCode)).ToList(),
            null, l.CodeEnabled, l.ReportEnabled
        )).ToList());
    }

    // ── Teacher: single lab detail (for edit form) ────────────────────────────

    [HttpGet("{labId:int}/teacher-detail")]
    [ProducesResponseType(typeof(TeacherLabWorkApiDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TeacherLabWorkApiDto>> GetTeacherLabDetail(int labId, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (userId is null) return Unauthorized();

        var role = GetCurrentUserRole();
        if (role is not (UserRole.Teacher or UserRole.Administrator))
            return Forbid();

        var lab = await _mediator.Send(new GetLabForTeacherQuery(labId), ct);
        if (lab is null) return NotFound();

        return Ok(new TeacherLabWorkApiDto(
            lab.Id, lab.Number, lab.Title, lab.Description, lab.IsActive, lab.DeadlineUtc,
            lab.DefaultMaxAttempts, lab.HasAssignmentFile,
            lab.AssignedStreams.Select(s => new LabStreamApiDto(s.StreamId, s.StreamCode)).ToList(),
            lab.EvaluationPrompt, lab.CodeEnabled, lab.ReportEnabled));
    }

    // ── Teacher: update lab ───────────────────────────────────────────────────

    [HttpPut("{labId:int}")]
    [RequestSizeLimit(10 * 1024 * 1024)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(UpdateLabResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> UpdateLab(
        int labId,
        [FromForm] string title,
        [FromForm] string? description,
        [FromForm] int streamId,
        [FromForm] int maxAttempts,
        [FromForm] DateTimeOffset? deadlineUtc,
        [FromForm] string? evaluationPrompt,
        [FromForm] bool codeEnabled = true,
        [FromForm] bool reportEnabled = true,
        IFormFile? assignmentFile = null,
        CancellationToken ct = default)
    {
        var userId = GetCurrentUserId();
        if (userId is null) return Unauthorized();

        var role = GetCurrentUserRole();
        if (role is not (UserRole.Teacher or UserRole.Administrator))
            return Forbid();

        byte[]? fileBytes = null;
        if (assignmentFile is { Length: > 0 })
        {
            using var ms = new MemoryStream();
            await assignmentFile.CopyToAsync(ms, ct);
            fileBytes = ms.ToArray();
        }

        var result = await _mediator.Send(new UpdateLaboratoryWorkCommand(
            labId, title, description, deadlineUtc, streamId,
            maxAttempts > 0 ? maxAttempts : 3,
            fileBytes, assignmentFile?.FileName, assignmentFile?.ContentType, assignmentFile?.Length,
            evaluationPrompt, codeEnabled, reportEnabled), ct);

        if (!result.Ok)
            return BadRequest(new UpdateLabResponse(false, result.Reason));

        return NoContent();
    }

    // ── Teacher: create lab ───────────────────────────────────────────────────

    [HttpPost]
    [RequestSizeLimit(10 * 1024 * 1024)]
    [ProducesResponseType(typeof(CreateLabResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(CreateLabResponse), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<CreateLabResponse>> CreateLab(
        [FromForm] string title,
        [FromForm] string? description,
        [FromForm] int streamId,
        [FromForm] int maxAttempts,
        [FromForm] DateTimeOffset? deadlineUtc,
        [FromForm] string? evaluationPrompt,
        [FromForm] bool codeEnabled = true,
        [FromForm] bool reportEnabled = true,
        IFormFile? assignmentFile = null,
        CancellationToken ct = default)
    {
        var userId = GetCurrentUserId();
        if (userId is null) return Unauthorized();

        var role = GetCurrentUserRole();
        if (role is not (UserRole.Teacher or UserRole.Administrator))
            return Forbid();

        if (assignmentFile is null || assignmentFile.Length == 0)
            return BadRequest(new CreateLabResponse(false, "assignment_file_required", null));

        using var ms = new MemoryStream();
        await assignmentFile.CopyToAsync(ms, ct);
        var bytes = ms.ToArray();

        var result = await _mediator.Send(new CreateLaboratoryWorkCommand(
            title, description, deadlineUtc, streamId,
            maxAttempts > 0 ? maxAttempts : 3,
            bytes, assignmentFile.FileName, assignmentFile.ContentType, assignmentFile.Length,
            evaluationPrompt, codeEnabled, reportEnabled), ct);

        if (!result.Ok)
            return BadRequest(new CreateLabResponse(false, result.Reason, null));

        return StatusCode(StatusCodes.Status201Created, new CreateLabResponse(true, null, result.LabId));
    }

    // ── Download assignment file ──────────────────────────────────────────────

    [HttpGet("{labId:int}/assignment-file")]
    public async Task<IActionResult> DownloadAssignmentFile(int labId, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (userId is null) return Unauthorized();

        var role = GetCurrentUserRole();
        int? studentStreamId = role == UserRole.Student ? GetCurrentUserStreamId() : null;

        var result = await _mediator.Send(new DownloadLabAssignmentFileQuery(labId, userId, studentStreamId), ct);

        if (!result.Ok)
            return result.Reason == "forbidden" ? Forbid() : NotFound(result.Reason);

        return File(result.Content!, result.ContentType!, result.FileName);
    }

    // ── Student: component submit ─────────────────────────────────────────────

    [HttpPost("{labId:int}/components/{component}/analyze")]
    [RequestSizeLimit(25 * 1024 * 1024)]
    [ProducesResponseType(typeof(AnalyzeLabResponse), StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(AnalyzeLabResponse), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AnalyzeLabResponse>> AnalyzeComponent(
        int labId, string component, IFormFile file, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
            return BadRequest(new AnalyzeLabResponse(false, false, "no_file", null));

        var userId = GetCurrentUserId();
        if (userId is null) return Unauthorized();

        if (!TryParseComponent(component, out var componentType))
            return BadRequest(new AnalyzeLabResponse(false, false, "invalid_component", null));

        using var ms = new MemoryStream();
        await file.CopyToAsync(ms, ct);
        var bytes = ms.ToArray();

        var result = await _mediator.Send(new SubmitLabComponentCommand(
            bytes, file.ContentType, userId.Value, labId, componentType, file.FileName, file.Length), ct);

        if (!result.Ok)
            return BadRequest(new AnalyzeLabResponse(false, false, result.Error, null));

        return Accepted(new AnalyzeLabResponse(true, true, null, result.SubmissionId));
    }

    // ── Student: component submissions list ───────────────────────────────────

    [HttpGet("{labId:int}/components/{component}/submissions")]
    [ProducesResponseType(typeof(IReadOnlyList<ComponentSubmissionApiDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ComponentSubmissionApiDto>>> GetComponentSubmissions(
        int labId, string component, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (userId is null) return Unauthorized();

        if (!TryParseComponent(component, out var componentType))
            return BadRequest();

        var subs = await _mediator.Send(
            new GetComponentSubmissionsQuery(userId.Value, labId, componentType), ct);

        return Ok(subs.Select(s => new ComponentSubmissionApiDto(
            s.Id, s.Component, s.AttemptNumber, s.OriginalFileName,
            s.FileSizeBytes, s.Status, s.CreatedAtUtc, s.CompletedAtUtc,
            s.ReviewStatus, s.IssuesHigh, s.IssuesMedium, s.IssuesLow, s.RecommendationsTotal)).ToList());
    }

    // ── Student/Teacher: component submission detail ───────────────────────────

    [HttpGet("components/submissions/{submissionId:int}")]
    [ProducesResponseType(typeof(ComponentSubmissionDetailApiDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ComponentSubmissionDetailApiDto>> GetComponentSubmissionDetail(
        int submissionId, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (userId is null) return Unauthorized();

        var role = GetCurrentUserRole();
        // Teachers bypass ownership check
        int? ownerCheck = role is UserRole.Teacher or UserRole.Administrator ? null : userId;

        var submission = await _mediator.Send(new GetComponentSubmissionDetailQuery(submissionId, ownerCheck), ct);
        if (submission is null) return NotFound();

        return Ok(ToComponentDetailDto(submission));
    }

    // ── Teacher: teacher-detail for component submission ─────────────────────

    [HttpGet("components/submissions/{submissionId:int}/teacher-detail")]
    [Authorize]
    [ProducesResponseType(typeof(ComponentSubmissionDetailApiDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ComponentSubmissionDetailApiDto>> GetTeacherComponentSubmissionDetail(
        int submissionId, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (userId is null) return Unauthorized();

        var role = GetCurrentUserRole();
        if (role is not (UserRole.Teacher or UserRole.Administrator))
            return Forbid();

        var submission = await _mediator.Send(new GetComponentSubmissionDetailQuery(submissionId, null), ct);
        if (submission is null) return NotFound();

        return Ok(ToComponentDetailDto(submission));
    }

    // ── Teacher: all component submissions for a lab ──────────────────────────

    [HttpGet("{labId:int}/teacher-component-submissions")]
    [Authorize]
    [ProducesResponseType(typeof(IReadOnlyList<TeacherComponentSubmissionRowApiDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<TeacherComponentSubmissionRowApiDto>>> GetTeacherComponentSubmissions(
        int labId, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (userId is null) return Unauthorized();

        var role = GetCurrentUserRole();
        if (role is null) return Unauthorized();

        var rows = await _mediator.Send(new GetTeacherComponentSubmissionsQuery(labId, role.Value), ct);
        if (rows is null) return Forbid();

        return Ok(rows.Select(r => new TeacherComponentSubmissionRowApiDto(
            r.SubmissionId, r.StudentUserId, r.StudentName, r.StudentEmail,
            r.Component, r.AttemptNumber, r.OriginalFileName, r.FileSizeBytes,
            r.Status, r.CreatedAtUtc, r.CompletedAtUtc,
            r.ReviewStatus, r.IssuesHigh, r.IssuesMedium, r.IssuesLow)).ToList());
    }

    // ── Teacher: suspicious fragments ────────────────────────────────────────

    [HttpGet("submissions/{submissionId:int}/suspicious-fragments")]
    [Authorize]
    [ProducesResponseType(typeof(SuspiciousFragmentsResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SuspiciousFragmentsResponseDto>> GetSuspiciousFragments(
        int submissionId, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (userId is null) return Unauthorized();

        var role = GetCurrentUserRole();
        if (role is null) return Unauthorized();

        var result = await _mediator.Send(
            new GetSubmissionSuspiciousFragmentsQuery(submissionId, userId.Value, role.Value), ct);

        return result.Kind switch
        {
            SuspiciousFragmentsResultKind.NotFound => NotFound(),
            SuspiciousFragmentsResultKind.Forbidden => Forbid(),
            _ => Ok(new SuspiciousFragmentsResponseDto(
                result.DetectionReason,
                result.Fragments!.Select(ToApiDto).ToList())),
        };
    }

    private static SuspiciousFragmentApiDto ToApiDto(SuspiciousFragmentDto f) => new(
        f.Id, f.FragmentType, f.Category, f.ConfidenceLevel, f.Signals, f.Reason,
        f.Excerpt, f.FilePath, f.FunctionName, f.LineStart, f.LineEnd, f.Section, f.Page,
        f.TeacherQuestions, f.DetectorModel, f.DetectorSchemaVersion, f.DetectedAtUtc);

    [HttpPost("submissions/{submissionId:int}/redetect-suspicious")]
    [Authorize]
    [ProducesResponseType(typeof(RedetectSuspiciousResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RedetectSuspiciousResponse>> RedetectSuspiciousFragments(
        int submissionId, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (userId is null) return Unauthorized();

        var role = GetCurrentUserRole();
        if (role is null) return Unauthorized();

        var result = await _mediator.Send(
            new RedetectSuspiciousFragmentsCommand(submissionId, userId.Value, role.Value), ct);

        return result.Kind switch
        {
            RedetectResultKind.NotFound    => NotFound(),
            RedetectResultKind.Forbidden   => Forbid(),
            RedetectResultKind.NoResultJson => BadRequest(new RedetectSuspiciousResponse(false, 0, "no_result_json")),
            _ => Ok(new RedetectSuspiciousResponse(true, result.SavedCount, result.ReasonCode)),
        };
    }

    // ── Teacher: lab rubric editor ────────────────────────────────────────────

    [HttpGet("{labId:int}/rubric")]
    [Authorize]
    [ProducesResponseType(typeof(TeacherLabRubricResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TeacherLabRubricResponse>> GetLabRubric(int labId, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (userId is null) return Unauthorized();

        var role = GetCurrentUserRole();
        if (role is not (UserRole.Teacher or UserRole.Administrator))
            return Forbid();

        var result = await _mediator.Send(new GetLabRubricForTeacherQuery(labId), ct);
        if (!result.Found) return NotFound();
        if (result.ParseError)
            return Ok(new RubricParseErrorResponse(true, "rubric_parse_error", result.Response));

        return Ok(result.Response);
    }

    [HttpPut("{labId:int}/rubric")]
    [Authorize]
    [ProducesResponseType(typeof(UpdateLabRubricResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(UpdateLabRubricResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(UpdateLabRubricResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UpdateLabRubricResponse>> UpdateLabRubric(
        int labId,
        [FromBody] UpdateLabRubricRequest request,
        CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (userId is null) return Unauthorized();

        var role = GetCurrentUserRole();
        if (role is not (UserRole.Teacher or UserRole.Administrator))
            return Forbid();

        if (request is null || request.Rubric is null)
            return BadRequest(new UpdateLabRubricResponse(false, "request_invalid", null, null, null));

        var rubricDto = new LabRubricDto(
            new RubricLabIdentityDto(
                request.Rubric.LabIdentity?.Number ?? 0,
                request.Rubric.LabIdentity?.Title ?? string.Empty,
                request.Rubric.LabIdentity?.Topic),
            (request.Rubric.Criteria ?? new List<RubricCriterionInput>())
                .Select(c => new RubricCriterionDto(
                    c.CriterionId ?? string.Empty,
                    c.Enabled ?? true,
                    c.Component ?? "both",
                    c.Title ?? string.Empty,
                    c.Description ?? string.Empty,
                    c.Required ?? true,
                    c.SeverityIfMissing ?? "medium",
                    c.EvidenceExpectation ?? string.Empty))
                .ToList(),
            (request.Rubric.ForbiddenOrWrongPatterns ?? new List<RubricForbiddenPatternInput>())
                .Select(p => new RubricForbiddenPatternDto(
                    p.PatternId ?? string.Empty,
                    p.Component ?? "both",
                    p.Title ?? string.Empty,
                    p.Severity ?? "medium",
                    p.Description ?? string.Empty))
                .ToList(),
            request.Rubric.TestingRequirements ?? new List<string>(),
            request.Rubric.ReportRequirements ?? new List<string>(),
            request.Rubric.VariantRules,
            request.Rubric.CriticalFailConditions ?? new List<string>(),
            request.Rubric.TeacherGradingNote);

        var result = await _mediator.Send(new UpdateLabRubricCommand(
            labId, userId.Value, request.ExpectedRubricVersion, rubricDto), ct);

        return result.Status switch
        {
            UpdateLabRubricStatus.NotFound => NotFound(),
            UpdateLabRubricStatus.ValidationFailed => BadRequest(
                new UpdateLabRubricResponse(false, "validation_failed", null, result.Errors, result.Warnings)),
            UpdateLabRubricStatus.VersionConflict => Conflict(
                new UpdateLabRubricResponse(false, "version_conflict", result.CurrentRubricVersion, null, result.Warnings)),
            _ => Ok(new UpdateLabRubricResponse(true, null, result.NewRubricVersion, null, result.Warnings)),
        };
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static bool TryParseComponent(string raw, out LabComponentType component)
    {
        if (string.Equals(raw, "code", StringComparison.OrdinalIgnoreCase))
        {
            component = LabComponentType.Code;
            return true;
        }
        if (string.Equals(raw, "report", StringComparison.OrdinalIgnoreCase))
        {
            component = LabComponentType.Report;
            return true;
        }
        component = default;
        return false;
    }

    private int? GetCurrentUserId()
    {
        var raw = User.FindFirstValue(ClaimTypes.NameIdentifier)
                  ?? User.FindFirstValue(JwtRegisteredClaimNames.Sub);
        return raw is not null && int.TryParse(raw, out var id) ? id : null;
    }

    private UserRole? GetCurrentUserRole()
    {
        var raw = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role");
        if (raw is null) return null;
        if (Enum.TryParse<UserRole>(raw, ignoreCase: true, out var role)) return role;
        return null;
    }

    private int? GetCurrentUserStreamId()
    {
        var raw = User.FindFirstValue("stream_id");
        return raw is not null && int.TryParse(raw, out var id) ? id : null;
    }

    private static ComponentSubmissionDetailApiDto ToComponentDetailDto(LabSubmission s) => new(
        s.Id, s.LaboratoryWorkId, s.Component.ToString(), s.AttemptNumber,
        s.OriginalFileName, s.FileSizeBytes, s.Status.ToString(), s.ErrorMessage,
        s.CreatedAtUtc, s.CompletedAtUtc,
        s.Result is null ? null : new LabSubmissionResultDto(
            s.Result.SchemaVersion, s.Result.DocumentTitle, s.Result.AnalyzedAtUtc, s.Result.ResultJson,
            s.Result.IssuesTotal, s.Result.IssuesHigh, s.Result.IssuesMedium, s.Result.IssuesLow,
            s.Result.RecommendationsTotal, s.Result.CriteriaMet, s.Result.CriteriaPartial,
            s.Result.CriteriaMissing, s.Result.CriteriaUnknown, s.Result.ReviewStatus));
}

// ── DTOs ──────────────────────────────────────────────────────────────────────

public sealed record LabWorkDto(
    int Id,
    int Number,
    string Title,
    string? Description,
    bool IsActive,
    DateTimeOffset? DeadlineUtc,
    int DefaultMaxAttempts,
    bool HasAssignmentFile,
    int? AttemptsUsed,
    int? AttemptsAllowed,
    int? RemainingAttempts,
    bool CanSubmit,
    bool CodeEnabled,
    bool ReportEnabled,
    int CodeAttemptsUsed,
    int ReportAttemptsUsed);

public sealed record TeacherLabWorkApiDto(
    int Id,
    int Number,
    string Title,
    string? Description,
    bool IsActive,
    DateTimeOffset? DeadlineUtc,
    int DefaultMaxAttempts,
    bool HasAssignmentFile,
    IReadOnlyList<LabStreamApiDto> AssignedStreams,
    string? EvaluationPrompt = null,
    bool CodeEnabled = true,
    bool ReportEnabled = true);

public sealed record LabStreamApiDto(int StreamId, string StreamCode);

public sealed record CreateLabResponse(bool Ok, string? Reason, int? LabId);

public sealed record UpdateLabResponse(bool Ok, string? Reason);

public sealed record LabSubmissionResultDto(
    string SchemaVersion,
    string? DocumentTitle,
    DateTimeOffset? AnalyzedAtUtc,
    string ResultJson,
    int? IssuesTotal,
    int? IssuesHigh,
    int? IssuesMedium,
    int? IssuesLow,
    int? RecommendationsTotal,
    int? CriteriaMet,
    int? CriteriaPartial,
    int? CriteriaMissing,
    int? CriteriaUnknown,
    string? ReviewStatus);

public sealed record ComponentSubmissionApiDto(
    int Id,
    string Component,
    int AttemptNumber,
    string OriginalFileName,
    long FileSizeBytes,
    string Status,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? CompletedAtUtc,
    string? ReviewStatus,
    int? IssuesHigh,
    int? IssuesMedium,
    int? IssuesLow,
    int? RecommendationsTotal);

public sealed record ComponentSubmissionDetailApiDto(
    int Id,
    int LaboratoryWorkId,
    string Component,
    int AttemptNumber,
    string OriginalFileName,
    long FileSizeBytes,
    string Status,
    string? ErrorMessage,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? CompletedAtUtc,
    LabSubmissionResultDto? Result);

public sealed record AnalyzeLabResponse(bool Ok, bool Queued, string? Error, int? SubmissionId);

public sealed record TeacherComponentSubmissionRowApiDto(
    int SubmissionId,
    int StudentUserId,
    string StudentName,
    string StudentEmail,
    string Component,
    int AttemptNumber,
    string OriginalFileName,
    long FileSizeBytes,
    string Status,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? CompletedAtUtc,
    string? ReviewStatus,
    int? IssuesHigh,
    int? IssuesMedium,
    int? IssuesLow);

public sealed record RedetectSuspiciousResponse(bool Ok, int SavedCount, string? ReasonCode);

public sealed record SuspiciousFragmentsResponseDto(
    string? DetectionReason,
    IReadOnlyList<SuspiciousFragmentApiDto> Fragments);

public sealed record UpdateLabRubricRequest(
    int ExpectedRubricVersion,
    LabRubricInput Rubric);

public sealed record LabRubricInput(
    RubricLabIdentityInput? LabIdentity,
    List<RubricCriterionInput>? Criteria,
    List<RubricForbiddenPatternInput>? ForbiddenOrWrongPatterns,
    List<string>? TestingRequirements,
    List<string>? ReportRequirements,
    string? VariantRules,
    List<string>? CriticalFailConditions,
    string? TeacherGradingNote);

public sealed record RubricLabIdentityInput(int Number, string? Title, string? Topic);

public sealed record RubricCriterionInput(
    string? CriterionId,
    bool? Enabled,
    string? Component,
    string? Title,
    string? Description,
    bool? Required,
    string? SeverityIfMissing,
    string? EvidenceExpectation);

public sealed record RubricForbiddenPatternInput(
    string? PatternId,
    string? Component,
    string? Title,
    string? Severity,
    string? Description);

public sealed record UpdateLabRubricResponse(
    bool Ok,
    string? Reason,
    int? RubricVersion,
    IReadOnlyList<string>? Errors,
    IReadOnlyList<string>? Warnings);

public sealed record RubricParseErrorResponse(
    bool ParseError,
    string Reason,
    TeacherLabRubricResponse? Response);

public sealed record SuspiciousFragmentApiDto(
    int Id,
    string FragmentType,
    string Category,
    string ConfidenceLevel,
    IReadOnlyList<string>? Signals,
    string Reason,
    string Excerpt,
    string? FilePath,
    string? FunctionName,
    int? LineStart,
    int? LineEnd,
    string? Section,
    int? Page,
    IReadOnlyList<string>? TeacherQuestions,
    string? DetectorModel,
    string? DetectorSchemaVersion,
    DateTimeOffset DetectedAtUtc);
