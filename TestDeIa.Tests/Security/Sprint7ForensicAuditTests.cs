using Microsoft.EntityFrameworkCore;
using TestDeIa.Application.Common;
using TestDeIa.Infrastructure.Adapters.Out.Security;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Infrastructure.Persistence.Entities;
using TestDeIa.Infrastructure.Persistence.Tenancy;
using TestDeIa.Infrastructure.Security;
using TestDeIa.Shared.Requests.Auditoria;
using TestDeIa.Shared.Security;
using Xunit;

namespace TestDeIa.Tests.Security;

public sealed class Sprint7ForensicAuditTests
{
    [Fact]
    public async Task AuditFilters_RestrictDocumentUserAndDetailWithinCompany()
    {
        var company = Guid.NewGuid();
        var user = Guid.NewGuid();
        var document = Guid.NewGuid();
        var tenant = new TenantContextAccessor { IsSystemContext = true, EmpresaId = company, UserId = user };
        await using var db = CreateDb(tenant);
        foreach (var companyId in new[] { company, Guid.NewGuid() })
            db.AuditoriaForense.Add(new AuditoriaForenseEntity { Id = Guid.NewGuid(), EmpresaId = companyId,
                UsuarioEjecutorId = user, UsuarioAutorizadorId = user, EntidadId = document, Accion = "Baja",
                Entidad = "Activo", ValoresDespuesJson = "{\"Motivo\":\"desgaste\"}", CorrelationId = "test", FechaUtc = DateTimeOffset.UtcNow });
        await db.SaveChangesAsync();
        var service = new ForensicAuditService(db, new CurrentUserAccessor(tenant), new Sha256PasswordHashService());
        Assert.Single(await service.GetAuditAsync(null, null, null, null, 0, 50, default, document, user, "desgaste"));
        Assert.Empty(await service.GetAuditAsync(null, null, null, null, 0, 50, default, document, Guid.NewGuid(), "desgaste"));
    }

    [Fact]
    public async Task AuditPages_AreTenantScopedAndStableForEqualTimestamps()
    {
        var company = Guid.NewGuid();
        var tenant = new TenantContextAccessor { IsSystemContext = true, EmpresaId = company, UserId = Guid.NewGuid() };
        await using var db = CreateDb(tenant);
        var timestamp = DateTimeOffset.UtcNow;
        var ids = Enumerable.Range(0, 3).Select(_ => Guid.NewGuid()).ToArray();
        foreach (var id in ids.Append(Guid.NewGuid()))
        {
            db.AuditoriaForense.Add(new AuditoriaForenseEntity
            {
                Id = id, EmpresaId = ids.Contains(id) ? company : Guid.NewGuid(),
                UsuarioEjecutorId = tenant.UserId!.Value, UsuarioAutorizadorId = tenant.UserId.Value,
                Accion = "CambioPrecio", Entidad = "Producto", CorrelationId = "test", FechaUtc = timestamp
            });
        }
        await db.SaveChangesAsync();
        var service = new ForensicAuditService(db, new CurrentUserAccessor(tenant), new Sha256PasswordHashService());
        var first = await service.GetAuditAsync(null, null, "CambioPrecio", null, 0, 2, default);
        var second = await service.GetAuditAsync(null, null, "CambioPrecio", null, 2, 2, default);
        Assert.Equal(ids.OrderByDescending(id => id), first.Concat(second).Select(x => x.Id));
        Assert.All(first.Concat(second), row => Assert.Equal(company, row.EmpresaId));
    }

