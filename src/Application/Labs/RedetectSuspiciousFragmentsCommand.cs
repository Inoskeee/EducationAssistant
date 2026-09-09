using System.Text.Json;
using EducationAssistant.Application.Abstractions;
using EducationAssistant.Application.Labs.Pipeline;
using EducationAssistant.Domain.Labs;
using EducationAssistant.Domain.Users;
using MediatR;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EducationAssistant.Application.Labs;

public sealed record RedetectSuspiciousFragmentsCommand(
    int SubmissionId,
    int RequesterUserId,
    UserRole RequesterRole)
    : IRequest<RedetectSuspiciousFragmentsResult>;

public sealed record RedetectSuspiciousFragmentsResult(
    RedetectResultKind Kind,
    int SavedCount = 0,
    string? ReasonCode = null);

public enum RedetectResultKind { Ok, Forbidden, NotFound, NoResultJson }

public sealed class RedetectSuspiciousFragmentsCommandHandler
    : IRequestHandler<RedetectSuspiciousFragmentsCommand, RedetectSuspiciousFragmentsResult>
{
    private readonly ILabSubmissionRepository _submissions;
    private readonly ILabSubmissionSuspiciousFragmentRepository _fragments;
    private readonly ITeacherAssignmentRepository _teacherAssignments;
    private readonly IUnitOfWork _uow;
    private readonly AiSuspicionDetectionOptions _options;
    private readonly ILogger<RedetectSuspiciousFragmentsCommandHandler> _logger;

    public RedetectSuspiciousFragmentsCommandHandler(
        ILabSubmissionRepository submissions,
        ILabSubmissionSuspiciousFragmentRepository fragments,
        ITeacherAssignmentRepository teacherAssignments,
        IUnitOfWork uow,
        IOptions<AiSuspicionDetectionOptions> options,
        ILogger<RedetectSuspiciousFragmentsCommandHandler> logger)
    {
        _submissions = submissions;
        _fragments = fragments;
        _teacherAssignments = teacherAssignments;
        _uow = uow;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<RedetectSuspiciousFragmentsResult> Handle(
        RedetectSuspiciousFragmentsCommand request, CancellationToken cancellationToken)
    {
        if (request.RequesterRole is not (UserRole.Teacher or UserRole.Administrator))
            return new(RedetectResultKind.Forbidden);

        var submission = await _submissions.GetByIdWithResultAsync(request.SubmissionId, cancellationToken);
        if (submission is null)
            return new(RedetectResultKind.NotFound);

        if (request.RequesterRole == UserRole.Teacher)
        {
            var ok = await _teacherAssignments.IsTeacherAssignedToStudentAsync(
                request.RequesterUserId, submission.StudentUserId, cancellationToken);
            if (!ok)
                return new(RedetectResultKind.Forbidden);
        }

        if (submission.Result is null || string.IsNullOrEmpty(submission.Result.ResultJson))
            return new(RedetectResultKind.NoResultJson);

        var parseResult = SuspiciousFragmentParser.Parse(
            submission.Result.ResultJson,
            _options.ConfidenceThreshold,
            _options.MaxFragmentsPerSubmission,
            _logger);

        _logger.LogInformation(
            "Redetect: submissionId={SubmissionId} raw={Raw} parsed={Parsed} saved={Saved} reason={Reason}",
            request.SubmissionId, parseResult.RawCount, parseResult.ParsedCount,
            parseResult.Fragments.Count, parseResult.ReasonCode);

        await _fragments.DeleteBySubmissionIdAsync(request.SubmissionId, cancellationToken);

        if (parseResult.Fragments.Count > 0)
        {
            var entities = parseResult.Fragments.Select(f => LabSubmissionSuspiciousFragment.Create(
                request.SubmissionId,
                f.FragmentType, f.Category,
                f.ConfidenceLevel, f.Confidence,
                f.Signals?.Count > 0 ? JsonSerializer.Serialize(f.Signals) : null,
                f.Reason, f.Excerpt,
                f.FilePath, f.FunctionName, f.LineStart, f.LineEnd, f.Section, f.Page,
                teacherQuestionsJson: f.TeacherQuestions?.Count > 0
                    ? JsonSerializer.Serialize(f.TeacherQuestions)
                    : null,
                detectorModel: null,
                detectorSchemaVersion: FinalResultBuilder.SchemaVersion));
            _fragments.AddRange(entities);
        }

        submission.Result.SetSuspiciousDetectionReason(parseResult.ReasonCode);
        await _uow.SaveChangesAsync(cancellationToken);

        return new(RedetectResultKind.Ok, parseResult.Fragments.Count, parseResult.ReasonCode);
    }
}
