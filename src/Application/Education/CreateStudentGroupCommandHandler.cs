using EducationAssistant.Application.Abstractions;
using EducationAssistant.Domain.Education;
using MediatR;

namespace EducationAssistant.Application.Education;

public sealed class CreateStudentGroupCommandHandler : IRequestHandler<CreateStudentGroupCommand, CreateGroupResult>
{
    private readonly IStreamRepository _streams;
    private readonly IStudentGroupRepository _groups;
    private readonly IUnitOfWork _uow;

    public CreateStudentGroupCommandHandler(
        IStreamRepository streams,
        IStudentGroupRepository groups,
        IUnitOfWork uow)
    {
        _streams = streams;
        _groups = groups;
        _uow = uow;
    }

    public async Task<CreateGroupResult> Handle(CreateStudentGroupCommand request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Code))
            return CreateGroupResult.Fail("invalid_input");

        var stream = await _streams.GetByIdAsync(request.StreamId, ct);
        if (stream is null)
            return CreateGroupResult.Fail("stream_not_found");

        if (!stream.IsActive)
            return CreateGroupResult.Fail("stream_inactive");

        var code = request.Code.Trim();
        if (await _groups.AnyByCodeInStreamAsync(request.StreamId, code, ct))
            return CreateGroupResult.Fail("group_code_taken");

        var group = StudentGroup.Create(request.StreamId, code);
        _groups.Add(group);
        await _uow.SaveChangesAsync(ct);

        return CreateGroupResult.Success(new StudentGroupDto(group.Id, group.Code, group.StreamId, group.IsActive));
    }
}