    [Fact]
    public async Task SupervisorPin_IsHashedAndValidatedForAssignedCompanyOnly()
    {
        var companyId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var tenant = new TenantContextAccessor { IsSystemContext = true, EmpresaId = companyId, UserId = userId };
        await using var db = CreateDb(tenant);
        SeedSupervisor(db, companyId, userId);
        await db.SaveChangesAsync();
        var hasher = new Sha256PasswordHashService();
        var service = new ForensicAuditService(db, new CurrentUserAccessor(tenant), hasher);

        var grant = await service.CreateContextualPinAsync(new(ContextualPinPurpose.CambioPrecio, userId, 10, "483921"), default);
        var stored = await db.ContextualPins.SingleAsync();
        Assert.NotEqual("483921", stored.PinHash);
        Assert.True(hasher.Verify("483921", stored.PinHash).Succeeded);
        var request = new AutorizarAccionRequest { PinId = grant.Id, SupervisorUsuarioId = userId, Pin = "483921" };
        Assert.Equal(userId, await service.AuthorizeActionAsync(ContextualPinPurpose.CambioPrecio, request, default));
        await db.SaveChangesAsync();
        await service.RecordAsync(userId, "CambioPrecio", "Producto", Guid.NewGuid(),
            new { Precio = 4m }, new { Precio = 5m }, "127.0.0.1", default);
        var audit = await db.AuditoriaForense.SingleAsync();
        Assert.Contains("4", audit.ValoresAntesJson);
        Assert.DoesNotContain("483921", audit.ValoresAntesJson + audit.ValoresDespuesJson);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.AuthorizeActionAsync(ContextualPinPurpose.CambioPrecio, request, default));
    }

    [Fact]
    public async Task ManagedSupervisorPin_RequiresCompanyRoleAndNeverStoresPlaintext()
    {
        var company = Guid.NewGuid();
        var supervisor = Guid.NewGuid();
        var tenant = new TenantContextAccessor { IsSystemContext = true, EmpresaId = company, UserId = Guid.NewGuid() };
        await using var db = CreateDb(tenant);
        SeedSupervisor(db, company, supervisor);
        await db.SaveChangesAsync();
        tenant.IsSystemContext = false;
        var hasher = new Sha256PasswordHashService();
        var repository = new EfSecurityUserRepository(db, tenant);
        await Assert.ThrowsAsync<InvalidOperationException>(() => repository.ConfigureSupervisorPinAsync(supervisor, null));
        await repository.ConfigureSupervisorPinAsync(supervisor, hasher.Hash("483921"));
        var pin = await db.EmpresaSupervisorPins.SingleAsync();
        Assert.NotEqual("483921", pin.PinHash);
        Assert.True(hasher.Verify("483921", pin.PinHash).Succeeded);
        Assert.DoesNotContain("483921", (await db.SecurityAuditLogs.SingleAsync()).Detalles!);
        await repository.ConfigureSupervisorPinAsync(supervisor, null);
        var service = new ForensicAuditService(db, new CurrentUserAccessor(tenant), hasher);
        Assert.Single(await service.GetSupervisorsAsync(default));
        tenant.UserId = supervisor;
        var grant = await service.CreateContextualPinAsync(new(ContextualPinPurpose.CambioPrecio, supervisor, 5, "483921"), default);
        var request = new AutorizarAccionRequest { PinId = grant.Id, SupervisorUsuarioId = supervisor, Pin = "483921" };
        Assert.Equal(supervisor, await service.AuthorizeActionAsync(ContextualPinPurpose.CambioPrecio, request, default));
        await db.SaveChangesAsync();
        tenant.EmpresaId = Guid.NewGuid();
        await Assert.ThrowsAsync<InvalidOperationException>(() => repository.ConfigureSupervisorPinAsync(supervisor, hasher.Hash("123456")));
        Assert.Empty(await service.GetSupervisorsAsync(default));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.AuthorizeActionAsync(ContextualPinPurpose.CambioPrecio, request, default));
    }

    [Theory]
    [InlineData(SecurityRoleNames.Administrador)]
    [InlineData(SecurityRoleNames.AdministradorEmpresa)]
    public async Task AdministratorsWithApprovalPermission_CanConfigureAndAuthorize(string roleName)
    {
        var company = Guid.NewGuid();
        var user = Guid.NewGuid();
        var tenant = new TenantContextAccessor { IsSystemContext = true, EmpresaId = company, UserId = Guid.NewGuid() };
        await using var db = CreateDb(tenant);
        SeedSupervisor(db, company, user);
        var role = db.SecurityRoles.Local.Single();
        role.Name = roleName;
        role.NormalizedName = roleName.ToUpperInvariant();
        await db.SaveChangesAsync();
        tenant.IsSystemContext = false;
        var hasher = new Sha256PasswordHashService();
        var repository = new EfSecurityUserRepository(db, tenant);
        var service = new ForensicAuditService(db, new CurrentUserAccessor(tenant), hasher);
        Assert.Empty(await service.GetSupervisorsAsync(default));
        await repository.ConfigureSupervisorPinAsync(user, hasher.Hash("483921"));
        Assert.Equal(user, (await service.GetSupervisorsAsync(default)).Single().Id);
        tenant.UserId = user;
        var grant = await service.CreateContextualPinAsync(new(ContextualPinPurpose.AjusteInventario, user, 10, "483921"), default);
        Assert.Equal(user, await service.AuthorizeActionAsync(ContextualPinPurpose.AjusteInventario,
            new AutorizarAccionRequest { PinId = grant.Id, SupervisorUsuarioId = user, Pin = "483921" }, default));
    }

    [Fact]
    public async Task GeneratedPin_IsStoredOnceAndAuthorizesOnlyAssignedCompany()
    {
        var company = Guid.NewGuid();
        var user = Guid.NewGuid();
        var tenant = new TenantContextAccessor { IsSystemContext = true, EmpresaId = company, UserId = user };
        await using var db = CreateDb(tenant);
        SeedSupervisor(db, company, user);
        await db.SaveChangesAsync();
        tenant.IsSystemContext = false;
        var hasher = new Sha256PasswordHashService();
        var service = new ForensicAuditService(db, new CurrentUserAccessor(tenant), hasher);
        const string pin = "483921";
        var grant = await service.CreateContextualPinAsync(new(ContextualPinPurpose.Anulacion, user, 5, pin), default);
        var stored = await db.ContextualPins.SingleAsync();
        Assert.NotEqual(pin, stored.PinHash);
        Assert.True(hasher.Verify(pin, stored.PinHash).Succeeded);
        var request = new AutorizarAccionRequest { PinId = grant.Id, SupervisorUsuarioId = user, Pin = pin };
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.AuthorizeActionAsync(ContextualPinPurpose.CambioPrecio, request, default));
        Assert.Equal(user, await service.AuthorizeActionAsync(ContextualPinPurpose.Anulacion, request, default));
        await db.SaveChangesAsync();
        tenant.EmpresaId = Guid.NewGuid();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.CreateContextualPinAsync(new(ContextualPinPurpose.Anulacion, user, 5, pin), default));
    }

    [Fact]
    public async Task ContextualPin_RejectsWrongRecipientExpiredAndDifferentCompany()
    {
        var company = Guid.NewGuid(); var supervisor = Guid.NewGuid(); var recipient = Guid.NewGuid();
        var tenant = new TenantContextAccessor { IsSystemContext = true, EmpresaId = company, UserId = supervisor };
        await using var db = CreateDb(tenant);
        SeedSupervisor(db, company, supervisor);
        db.SecurityUsers.Add(new SecurityUserEntity { Id = recipient, EmpresaId = company, PersonaId = Guid.NewGuid(),
            UserName = "operador", DisplayName = "Operador", Email = "operator@example.test", PasswordHash = "hash", IsActive = true });
        db.SecurityUserEmpresas.Add(new SecurityUserEmpresaEntity { SecurityUserId = recipient, EmpresaId = company, IsActive = true });
        await db.SaveChangesAsync();
        var service = new ForensicAuditService(db, new CurrentUserAccessor(tenant), new Sha256PasswordHashService());
        var grant = await service.CreateContextualPinAsync(new(ContextualPinPurpose.AjusteInventario, recipient, 5, "12345678"), default);
        var request = new AutorizarAccionRequest { PinId = grant.Id, SupervisorUsuarioId = supervisor, Pin = "12345678" };
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.AuthorizeActionAsync(ContextualPinPurpose.AjusteInventario, request, default));
        tenant.UserId = recipient;
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.AuthorizeActionAsync(ContextualPinPurpose.CambioPrecio, request, default));
        tenant.EmpresaId = Guid.NewGuid();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.AuthorizeActionAsync(ContextualPinPurpose.AjusteInventario, request, default));
        tenant.EmpresaId = company;
        var row = await db.ContextualPins.SingleAsync(); row.ExpiresAt = DateTimeOffset.UtcNow.AddSeconds(-1); await db.SaveChangesAsync();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.AuthorizeActionAsync(ContextualPinPurpose.AjusteInventario, request, default));
    }

    [Fact]
    public async Task ForensicAudit_RejectsUpdateAndDelete()
    {
        var tenant = new TenantContextAccessor { IsSystemContext = true, EmpresaId = Guid.NewGuid() };
        await using var db = CreateDb(tenant);
        var row = new AuditoriaForenseEntity
        {
            Id = Guid.NewGuid(), EmpresaId = tenant.EmpresaId!.Value, UsuarioEjecutorId = Guid.NewGuid(),
            UsuarioAutorizadorId = Guid.NewGuid(), Accion = "AjusteInventario", Entidad = "Producto",
            CorrelationId = Guid.NewGuid().ToString("N"), FechaUtc = DateTimeOffset.UtcNow
        };
        db.AuditoriaForense.Add(row);
        await db.SaveChangesAsync();
        row.Accion = "Alterado";
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        db.Entry(row).State = EntityState.Deleted;
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task ConsolidatedDashboard_OnlyReturnsActiveExplicitAssignments()
    {
        var companyA = Guid.NewGuid();
        var companyB = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var tenant = new TenantContextAccessor { IsSystemContext = true, EmpresaId = companyA, UserId = userId };
        await using var db = CreateDb(tenant);
        db.EmpresasEmisoras.AddRange(
            new EmpresaEmisoraEntity { Id = companyA, OwnerUserId = userId, IsActive = true, RazonSocial = "Empresa asignada", Ruc = "0910000000001" },
            new EmpresaEmisoraEntity { Id = companyB, OwnerUserId = Guid.NewGuid(), IsActive = true, RazonSocial = "Empresa ajena", Ruc = "0910000000002" });
        db.SecurityUsers.Add(new SecurityUserEntity { Id = userId, EmpresaId = companyA, PersonaId = Guid.NewGuid(), UserName = "contador", DisplayName = "Contador", Email = "contador@example.test", PasswordHash = "hash", IsActive = true });
        db.SecurityUserEmpresas.AddRange(
            new SecurityUserEmpresaEntity { SecurityUserId = userId, EmpresaId = companyA, IsActive = true },
            new SecurityUserEmpresaEntity { SecurityUserId = userId, EmpresaId = companyB, IsActive = false });
        await db.SaveChangesAsync();
        var service = new ForensicAuditService(db, new CurrentUserAccessor(tenant), new Sha256PasswordHashService());

        var rows = await service.GetAssignedCompaniesAsync(default);

        Assert.Single(rows);
        Assert.Equal(companyA, rows[0].EmpresaId);
    }

    private static void SeedSupervisor(TestDeIaDbContext db, Guid empresaId, Guid userId)
    {
        var roleId = Guid.NewGuid();
        db.SecurityUsers.Add(new SecurityUserEntity
        {
            Id = userId, EmpresaId = empresaId, PersonaId = Guid.NewGuid(), UserName = "supervisor",
            DisplayName = "Supervisor de prueba", Email = "supervisor@example.test", PasswordHash = "hash", IsActive = true
        });
        db.SecurityUserEmpresas.Add(new SecurityUserEmpresaEntity { SecurityUserId = userId, EmpresaId = empresaId, IsActive = true });
        db.SecurityRoles.Add(new SecurityRoleEntity { Id = roleId, EmpresaId = empresaId, Name = "Supervisor", NormalizedName = "SUPERVISOR", IsActive = true });
        db.SecurityPermisos.Add(new SecurityPermisoEntity { Id = SecurityPermissions.SeguridadAprobarAcciones, NombrePermiso = "Aprobar acciones", Descripcion = "Aprobar", Modulo = "Seguridad" });
        db.SecurityRolPermisos.Add(new SecurityRolPermisoEntity { RoleId = roleId, PermisoId = SecurityPermissions.SeguridadAprobarAcciones });
        db.SecurityUserRoles.Add(new SecurityUserRoleEntity { UserId = userId, RoleId = roleId });
    }

    private static TestDeIaDbContext CreateDb(ITenantContextAccessor tenant) => new(
        new DbContextOptionsBuilder<TestDeIaDbContext>().UseInMemoryDatabase($"sprint7-{Guid.NewGuid():N}").Options,
        tenant);
}
