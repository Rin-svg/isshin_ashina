using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using IsshinAsshina.Core.Abstractions;

namespace IsshinAsshina.Infrastructure.Security;

public sealed class Pbkdf2PasswordHasher : IUserPasswordHasher
{
    private const int Iterations = 220_000;
    private const int SaltSize = 16;
    private const int HashSize = 64;
    private const int MaximumPasswordBytes = 1024;
    private const int MinimumAcceptedIterations = 100_000;
    private const int MaximumAcceptedIterations = 2_000_000;
    private const int EncodedSaltLength = 24;
    private const int EncodedHashLength = 88;
    private const int MaximumEncodedHashLength = 160;
    private const string Algorithm = "pbkdf2-sha512";

    public string Hash(string password)
    {
        ArgumentNullException.ThrowIfNull(password);
        var passwordBytes = Encoding.UTF8.GetBytes(password);
        if (passwordBytes.Length is 0 or > MaximumPasswordBytes)
        {
            CryptographicOperations.ZeroMemory(passwordBytes);
            throw new ArgumentOutOfRangeException(nameof(password), "Le mot de passe doit contenir entre 1 et 1024 octets UTF-8.");
        }

        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        try
        {
            var derivedKey = Rfc2898DeriveBytes.Pbkdf2(
                passwordBytes,
                salt,
                Iterations,
                HashAlgorithmName.SHA512,
                HashSize);
            try
            {
                return string.Join(
                    '$',
                    string.Empty,
                    Algorithm,
                    Iterations.ToString(CultureInfo.InvariantCulture),
                    Convert.ToBase64String(salt),
                    Convert.ToBase64String(derivedKey));
            }
            finally
            {
                CryptographicOperations.ZeroMemory(derivedKey);
            }
        }
        finally
        {
            CryptographicOperations.ZeroMemory(passwordBytes);
            CryptographicOperations.ZeroMemory(salt);
        }
    }

    public bool Verify(string password, string passwordHash)
    {
        ArgumentNullException.ThrowIfNull(password);
        ArgumentNullException.ThrowIfNull(passwordHash);

        if (passwordHash.Length > MaximumEncodedHashLength)
        {
            return false;
        }

        var passwordBytes = Encoding.UTF8.GetBytes(password);
        if (passwordBytes.Length is 0 or > MaximumPasswordBytes)
        {
            CryptographicOperations.ZeroMemory(passwordBytes);
            return false;
        }

        var parts = passwordHash.Split('$', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 4
            || !string.Equals(parts[0], Algorithm, StringComparison.Ordinal)
            || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var iterations)
            || iterations is < MinimumAcceptedIterations or > MaximumAcceptedIterations
            || parts[2].Length != EncodedSaltLength
            || parts[3].Length != EncodedHashLength)
        {
            CryptographicOperations.ZeroMemory(passwordBytes);
            return false;
        }

        byte[] salt;
        byte[] expectedHash;
        try
        {
            salt = Convert.FromBase64String(parts[2]);
            expectedHash = Convert.FromBase64String(parts[3]);
        }
        catch (FormatException)
        {
            CryptographicOperations.ZeroMemory(passwordBytes);
            return false;
        }

        try
        {
            if (salt.Length != SaltSize || expectedHash.Length != HashSize)
            {
                return false;
            }

            var actualHash = Rfc2898DeriveBytes.Pbkdf2(
                passwordBytes,
                salt,
                iterations,
                HashAlgorithmName.SHA512,
                HashSize);
            try
            {
                return CryptographicOperations.FixedTimeEquals(actualHash, expectedHash);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(actualHash);
            }
        }
        finally
        {
            CryptographicOperations.ZeroMemory(passwordBytes);
            CryptographicOperations.ZeroMemory(salt);
            CryptographicOperations.ZeroMemory(expectedHash);
        }
    }
}
