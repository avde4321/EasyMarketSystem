using Microsoft.AspNetCore.DataProtection;

namespace TestDeIa.Infrastructure.Persistence;

public sealed class CertificateProtection(IDataProtectionProvider provider)
{
    private const string Prefix = "dp:v1:";
    private static readonly byte[] BinaryPrefix = "EMDP1:"u8.ToArray();
    private readonly IDataProtector password = provider.CreateProtector("EasyMarket.Certificate.Password.v1");
    private readonly IDataProtector content = provider.CreateProtector("EasyMarket.Certificate.Pfx.v1");

    public string ProtectPassword(string value) => Prefix + password.Protect(value);
    public string ReadPassword(string value) => value.StartsWith(Prefix, StringComparison.Ordinal)
        ? password.Unprotect(value[Prefix.Length..]) : value;
    public byte[] ProtectContent(byte[] value) => [.. BinaryPrefix, .. content.Protect(value)];
    public byte[] ReadContent(byte[] value) => value.AsSpan().StartsWith(BinaryPrefix)
        ? content.Unprotect(value[BinaryPrefix.Length..]) : value;
}
