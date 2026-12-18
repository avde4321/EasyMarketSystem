using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using TestDeIa.Application.Modules.Empresa;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Infrastructure.Persistence.Entities;
using TestDeIa.Infrastructure.Persistence.Tenancy;
using Microsoft.EntityFrameworkCore;
using TestDeIa.Shared.Responses.Empresa;

namespace TestDeIa.Tests.Security;

public sealed class CertificateProtectionP0Tests
{
    [Fact]
    public void ValidatesFiscalIdentityAndExactValidity()
    {
        using var key = RSA.Create(2048);
        var now = DateTimeOffset.UtcNow;
        var request = new CertificateRequest("CN=Empresa, SERIALNUMBER=1790012345001", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var cert = request.CreateSelfSigned(now.AddDays(-1), now.AddDays(10));
        CertificateValidation.EnsureValid(cert, "1790012345001", now);
        Assert.Throws<InvalidOperationException>(() => CertificateValidation.EnsureValid(cert, "1790012345002", now));
        Assert.Throws<InvalidOperationException>(() => CertificateValidation.EnsureValid(cert, "1790012345001", now.AddDays(11)));
        Assert.Throws<InvalidOperationException>(() => CertificateValidation.EnsureValid(cert, "1790012345001", now.AddDays(-2)));
    }

    [Fact]
    public void ProtectsSecretsAndDoesNotExposeThemInResponse()
    {
        var protector = new CertificateProtection(new EphemeralDataProtectionProvider());
        const string password = "test-secret-not-for-output";
        byte[] bytes = [1, 2, 3, 4];
        var encrypted = protector.ProtectPassword(password);
        var content = protector.ProtectContent(bytes);
        Assert.DoesNotContain(password, encrypted);
        Assert.NotEqual(bytes, content);
        Assert.Equal(password, protector.ReadPassword(encrypted));
        Assert.Equal(bytes, protector.ReadContent(content));
        var json = JsonSerializer.Serialize(new CertificadoDigitalEmpresaResponse());
        Assert.DoesNotContain("Clave", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Contenido", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void EfMappingsProtectBothCertificateStoragePaths()
    {
        var options = new DbContextOptionsBuilder<TestDeIaDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        using var db = new TestDeIaDbContext(options, new TenantContextAccessor(), new EphemeralDataProtectionProvider());
        var password = db.Model.FindEntityType(typeof(CertificadoDigitalEmpresaEntity))!.FindProperty("Clave")!.GetValueConverter()!;
        var legacy = db.Model.FindEntityType(typeof(EmpresaEmisoraEntity))!.FindProperty("CertificadoContenido")!.GetValueConverter()!;
        var encoded = (string)password.ConvertToProvider("secret")!;
        Assert.NotEqual("secret", encoded);
        Assert.Equal("secret", password.ConvertFromProvider(encoded));
        byte[] pfx = [1, 2, 3];
        var encrypted = (byte[])legacy.ConvertToProvider(pfx)!;
        Assert.False(pfx.SequenceEqual(encrypted));
        Assert.Equal(pfx, (byte[])legacy.ConvertFromProvider(encrypted)!);
    }
}
