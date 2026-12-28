using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TestDeIa.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DashboardGerencialStoredProcedureV1 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            using var stream = typeof(DashboardGerencialStoredProcedureV1).Assembly
                .GetManifestResourceStream("TestDeIa.Infrastructure.DashboardGerencialV1.sql")
                ?? throw new InvalidOperationException("Recurso SQL de la migración no disponible.");
            using var reader = new StreamReader(stream);
            // EXEC permite que CREATE OR ALTER sea la primera instrucción incluso en
            // scripts idempotentes EF. El recurso es DDL estático, sin datos de usuario.
            migrationBuilder.Sql("EXEC(N'" + reader.ReadToEnd().Replace("'", "''", StringComparison.Ordinal) + "');");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP PROCEDURE IF EXISTS dbo.DashboardGerencialV1;");
        }
    }
}
