using EducationAssistant.Domain.Users;
using MediatR;

namespace EducationAssistant.Application.Auth.Login;

public sealed record LoginCommand(string Email, string Password) : IRequest<LoginResult>;

public sealed record LoginResult(
    bool Ok,
    string? Reason,
    string? Token,
    AuthUserDto? User)
{
    public static LoginResult Success(string token, AuthUserDto user)
        => new(true, null, token, user);

    public static LoginResult Fail(string reason)
        => new(false, reason, null, null);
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
