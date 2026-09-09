using System.Text.Json;
using EducationAssistant.Application.Abstractions;
using EducationAssistant.Domain.Users;
using MediatR;
using Microsoft.Extensions.Logging;

namespace EducationAssistant.Application.Labs;

public enum SuspiciousFragmentsResultKind { Ok, Forbidden, NotFound }

public sealed record GetSubmissionSuspiciousFragmentsQuery(
    int SubmissionId,
    int RequesterUserId,
    UserRole RequesterRole)
    : IRequest<GetSubmissionSuspiciousFragmentsResult>;

public sealed record GetSubmissionSuspiciousFragmentsResult(
    SuspiciousFragmentsResultKind Kind,
    IReadOnlyList<SuspiciousFragmentDto>? Fragments = null,
    string? DetectionReason = null)
{
    public static GetSubmissionSuspiciousFragmentsResult Forbidden() => new(SuspiciousFragmentsResultKind.Forbidden);
    public static GetSubmissionSuspiciousFragmentsResult NotFound() => new(SuspiciousFragmentsResultKind.NotFound);
    public static GetSubmissionSuspiciousFragmentsResult Ok(IReadOnlyList<SuspiciousFragmentDto> fragments, string? reason)
        => new(SuspiciousFragmentsResultKind.Ok, fragments, reason);
}

public sealed record SuspiciousFragmentDto(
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

public sealed class GetSubmissionSuspiciousFragmentsQueryHandler
    : IRequestHandler<GetSubmissionSuspiciousFragmentsQuery, GetSubmissionSuspiciousFragmentsResult>
{
    private readonly ILabSubmissionRepository _submissions;
    private readonly ILabSubmissionSuspiciousFragmentRepository _fragments;
    private readonly ITeacherAssignmentRepository _teacherAssignments;
    private readonly ILogger<GetSubmissionSuspiciousFragmentsQueryHandler> _logger;

    public GetSubmissionSuspiciousFragmentsQueryHandler(
        ILabSubmissionRepository submissions,
        ILabSubmissionSuspiciousFragmentRepository fragments,
        ITeacherAssignmentRepository teacherAssignments,
        ILogger<GetSubmissionSuspiciousFragmentsQueryHandler> logger)
    {
        _submissions = submissions;
        _fragments = fragments;
        _teacherAssignments = teacherAssignments;
        _logger = logger;
    }

    public async Task<GetSubmissionSuspiciousFragmentsResult> Handle(
        GetSubmissionSuspiciousFragmentsQuery request, CancellationToken cancellationToken)
    {
        if (request.RequesterRole is not (UserRole.Teacher or UserRole.Administrator))
            return GetSubmissionSuspiciousFragmentsResult.Forbidden();

        var submission = await _submissions.GetByIdWithResultAsync(request.SubmissionId, cancellationToken);
        if (submission is null)
            return GetSubmissionSuspiciousFragmentsResult.NotFound();

        // Teachers must be assigned to the student's group; Admins bypass this check
        if (request.RequesterRole == UserRole.Teacher)
        {
            var isAssigned = await _teacherAssignments.IsTeacherAssignedToStudentAsync(
                request.RequesterUserId, submission.StudentUserId, cancellationToken);
            if (!isAssigned)
                return GetSubmissionSuspiciousFragmentsResult.Forbidden();
        }

        var rawFragments = await _fragments.GetBySubmissionIdAsync(request.SubmissionId, cancellationToken);
        var dtos = rawFragments
            .Select(f => new SuspiciousFragmentDto(
                f.Id, f.FragmentType, f.Category, f.ConfidenceLevel,
                DeserializeStrings(f.SignalsJson),
                f.Reason, f.Excerpt, f.FilePath, f.FunctionName,
                f.LineStart, f.LineEnd, f.Section, f.Page,
                DeserializeStrings(f.TeacherQuestionsJson),
                f.DetectorModel, f.DetectorSchemaVersion, f.DetectedAtUtc))
            .ToList();

        var reason = submission.Result?.SuspiciousDetectionReason;

        return GetSubmissionSuspiciousFragmentsResult.Ok(dtos, reason);
    }

    private static IReadOnlyList<string>? DeserializeStrings(string? json)
    {
        if (string.IsNullOrEmpty(json)) return null;
        try
        {
            return JsonSerializer.Deserialize<List<string>>(json);
        }
        catch
        {
            return null;
        }
    }
}
