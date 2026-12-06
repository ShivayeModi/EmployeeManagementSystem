using System.Security.Cryptography;

namespace EmployeesApi.Utility
{
    /// <summary>
    /// PBKDF2 (SHA-512) password hashing. Replaces the previous single-pass HMAC,
    /// which is far too fast to resist offline brute force.
    /// </summary>
    public static class PasswordHash
    {
        private const int SaltSize = 16;
        private const int HashSize = 64;
        private const int Iterations = 210_000; // OWASP 2023 recommendation for PBKDF2-HMAC-SHA512

        public static void CreatePasswordHash(string password, out byte[] passwordHash, out byte[] passwordSalt)
        {
            ArgumentNullException.ThrowIfNull(password);
            passwordSalt = RandomNumberGenerator.GetBytes(SaltSize);
            passwordHash = Rfc2898DeriveBytes.Pbkdf2(password, passwordSalt, Iterations, HashAlgorithmName.SHA512, HashSize);
        }

        public static bool VerifyPasswordHash(string password, byte[] storedHash, byte[] storedSalt)
        {
            if (password is null || storedHash is null || storedSalt is null || storedHash.Length != HashSize)
            {
                return false;
            }

            var computed = Rfc2898DeriveBytes.Pbkdf2(password, storedSalt, Iterations, HashAlgorithmName.SHA512, HashSize);
            return CryptographicOperations.FixedTimeEquals(computed, storedHash);
        }
    }
}
