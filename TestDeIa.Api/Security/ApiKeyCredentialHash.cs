using System.Security.Cryptography;
using System.Text;

namespace TestDeIa.Api.Security;

public static class ApiKeyCredentialHash
{
    public static string Compute(string apiKey) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(apiKey)));

    public static bool Matches(string apiKey, string storedHash)
    {
        try
        {
            var supplied = Convert.FromHexString(Compute(apiKey));
            var stored = Convert.FromHexString(storedHash);
            return supplied.Length == stored.Length && CryptographicOperations.FixedTimeEquals(supplied, stored);
        }
        catch (FormatException) { return false; }
    }
}
