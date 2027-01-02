using System.Security.Cryptography;

namespace GameMaster.Server.Locks;

/// <summary>A code of a few digits. Only its hash is kept: people use the same one elsewhere.</summary>
public sealed record PinCode(string Salt, string Hash)
{
    public const int Shortest = 4;
    public const int Longest = 8;
    private const int Rounds = 100_000;

    private byte[] SaltBytes => Convert.FromHexString(Salt);

    public static bool IsValid(string digits) => digits.Length is >= Shortest and <= Longest && digits.All(char.IsAsciiDigit);

    public static PinCode Of(string digits)
    {
        byte[] salt = RandomNumberGenerator.GetBytes(16);
        return new PinCode(Convert.ToHexStringLower(salt), Convert.ToHexStringLower(HashOf(digits, salt)));
    }

    public bool Matches(string digits) =>
        IsValid(digits) && CryptographicOperations.FixedTimeEquals(HashOf(digits, SaltBytes), Convert.FromHexString(Hash));

    private static byte[] HashOf(string digits, byte[] salt) =>
        Rfc2898DeriveBytes.Pbkdf2(digits, salt, Rounds, HashAlgorithmName.SHA256, 32);
}
