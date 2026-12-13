using System.Security.Cryptography;

namespace CyberTag.Data;

public static class Passwords
{
    private const int Iterations = 600_000;
    private const int SaltLength = 16;
    private const int HashLength = 32;

    // В поле Password сохраняются случайная соль и хеш PBKDF2.
    public static string Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltLength);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, HashLength);
        return Convert.ToBase64String(salt.Concat(hash).ToArray());
    }

    public static bool Verify(string password, string storedValue)
    {
        Span<byte> stored = stackalloc byte[SaltLength + HashLength];
        if (!Convert.TryFromBase64String(storedValue, stored, out var length) || length != stored.Length)
            return false;

        var hash = Rfc2898DeriveBytes.Pbkdf2(password, stored[..SaltLength], Iterations,
            HashAlgorithmName.SHA256, HashLength);
        return CryptographicOperations.FixedTimeEquals(hash, stored[SaltLength..]);
    }

    public static string NormalizeLogin(string login) => login.Trim().ToLowerInvariant();
}
