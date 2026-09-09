using EducationAssistant.Application.Abstractions;
using EducationAssistant.Domain.Users;
using MediatR;
using AcademicStream = EducationAssistant.Domain.Education.Stream;

namespace EducationAssistant.Application.Auth.Register;

public sealed class RegisterUserCommandHandler : IRequestHandler<RegisterUserCommand, RegisterUserResult>
{
    private readonly IUserRepository _users;
    private readonly IStreamRepository _streams;
    private readonly IStudentGroupRepository _groups;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IUnitOfWork _uow;

    public RegisterUserCommandHandler(
        IUserRepository users,
        IStreamRepository streams,
        IStudentGroupRepository groups,
        IPasswordHasher passwordHasher,
        IUnitOfWork uow)
    {
        _users = users;
        _streams = streams;
        _groups = groups;
        _passwordHasher = passwordHasher;
        _uow = uow;
    }

    public async Task<RegisterUserResult> Handle(RegisterUserCommand request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
            return RegisterUserResult.Fail("invalid_input");

        var email = request.Email.Trim().ToLowerInvariant();
        if (await _users.AnyByEmailAsync(email, ct))
            return RegisterUserResult.Fail("email_taken");

        var role = request.Role == UserRole.None ? UserRole.Student : request.Role;

        AcademicStream? stream = null;
        Domain.Education.StudentGroup? group = null;

        if (role == UserRole.Student)
        {
            if (request.StreamId is null || request.StudentGroupId is null)
                return RegisterUserResult.Fail("stream_and_group_required_for_student");

            stream = await _streams.GetByIdAsync(request.StreamId.Value, ct);
            if (stream is null)
                return RegisterUserResult.Fail("stream_not_found");

            if (!stream.IsActive)
                return RegisterUserResult.Fail("stream_inactive");

            group = await _groups.GetByIdAsync(request.StudentGroupId.Value, ct);
            if (group is null)
                return RegisterUserResult.Fail("group_not_found");

            if (!group.IsActive)
                return RegisterUserResult.Fail("group_inactive");

            if (group.StreamId != stream.Id)
                return RegisterUserResult.Fail("group_does_not_belong_to_stream");
        }

        var hash = _passwordHasher.Hash(request.Password);

        var user = User.Create(
            email,
            hash,
            request.Name,
            request.Surname,
            request.Patronymic,
            role,
            DateTimeOffset.UtcNow,
            stream?.Id,
            group?.Id);

        _users.Add(user);
        await _uow.SaveChangesAsync(ct);

        return RegisterUserResult.Success(new AuthUserDto(
            user.Id,
            user.Email,
            user.Name,
            user.Surname,
            user.Patronymic,
            user.Role,
            stream?.Id,
            stream?.Code,
            group?.Id,
            group?.Code));
    }
}
