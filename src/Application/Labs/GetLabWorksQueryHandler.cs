using EducationAssistant.Application.Abstractions;
using EducationAssistant.Domain.Labs;
using MediatR;

namespace EducationAssistant.Application.Labs;

public sealed class GetLabWorksQueryHandler : IRequestHandler<GetLabWorksQuery, IReadOnlyList<LaboratoryWork>>
{
    private readonly ILaboratoryWorkRepository _repo;

    public GetLabWorksQueryHandler(ILaboratoryWorkRepository repo) => _repo = repo;

    public Task<IReadOnlyList<LaboratoryWork>> Handle(GetLabWorksQuery request, CancellationToken ct)
        => _repo.GetAllActiveAsync(ct);
}
