using EducationAssistant.Application.Abstractions;
using MediatR;

namespace EducationAssistant.Application.Auth.Login;

public sealed class LoginCommandHandler : IRequestHandler<LoginCommand, LoginResult>
{
    private readonly IUserRepository _users;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IAccessTokenProvider _tokenProvider;

    public LoginCommandHandler(IUserRepository users, IPasswordHasher passwordHasher, IAccessTokenProvider tokenProvider)
    {
        _users = users;
        _passwordHasher = passwordHasher;
        _tokenProvider = tokenProvider;
    }

    public async Task<LoginResult> Handle(LoginCommand request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
            return LoginResult.Fail("invalid_credentials");

        var email = request.Email.Trim().ToLowerInvariant();
        var user = await _users.FindByEmailAsync(email, ct);
        if (user is null)
            return LoginResult.Fail("invalid_credentials");

        if (!_passwordHasher.Verify(request.Password, user.PasswordHash))
            return LoginResult.Fail("invalid_credentials");

        var token = _tokenProvider.CreateAccessToken(user);
        var dto = new AuthUserDto(
            user.Id,
            user.Email,
            user.Name,
            user.Surname,
            user.Patronymic,
            user.Role,
            user.StreamId,
            user.Stream?.Code,
            user.StudentGroupId,
            user.StudentGroup?.Code);

        return LoginResult.Success(token, dto);
    }
}
