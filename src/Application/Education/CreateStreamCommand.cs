using MediatR;

namespace EducationAssistant.Application.Education;

public sealed record CreateStreamCommand(string Code) : IRequest<CreateStreamResult>;

public sealed record CreateStreamResult(bool Ok, string? Reason, StreamDto? Stream)
{
    public static CreateStreamResult Success(StreamDto stream) => new(true, null, stream);
    public static CreateStreamResult Fail(string reason) => new(false, reason, null);
}

public sealed record StreamDto(int Id, string Code, bool IsActive);
