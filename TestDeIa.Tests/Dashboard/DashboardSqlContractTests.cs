using Microsoft.EntityFrameworkCore;
using TestDeIa.Infrastructure.Adapters.Out.Dashboard;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Infrastructure.Persistence.Tenancy;

namespace TestDeIa.Tests.Dashboard;

public sealed class DashboardSqlContractTests
{
    [Fact]
    public async Task SqlPathRejectsEmptyCompanyAndInvalidPeriodBeforeOpeningConnection()
    {
        var tenant = new TenantContextAccessor { EmpresaId = Guid.NewGuid() };
        await using var db = new TestDeIaDbContext(new DbContextOptionsBuilder<TestDeIaDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options, tenant);
        var repo = new EfDashboardAnalyticsRepository(db);
        var now = DateTimeOffset.UtcNow;
        await Assert.ThrowsAsync<ArgumentException>(() => repo.GetGerencialSqlAsync(Guid.Empty, now, now.AddDays(1), true, false, 30, default));
        await Assert.ThrowsAsync<ArgumentException>(() => repo.GetGerencialSqlAsync(tenant.EmpresaId!.Value, now, now, true, false, 30, default));
    }

    [Fact]
    public void VersionedSqlIsEmbeddedForMigration()
    {
        using var sql = typeof(EfDashboardAnalyticsRepository).Assembly
            .GetManifestResourceStream("TestDeIa.Infrastructure.DashboardGerencialV1.sql");
        Assert.NotNull(sql);
        using var reader = new StreamReader(sql);
        var text = reader.ReadToEnd();
        Assert.Contains("CREATE OR ALTER PROCEDURE dbo.DashboardGerencialV1", text);
        Assert.Contains("EmpresaId requerido", text);
    }

    [Fact]
    public async Task SqlPathRejectsAnotherCompanyAndPlatformOwner()
    {
        var tenant = new TenantContextAccessor { EmpresaId = Guid.NewGuid() };
        await using var db = new TestDeIaDbContext(new DbContextOptionsBuilder<TestDeIaDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options, tenant);
        var repo = new EfDashboardAnalyticsRepository(db, tenant);
        var now = DateTimeOffset.UtcNow;
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => repo.GetGerencialSqlAsync(Guid.NewGuid(), now, now.AddDays(1), true, false, 30, default));
        tenant.IsPlatformOwner = true;
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => repo.GetGerencialSqlAsync(tenant.EmpresaId!.Value, now, now.AddDays(1), true, false, 30, default));
    }

    [Fact]
    public async Task WidgetSqlRejectsInvalidTenantAndPeriodBeforeOpeningConnection()
    {
        var tenant = new TenantContextAccessor { EmpresaId = Guid.NewGuid() };
        await using var db = new TestDeIaDbContext(new DbContextOptionsBuilder<TestDeIaDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options, tenant);
        var repo = new EfDashboardAnalyticsRepository(db, tenant);
        var now = DateTimeOffset.UtcNow;
        await Assert.ThrowsAsync<ArgumentException>(() => repo.GetWidgetSqlAsync(Guid.Empty, now, now.AddDays(1), false, 30, default));
        await Assert.ThrowsAsync<ArgumentException>(() => repo.GetWidgetSqlAsync(tenant.EmpresaId!.Value, now, now, true, 30, default));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => repo.GetWidgetSqlAsync(Guid.NewGuid(), now, now.AddDays(1), true, 30, default));
        tenant.IsPlatformOwner = true;
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => repo.GetWidgetSqlAsync(tenant.EmpresaId!.Value, now, now.AddDays(1), false, 30, default));
    }

    [Fact]
    public void WidgetProcedureIsVersionedAndSeparatesHistoryFromCommercialQueries()
    {
        using var sql = typeof(EfDashboardAnalyticsRepository).Assembly
            .GetManifestResourceStream("TestDeIa.Infrastructure.DashboardWidgetsV1.sql");
        Assert.NotNull(sql);
        using var reader = new StreamReader(sql);
        var text = reader.ReadToEnd();
        Assert.Contains("CREATE OR ALTER PROCEDURE dbo.DashboardWidgetsV1", text);
        Assert.Contains("@EmpresaId IS NULL", text);
        var commercialEnd = text.IndexOf("        RETURN;", StringComparison.Ordinal);
        var history = text.IndexOf("DECLARE @HistDesde", StringComparison.Ordinal);
        Assert.True(commercialEnd > 0 && history > commercialEnd);
        Assert.DoesNotContain("KardexMovimientos", text[..commercialEnd]);
    }

    [Fact]
    public void WidgetMigrationIsDiscoverableWithoutConnectingToSqlServer()
    {
        var tenant = new TenantContextAccessor();
        using var db = new TestDeIaDbContext(new DbContextOptionsBuilder<TestDeIaDbContext>()
            .UseSqlServer("Server=localhost;Database=MetadataOnly;Integrated Security=true;TrustServerCertificate=true").Options, tenant);
        Assert.Contains("20261228060000_DashboardWidgetsV1", db.Database.GetMigrations());
    }
}
