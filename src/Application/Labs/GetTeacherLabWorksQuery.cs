using MediatR;

namespace EducationAssistant.Application.Labs;

public sealed record GetTeacherLabWorksQuery : IRequest<IReadOnlyList<TeacherLabWorkDto>>;

public sealed record TeacherLabWorkDto(
    int Id,
    int Number,
    string Title,
    string? Description,
    bool IsActive,
    DateTimeOffset? DeadlineUtc,
    int DefaultMaxAttempts,
    bool HasAssignmentFile,
    IReadOnlyList<TeacherLabStreamDto> AssignedStreams,
    string? EvaluationPrompt = null,
    bool CodeEnabled = true,
    bool ReportEnabled = true);

public sealed record TeacherLabStreamDto(int StreamId, string StreamCode);
