using System.Security.Cryptography;
using System.Globalization;

namespace TestDeIa.Shared.Security;

public static class SupervisorPinGenerator
{
    public static string Generate() => RandomNumberGenerator.GetInt32(100000, 1000000).ToString(CultureInfo.InvariantCulture);
}
