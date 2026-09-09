using MediatR;

namespace EducationAssistant.Application.Education;

public sealed record CreateStudentGroupCommand(int StreamId, string Code) : IRequest<CreateGroupResult>;

public sealed record CreateGroupResult(bool Ok, string? Reason, StudentGroupDto? Group)
{
    public static CreateGroupResult Success(StudentGroupDto group) => new(true, null, group);
    public static CreateGroupResult Fail(string reason) => new(false, reason, null);
}
