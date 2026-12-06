using System.Text;

namespace EmployeesApi.Services
{
    public class JwtOptions
    {
        public const string SectionName = "Jwt";

        public string Key { get; set; }
        public string Issuer { get; set; }
        public string Audience { get; set; }
        public int ExpiryMinutes { get; set; } = 60;

        public byte[] KeyBytes => Encoding.UTF8.GetBytes(Key ?? string.Empty);

        /// <summary>HS256 needs at least a 256-bit key; fail at startup rather than on first login.</summary>
        public void Validate()
        {
            if (KeyBytes.Length < 32)
            {
                throw new InvalidOperationException(
                    "Jwt:Key must be at least 32 bytes. Set it via user-secrets, appsettings, or the Jwt__Key environment variable.");
            }
            if (string.IsNullOrWhiteSpace(Issuer) || string.IsNullOrWhiteSpace(Audience))
            {
                throw new InvalidOperationException("Jwt:Issuer and Jwt:Audience must be configured.");
            }
        }
    }
}
