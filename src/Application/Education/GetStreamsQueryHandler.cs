using EducationAssistant.Application.Abstractions;
using MediatR;
// Stream name aliased to avoid conflict with System.IO.Stream
using AcademicStream = EducationAssistant.Domain.Education.Stream;

namespace EducationAssistant.Application.Education;

public sealed class GetStreamsQueryHandler : IRequestHandler<GetStreamsQuery, IReadOnlyList<StreamWithGroupsDto>>
{
    private readonly IStreamRepository _streams;

    public GetStreamsQueryHandler(IStreamRepository streams) => _streams = streams;

    public async Task<IReadOnlyList<StreamWithGroupsDto>> Handle(GetStreamsQuery request, CancellationToken ct)
    {
        var streams = await _streams.GetAllActiveWithGroupsAsync(ct);

        return streams
            .Select(s => new StreamWithGroupsDto(
                s.Id,
                s.Code,
                s.IsActive,
                s.Groups
                    .Select(g => new StudentGroupDto(g.Id, g.Code, g.StreamId, g.IsActive))
                    .ToList()))
            .ToList();
    }
}
