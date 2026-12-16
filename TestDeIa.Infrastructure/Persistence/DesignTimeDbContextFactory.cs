using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using TestDeIa.Infrastructure.Persistence.Tenancy;

namespace TestDeIa.Infrastructure.Persistence;

// Model inspection and migration generation must not start the API or connect to production.
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<TestDeIaDbContext>
{
    public TestDeIaDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<TestDeIaDbContext>()
            .UseSqlServer("Server=localhost;Database=EasyMarketDesignTime;Integrated Security=True;TrustServerCertificate=True;")
            .Options;
        return new TestDeIaDbContext(options, new TenantContextAccessor());
    }
}
