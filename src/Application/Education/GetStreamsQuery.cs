using MediatR;

namespace EducationAssistant.Application.Education;

public sealed record GetStreamsQuery : IRequest<IReadOnlyList<StreamWithGroupsDto>>;

public sealed record StreamWithGroupsDto(
    int Id,
    string Code,
    bool IsActive,
    IReadOnlyList<StudentGroupDto> Groups);

public sealed record StudentGroupDto(int Id, string Code, int StreamId, bool IsActive);
