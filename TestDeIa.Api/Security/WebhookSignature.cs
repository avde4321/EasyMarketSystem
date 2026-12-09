using System.Security.Cryptography;
using System.Text;

namespace TestDeIa.Api.Security;

public static class WebhookSignature
{
    public static string Compute(string secret, string rawBody)
    {
        var hash = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(rawBody));
        return $"sha256={Convert.ToHexString(hash).ToLowerInvariant()}";
    }
}
