using EducationAssistant.Domain.Labs;
using MediatR;

namespace EducationAssistant.Application.Labs;

public sealed record GetLabWorksQuery : IRequest<IReadOnlyList<LaboratoryWork>>;
