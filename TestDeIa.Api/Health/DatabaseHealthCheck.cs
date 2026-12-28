using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using TestDeIa.Infrastructure.Persistence;

namespace TestDeIa.Api.Health;

public sealed class DatabaseHealthCheck(TestDeIaDbContext dbContext, IConfiguration configuration) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var canConnect = await dbContext.Database.CanConnectAsync(cancellationToken);
            if (canConnect && configuration.GetValue<bool>("DashboardSql:Enabled"))
            {
                await dbContext.Database.OpenConnectionAsync(cancellationToken);
                try
                {
                    await using var command = dbContext.Database.GetDbConnection().CreateCommand();
                    command.CommandText = "SELECT CASE WHEN OBJECT_ID(N'dbo.DashboardGerencialV1', N'P') IS NOT NULL AND HAS_PERMS_BY_NAME(N'dbo.DashboardGerencialV1', N'OBJECT', N'EXECUTE') = 1 THEN 1 ELSE 0 END";
                    command.CommandTimeout = 10;
                    if (Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken)) != 1)
                        return HealthCheckResult.Unhealthy("El procedimiento del dashboard no está disponible para la API.");
                }
                finally { await dbContext.Database.CloseConnectionAsync(); }
            }
            return canConnect
                ? HealthCheckResult.Healthy("SQL Server disponible.")
                : HealthCheckResult.Unhealthy("SQL Server no responde.");
        }
        catch (Exception exception)
        {
            return HealthCheckResult.Unhealthy("SQL Server no responde.", exception);
        }
    }
}
