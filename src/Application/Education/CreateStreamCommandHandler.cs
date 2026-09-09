using EducationAssistant.Application.Abstractions;
using MediatR;
using AcademicStream = EducationAssistant.Domain.Education.Stream;

namespace EducationAssistant.Application.Education;

public sealed class CreateStreamCommandHandler : IRequestHandler<CreateStreamCommand, CreateStreamResult>
{
    private readonly IStreamRepository _streams;
    private readonly IUnitOfWork _uow;

    public CreateStreamCommandHandler(IStreamRepository streams, IUnitOfWork uow)
    {
        _streams = streams;
        _uow = uow;
    }

    public async Task<CreateStreamResult> Handle(CreateStreamCommand request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Code))
            return CreateStreamResult.Fail("invalid_input");

        var code = request.Code.Trim();

        if (await _streams.AnyByCodeAsync(code, ct))
            return CreateStreamResult.Fail("stream_code_taken");

        var stream = Domain.Education.Stream.Create(code);
        _streams.Add(stream);
        await _uow.SaveChangesAsync(ct);

        return CreateStreamResult.Success(new StreamDto(stream.Id, stream.Code, stream.IsActive));
    }
}
