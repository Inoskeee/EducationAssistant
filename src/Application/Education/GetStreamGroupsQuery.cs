using MediatR;

namespace EducationAssistant.Application.Education;

public sealed record GetStreamGroupsQuery(int StreamId) : IRequest<IReadOnlyList<StudentGroupDto>>;
