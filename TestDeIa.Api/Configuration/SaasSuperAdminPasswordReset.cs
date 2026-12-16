using Microsoft.EntityFrameworkCore;
using TestDeIa.Domain.Modules.Security.Entities;
using TestDeIa.Infrastructure.Adapters.Out.Security;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Infrastructure.Persistence.Entities;
using TestDeIa.Infrastructure.Persistence.Tenancy;
using TestDeIa.Shared.Security;

namespace TestDeIa.Api.Configuration;

// Local operator command only. Never exposed as an HTTP endpoint.
public static class SaasSuperAdminPasswordReset
{
    public static async Task RunAsync()
    {
        var connection = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection");
        var password = Environment.GetEnvironmentVariable("EASYMARKET_NEW_SUDO_PASSWORD");
        if (string.IsNullOrWhiteSpace(connection)) throw new InvalidOperationException("Falta la conexión SQL del operador.");
        SaasSuperAdminBootstrapper.ValidatePassword(password);
        var options = new DbContextOptionsBuilder<TestDeIaDbContext>().UseSqlServer(connection).Options;
        await using var db = new TestDeIaDbContext(options, new TenantContextAccessor());
        await using var tx = await db.Database.BeginTransactionAsync();
        var marker = await db.Set<SaasInicializacionEntity>().SingleOrDefaultAsync(x => x.Clave == SaasSuperAdminBootstrapper.InstallationKey)
            ?? throw new InvalidOperationException("No existe la marca de instalación del superadministrador.");
        var user = await db.SecurityUsers.IgnoreQueryFilters().Include(x => x.UserRoles).ThenInclude(x => x.Role)
            .SingleOrDefaultAsync(x => x.Id == marker.UsuarioId)
            ?? throw new InvalidOperationException("No se encontró la cuenta de plataforma.");
        if (!string.Equals(user.UserName, "AdminSaasSudo", StringComparison.OrdinalIgnoreCase) || !user.IsActive || user.BloqueadoManualmente ||
            !user.UserRoles.Any(x => x.Role.IsActive && x.Role.Name == SecurityRoleNames.SuperAdministrador))
            throw new InvalidOperationException("La cuenta instalada no coincide o no está activa. No se modificó nada.");
        user.PasswordHash = new Sha256PasswordHashService().Hash(password!);
        user.IntentosFallidos = 0;
        user.BloqueadoHasta = null;
        user.TokensInvalidosDesde = DateTimeOffset.UtcNow;
        db.SecurityAuditLogs.Add(new SecurityAuditLogEntity { Id = Guid.NewGuid(), EmpresaId = user.EmpresaId,
            UsuarioId = user.Id, FechaEvento = DateTimeOffset.UtcNow, TipoEvento = SecurityAuditEventType.ResetClaveAdministrative,
            Detalles = "Contraseña de plataforma restablecida por operador local; sesiones revocadas." });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        Console.WriteLine("Contraseña de AdminSaasSudo restablecida. Sesiones anteriores revocadas.");
    }
}
