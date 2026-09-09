using EducationAssistant.Application.Auth.Login;
using EducationAssistant.Application.Auth.Register;
using EducationAssistant.Domain.Users;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace EducationAssistant.InternalApi.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController : ControllerBase
{
    private readonly IMediator _mediator;

    public AuthController(IMediator mediator) => _mediator = mediator;

    [HttpPost("register")]
    [ProducesResponseType(typeof(RegisterResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<RegisterResponse>> Register([FromBody] RegisterRequest request, CancellationToken ct)
    {
        var result = await _mediator.Send(
            new RegisterUserCommand(
                Email: request.Email,
                Password: request.Password,
                Name: request.Name,
                Surname: request.Surname,
                Patronymic: request.Patronymic,
                Role: request.Role,
                StreamId: request.StreamId,
                StudentGroupId: request.StudentGroupId),
            ct);

        return Ok(RegisterResponse.From(result));
    }

    [HttpPost("login")]
    [ProducesResponseType(typeof(LoginResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<LoginResponse>> Login([FromBody] LoginRequest request, CancellationToken ct)
    {
        var result = await _mediator.Send(new LoginCommand(request.Email, request.Password), ct);
        return Ok(LoginResponse.From(result));
    }
}

public sealed record RegisterRequest(
    string Email,
    string Password,
    string Name,
    string Surname,
    string Patronymic,
    UserRole Role,
    int? StreamId = null,
    int? StudentGroupId = null);

public sealed record RegisterResponse(bool Ok, string? Reason, UserDto? User)
{
    public static RegisterResponse From(RegisterUserResult r)
        => r.Ok
            ? new RegisterResponse(true, null, UserDto.From(r.User!))
            : new RegisterResponse(false, r.Reason, null);
}

public sealed record LoginRequest(string Email, string Password);

public sealed record LoginResponse(bool Ok, string? Reason, string? Token, UserDto? User)
{
    public static LoginResponse From(LoginResult r)
        => r.Ok
            ? new LoginResponse(true, null, r.Token, UserDto.From(r.User!))
            : new LoginResponse(false, r.Reason, null, null);
}

public sealed record UserDto(
    int Id,
    string Email,
    string Name,
    string Surname,
    string Patronymic,
    UserRole Role,
    int? StreamId,
    string? StreamCode,
    int? StudentGroupId,
    string? StudentGroupCode)
{
    public static UserDto From(Application.Auth.Register.AuthUserDto u)
        => new(u.Id, u.Email, u.Name, u.Surname, u.Patronymic, u.Role,
               u.StreamId, u.StreamCode, u.StudentGroupId, u.StudentGroupCode);

    public static UserDto From(Application.Auth.Login.AuthUserDto u)
        => new(u.Id, u.Email, u.Name, u.Surname, u.Patronymic, u.Role,
               u.StreamId, u.StreamCode, u.StudentGroupId, u.StudentGroupCode);
}
