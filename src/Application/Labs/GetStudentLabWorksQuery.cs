using MediatR;

namespace EducationAssistant.Application.Labs;

public sealed record GetStudentLabWorksQuery(int StudentUserId, int StreamId)
    : IRequest<IReadOnlyList<StudentLabWorkDto>>;

public sealed record StudentLabWorkDto(
    int Id,
    int Number,
    string Title,
    string? Description,
    bool IsActive,
    DateTimeOffset? DeadlineUtc,
    int DefaultMaxAttempts,
    bool HasAssignmentFile,
    int AttemptsUsed,
    int AttemptsAllowed,
    int RemainingAttempts,
    bool CanSubmit,
    bool CodeEnabled = true,
    bool ReportEnabled = true,
    int CodeAttemptsUsed = 0,
    int ReportAttemptsUsed = 0);
