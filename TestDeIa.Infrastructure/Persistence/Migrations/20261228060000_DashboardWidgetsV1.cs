using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace TestDeIa.Infrastructure.Persistence.Migrations;

[DbContext(typeof(TestDeIaDbContext))]
[Migration("20261228060000_DashboardWidgetsV1")]
public sealed class DashboardWidgetsV1 : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        using var stream = typeof(DashboardWidgetsV1).Assembly
            .GetManifestResourceStream("TestDeIa.Infrastructure.DashboardWidgetsV1.sql")
            ?? throw new InvalidOperationException("Recurso SQL del dashboard no disponible.");
        using var reader = new StreamReader(stream);
        migrationBuilder.Sql("EXEC(N'" + reader.ReadToEnd().Replace("'", "''", StringComparison.Ordinal) + "');");
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("DROP PROCEDURE IF EXISTS dbo.DashboardWidgetsV1;");
}
