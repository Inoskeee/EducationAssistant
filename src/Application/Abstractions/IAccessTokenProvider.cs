using EducationAssistant.Domain.Users;

namespace EducationAssistant.Application.Abstractions;

public interface IAccessTokenProvider
{
    string CreateAccessToken(User user);
}
