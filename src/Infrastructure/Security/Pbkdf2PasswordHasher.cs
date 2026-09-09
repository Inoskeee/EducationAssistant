using System.Security.Cryptography;
using EducationAssistant.Application.Abstractions;

namespace EducationAssistant.Infrastructure.Security;

/// <summary>
/// PBKDF2 hasher. Encodes as: v1.{iterations}.{saltBase64}.{hashBase64}
/// </summary>
public sealed class Pbkdf2PasswordHasher : IPasswordHasher
{
    private const string Prefix = "v1";
    private readonly int _iterations;
    private readonly int _saltSize;
    private readonly int _keySize;

    public Pbkdf2PasswordHasher(int iterations = 120_000, int saltSize = 16, int keySize = 32)
    {
        _iterations = iterations;
        _saltSize = saltSize;
        _keySize = keySize;
    }

    public string Hash(string password)
    {
        if (string.IsNullOrEmpty(password))
            throw new ArgumentException("Password is required", nameof(password));

        byte[] salt = RandomNumberGenerator.GetBytes(_saltSize);
        byte[] hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, _iterations, HashAlgorithmName.SHA256, _keySize);
        return $"{Prefix}.{_iterations}.{Convert.ToBase64String(salt)}.{Convert.ToBase64String(hash)}";
    }

    public bool Verify(string password, string passwordHash)
    {
        if (string.IsNullOrEmpty(password) || string.IsNullOrEmpty(passwordHash))
            return false;

        var parts = passwordHash.Split('.', 4);
        if (parts.Length != 4 || parts[0] != Prefix)
            return false;

        if (!int.TryParse(parts[1], out var iterations))
            return false;

        byte[] salt;
        byte[] expected;
        try
        {
            salt = Convert.FromBase64String(parts[2]);
            expected = Convert.FromBase64String(parts[3]);
        }
        catch
        {
            return false;
        }

        byte[] actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, expected.Length);
        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }
}
