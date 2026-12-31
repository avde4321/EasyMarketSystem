using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using TestDeIa.Infrastructure.Persistence;

namespace TestDeIa.Api.Configuration;

internal static class DashboardMigrationInstaller
{
    private const string Previous = "20261228054135_DashboardGerencialStoredProcedureV1";
    private const string Target = "20261228060000_DashboardWidgetsV1";

    public static async Task RunAsync(TestDeIaDbContext db, IConfiguration configuration)
    {
        if (!configuration.GetValue<bool>("DashboardSql:Enabled"))
            throw new InvalidOperationException("La ruta SQL del dashboard no está habilitada.");

        // No aplicar otras migraciones implícitamente ni retroceder una base más nueva.
        var pending = (await db.Database.GetPendingMigrationsAsync()).ToArray();
        if (pending.Any(m => m != Target && m != Previous))
            throw new InvalidOperationException("Hay migraciones pendientes ajenas al dashboard.");
        if (pending.Contains(Target))
            await db.GetService<IMigrator>().MigrateAsync(Target);

        if (!(await db.Database.GetAppliedMigrationsAsync()).Contains(Target))
            throw new InvalidOperationException("No consta la migración del dashboard.");

        await db.Database.OpenConnectionAsync();
        try
        {
            await using var command = db.Database.GetDbConnection().CreateCommand();
            command.CommandText = "SELECT CASE WHEN OBJECT_ID(N'dbo.DashboardGerencialV1', N'P') IS NOT NULL AND OBJECT_ID(N'dbo.DashboardWidgetsV1', N'P') IS NOT NULL THEN 1 ELSE 0 END";
            command.CommandTimeout = 30;
            if (Convert.ToInt32(await command.ExecuteScalarAsync()) != 1)
                throw new InvalidOperationException("No existe el procedimiento esperado.");
        }
        finally { await db.Database.CloseConnectionAsync(); }
        Console.WriteLine("Migraciones y procedimientos del dashboard verificados. Ruta SQL habilitada.");
    }
}
