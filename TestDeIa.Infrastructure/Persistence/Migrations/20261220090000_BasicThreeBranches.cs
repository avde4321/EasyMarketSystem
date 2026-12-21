using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TestDeIa.Infrastructure.Persistence.Migrations;

[DbContext(typeof(TestDeIaDbContext))]
[Migration("20261220090000_BasicThreeBranches")]
public sealed class BasicThreeBranches : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("UPDATE [SaasPlanes] SET [LimiteSucursales] = 3 WHERE [Id] = 1;");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("UPDATE [SaasPlanes] SET [LimiteSucursales] = 1 WHERE [Id] = 1;");
}
