using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace TestDeIa.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class GranularProformaPermissions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "SecurityPermisos",
                columns: new[] { "Id", "Descripcion", "Modulo", "NombrePermiso" },
                values: new object[,]
                {
                    { "proformas.anular", "Anular proformas pendientes.", "Proformas", "proformas.anular" },
                    { "proformas.consultar", "Consultar proformas y descargar sus documentos.", "Proformas", "proformas.consultar" },
                    { "proformas.crear", "Crear proformas.", "Proformas", "proformas.crear" },
                    { "proformas.editar", "Editar proformas pendientes.", "Proformas", "proformas.editar" }
                });

            migrationBuilder.InsertData(
                table: "SecurityRolPermisos",
                columns: new[] { "PermisoId", "RoleId" },
                values: new object[,]
                {
                    { "proformas.anular", new Guid("19d227e4-c5c9-4b18-9525-d0bdcfe7f917") },
                    { "proformas.consultar", new Guid("19d227e4-c5c9-4b18-9525-d0bdcfe7f917") },
                    { "proformas.crear", new Guid("19d227e4-c5c9-4b18-9525-d0bdcfe7f917") },
                    { "proformas.editar", new Guid("19d227e4-c5c9-4b18-9525-d0bdcfe7f917") },
                    { "proformas.anular", new Guid("22222222-2222-2222-2222-222222222222") },
                    { "proformas.consultar", new Guid("22222222-2222-2222-2222-222222222222") },
                    { "proformas.crear", new Guid("22222222-2222-2222-2222-222222222222") },
                    { "proformas.editar", new Guid("22222222-2222-2222-2222-222222222222") },
                    { "proformas.anular", new Guid("44444444-4444-4444-4444-444444444444") },
                    { "proformas.consultar", new Guid("44444444-4444-4444-4444-444444444444") },
                    { "proformas.crear", new Guid("44444444-4444-4444-4444-444444444444") },
                    { "proformas.editar", new Guid("44444444-4444-4444-4444-444444444444") },
                    { "proformas.anular", new Guid("77777777-7777-7777-7777-777777777777") },
                    { "proformas.consultar", new Guid("77777777-7777-7777-7777-777777777777") },
                    { "proformas.crear", new Guid("77777777-7777-7777-7777-777777777777") },
                    { "proformas.editar", new Guid("77777777-7777-7777-7777-777777777777") },
                    { "proformas.anular", new Guid("88888888-8888-8888-8888-888888888888") },
                    { "proformas.consultar", new Guid("88888888-8888-8888-8888-888888888888") },
                    { "proformas.crear", new Guid("88888888-8888-8888-8888-888888888888") },
                    { "proformas.editar", new Guid("88888888-8888-8888-8888-888888888888") },
                    { "proformas.anular", new Guid("99999999-9999-4999-8999-999999999999") },
                    { "proformas.consultar", new Guid("99999999-9999-4999-8999-999999999999") },
                    { "proformas.crear", new Guid("99999999-9999-4999-8999-999999999999") },
                    { "proformas.editar", new Guid("99999999-9999-4999-8999-999999999999") }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "SecurityRolPermisos",
                keyColumns: new[] { "PermisoId", "RoleId" },
                keyValues: new object[] { "proformas.anular", new Guid("19d227e4-c5c9-4b18-9525-d0bdcfe7f917") });

            migrationBuilder.DeleteData(
                table: "SecurityRolPermisos",
                keyColumns: new[] { "PermisoId", "RoleId" },
                keyValues: new object[] { "proformas.consultar", new Guid("19d227e4-c5c9-4b18-9525-d0bdcfe7f917") });

            migrationBuilder.DeleteData(
                table: "SecurityRolPermisos",
                keyColumns: new[] { "PermisoId", "RoleId" },
                keyValues: new object[] { "proformas.crear", new Guid("19d227e4-c5c9-4b18-9525-d0bdcfe7f917") });

            migrationBuilder.DeleteData(
                table: "SecurityRolPermisos",
                keyColumns: new[] { "PermisoId", "RoleId" },
                keyValues: new object[] { "proformas.editar", new Guid("19d227e4-c5c9-4b18-9525-d0bdcfe7f917") });

            migrationBuilder.DeleteData(
                table: "SecurityRolPermisos",
                keyColumns: new[] { "PermisoId", "RoleId" },
                keyValues: new object[] { "proformas.anular", new Guid("22222222-2222-2222-2222-222222222222") });

            migrationBuilder.DeleteData(
                table: "SecurityRolPermisos",
                keyColumns: new[] { "PermisoId", "RoleId" },
                keyValues: new object[] { "proformas.consultar", new Guid("22222222-2222-2222-2222-222222222222") });

            migrationBuilder.DeleteData(
                table: "SecurityRolPermisos",
                keyColumns: new[] { "PermisoId", "RoleId" },
                keyValues: new object[] { "proformas.crear", new Guid("22222222-2222-2222-2222-222222222222") });

            migrationBuilder.DeleteData(
                table: "SecurityRolPermisos",
                keyColumns: new[] { "PermisoId", "RoleId" },
                keyValues: new object[] { "proformas.editar", new Guid("22222222-2222-2222-2222-222222222222") });

            migrationBuilder.DeleteData(
                table: "SecurityRolPermisos",
                keyColumns: new[] { "PermisoId", "RoleId" },
                keyValues: new object[] { "proformas.anular", new Guid("44444444-4444-4444-4444-444444444444") });

            migrationBuilder.DeleteData(
                table: "SecurityRolPermisos",
                keyColumns: new[] { "PermisoId", "RoleId" },
                keyValues: new object[] { "proformas.consultar", new Guid("44444444-4444-4444-4444-444444444444") });

            migrationBuilder.DeleteData(
                table: "SecurityRolPermisos",
                keyColumns: new[] { "PermisoId", "RoleId" },
                keyValues: new object[] { "proformas.crear", new Guid("44444444-4444-4444-4444-444444444444") });

            migrationBuilder.DeleteData(
                table: "SecurityRolPermisos",
                keyColumns: new[] { "PermisoId", "RoleId" },
                keyValues: new object[] { "proformas.editar", new Guid("44444444-4444-4444-4444-444444444444") });

            migrationBuilder.DeleteData(
                table: "SecurityRolPermisos",
                keyColumns: new[] { "PermisoId", "RoleId" },
                keyValues: new object[] { "proformas.anular", new Guid("77777777-7777-7777-7777-777777777777") });

            migrationBuilder.DeleteData(
                table: "SecurityRolPermisos",
                keyColumns: new[] { "PermisoId", "RoleId" },
                keyValues: new object[] { "proformas.consultar", new Guid("77777777-7777-7777-7777-777777777777") });

            migrationBuilder.DeleteData(
                table: "SecurityRolPermisos",
                keyColumns: new[] { "PermisoId", "RoleId" },
                keyValues: new object[] { "proformas.crear", new Guid("77777777-7777-7777-7777-777777777777") });

            migrationBuilder.DeleteData(
                table: "SecurityRolPermisos",
                keyColumns: new[] { "PermisoId", "RoleId" },
                keyValues: new object[] { "proformas.editar", new Guid("77777777-7777-7777-7777-777777777777") });

            migrationBuilder.DeleteData(
                table: "SecurityRolPermisos",
                keyColumns: new[] { "PermisoId", "RoleId" },
                keyValues: new object[] { "proformas.anular", new Guid("88888888-8888-8888-8888-888888888888") });

            migrationBuilder.DeleteData(
                table: "SecurityRolPermisos",
                keyColumns: new[] { "PermisoId", "RoleId" },
                keyValues: new object[] { "proformas.consultar", new Guid("88888888-8888-8888-8888-888888888888") });

            migrationBuilder.DeleteData(
                table: "SecurityRolPermisos",
                keyColumns: new[] { "PermisoId", "RoleId" },
                keyValues: new object[] { "proformas.crear", new Guid("88888888-8888-8888-8888-888888888888") });

            migrationBuilder.DeleteData(
                table: "SecurityRolPermisos",
                keyColumns: new[] { "PermisoId", "RoleId" },
                keyValues: new object[] { "proformas.editar", new Guid("88888888-8888-8888-8888-888888888888") });

            migrationBuilder.DeleteData(
                table: "SecurityRolPermisos",
                keyColumns: new[] { "PermisoId", "RoleId" },
                keyValues: new object[] { "proformas.anular", new Guid("99999999-9999-4999-8999-999999999999") });

            migrationBuilder.DeleteData(
                table: "SecurityRolPermisos",
                keyColumns: new[] { "PermisoId", "RoleId" },
                keyValues: new object[] { "proformas.consultar", new Guid("99999999-9999-4999-8999-999999999999") });

            migrationBuilder.DeleteData(
                table: "SecurityRolPermisos",
                keyColumns: new[] { "PermisoId", "RoleId" },
                keyValues: new object[] { "proformas.crear", new Guid("99999999-9999-4999-8999-999999999999") });

            migrationBuilder.DeleteData(
                table: "SecurityRolPermisos",
                keyColumns: new[] { "PermisoId", "RoleId" },
                keyValues: new object[] { "proformas.editar", new Guid("99999999-9999-4999-8999-999999999999") });

            migrationBuilder.DeleteData(
                table: "SecurityPermisos",
                keyColumn: "Id",
                keyValue: "proformas.anular");

            migrationBuilder.DeleteData(
                table: "SecurityPermisos",
                keyColumn: "Id",
                keyValue: "proformas.consultar");

            migrationBuilder.DeleteData(
                table: "SecurityPermisos",
                keyColumn: "Id",
                keyValue: "proformas.crear");

            migrationBuilder.DeleteData(
                table: "SecurityPermisos",
                keyColumn: "Id",
                keyValue: "proformas.editar");
        }
    }
}
