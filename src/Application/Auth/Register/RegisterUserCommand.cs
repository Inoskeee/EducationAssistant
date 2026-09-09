using EducationAssistant.Domain.Users;
using MediatR;

namespace EducationAssistant.Application.Auth.Register;

public sealed record RegisterUserCommand(
    string Email,
    string Password,
    string Name,
    string Surname,
    string Patronymic,
    UserRole Role,
    int? StreamId,
    int? StudentGroupId) : IRequest<RegisterUserResult>;

public sealed record RegisterUserResult(bool Ok, string? Reason, AuthUserDto? User)
{
    public static RegisterUserResult Success(AuthUserDto user) => new(true, null, user);
    public static RegisterUserResult Fail(string reason) => new(false, reason, null);
}

public sealed record AuthUserDto(
    int Id,
    string Email,
    string Name,
    string Surname,
    string Patronymic,
    UserRole Role,
    int? StreamId,
    string? StreamCode,
    int? StudentGroupId,
    string? StudentGroupCode);
