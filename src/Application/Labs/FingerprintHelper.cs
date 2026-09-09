using System.Security.Cryptography;
using System.Text;

namespace EducationAssistant.Application.Labs;

internal static class FingerprintHelper
{
    public static string Compute(string title, string? description, string? teacherPrompt, string? fileContentHash)
    {
        var input = new StringBuilder();
        input.Append(title.Trim());
        input.Append('\n');
        input.Append(description ?? string.Empty);
        input.Append('\n');
        input.Append(teacherPrompt ?? string.Empty);
        input.Append('\n');
        input.Append(fileContentHash ?? string.Empty);

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(input.ToString()));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
