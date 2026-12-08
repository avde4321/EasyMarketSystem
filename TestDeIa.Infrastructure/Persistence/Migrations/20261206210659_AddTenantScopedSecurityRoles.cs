using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TestDeIa.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTenantScopedSecurityRoles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_SecurityRoles_NormalizedName",
                table: "SecurityRoles");

            migrationBuilder.AddColumn<Guid>(
                name: "EmpresaId",
                table: "SecurityRoles",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.InsertData(
                table: "SecurityPermisos",
                columns: new[] { "Id", "Descripcion", "Modulo", "NombrePermiso" },
                values: new object[] { "proformas.convertir", "Convertir proformas a facturas desde el POS.", "Ventas", "proformas.convertir" });

            migrationBuilder.UpdateData(
                table: "SecurityRoles",
                keyColumn: "Id",
                keyValue: new Guid("19d227e4-c5c9-4b18-9525-d0bdcfe7f917"),
                column: "EmpresaId",
                value: null);

            migrationBuilder.UpdateData(
                table: "SecurityRoles",
                keyColumn: "Id",
                keyValue: new Guid("22222222-2222-2222-2222-222222222222"),
                column: "EmpresaId",
                value: null);

            migrationBuilder.UpdateData(
                table: "SecurityRoles",
                keyColumn: "Id",
                keyValue: new Guid("44444444-4444-4444-4444-444444444444"),
                column: "EmpresaId",
                value: null);

            migrationBuilder.UpdateData(
                table: "SecurityRoles",
                keyColumn: "Id",
                keyValue: new Guid("55555555-5555-5555-5555-555555555555"),
                column: "EmpresaId",
                value: null);

            migrationBuilder.UpdateData(
                table: "SecurityRoles",
                keyColumn: "Id",
                keyValue: new Guid("66666666-6666-6666-6666-666666666666"),
                column: "EmpresaId",
                value: null);

            migrationBuilder.UpdateData(
                table: "SecurityRoles",
                keyColumn: "Id",
                keyValue: new Guid("77777777-7777-7777-7777-777777777777"),
                column: "EmpresaId",
                value: null);

            migrationBuilder.UpdateData(
                table: "SecurityRoles",
                keyColumn: "Id",
                keyValue: new Guid("88888888-8888-8888-8888-888888888888"),
                column: "EmpresaId",
                value: null);

            migrationBuilder.UpdateData(
                table: "SecurityRoles",
                keyColumn: "Id",
                keyValue: new Guid("99999999-9999-4999-8999-999999999999"),
                column: "EmpresaId",
                value: null);

            migrationBuilder.InsertData(
                table: "SecurityRolPermisos",
                columns: new[] { "PermisoId", "RoleId" },
                values: new object[] { "proformas.convertir", new Guid("44444444-4444-4444-4444-444444444444") });

            migrationBuilder.CreateIndex(
                name: "IX_SecurityRoles_EmpresaId_NormalizedName",
                table: "SecurityRoles",
                columns: new[] { "EmpresaId", "NormalizedName" },
                unique: true,
                filter: "[EmpresaId] IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_SecurityRoles_EmpresasEmisoras_EmpresaId",
                table: "SecurityRoles",
                column: "EmpresaId",
                principalTable: "EmpresasEmisoras",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_SecurityRoles_EmpresasEmisoras_EmpresaId",
                table: "SecurityRoles");

            migrationBuilder.DropIndex(
                name: "IX_SecurityRoles_EmpresaId_NormalizedName",
                table: "SecurityRoles");

            migrationBuilder.DeleteData(
                table: "SecurityRolPermisos",
                keyColumns: new[] { "PermisoId", "RoleId" },
                keyValues: new object[] { "proformas.convertir", new Guid("44444444-4444-4444-4444-444444444444") });

            migrationBuilder.DeleteData(
                table: "SecurityPermisos",
                keyColumn: "Id",
                keyValue: "proformas.convertir");

            migrationBuilder.DropColumn(
                name: "EmpresaId",
                table: "SecurityRoles");

            migrationBuilder.CreateIndex(
                name: "IX_SecurityRoles_NormalizedName",
                table: "SecurityRoles",
                column: "NormalizedName",
                unique: true);
        }
    }
}
