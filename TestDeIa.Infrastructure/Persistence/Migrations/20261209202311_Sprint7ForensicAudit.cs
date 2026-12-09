using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace TestDeIa.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Sprint7ForensicAudit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "SecurityUserEmpresas",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.CreateTable(
                name: "AuditoriaForense",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmpresaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UsuarioEjecutorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UsuarioAutorizadorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Accion = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Entidad = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    EntidadId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ValoresAntesJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ValoresDespuesJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    DireccionIp = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: true),
                    CorrelationId = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                    FechaUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuditoriaForense", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "EmpresaAuditoriaConfiguraciones",
                columns: table => new
                {
                    EmpresaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DescuentoMaximoSinAprobacion = table.Column<decimal>(type: "decimal(9,4)", precision: 9, scale: 4, nullable: false, defaultValue: 10m),
                    RequerirPinParaCambioPrecio = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    RequerirPinParaAjusteInventario = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    RequerirPinParaAnulacion = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EmpresaAuditoriaConfiguraciones", x => x.EmpresaId);
                });

            migrationBuilder.CreateTable(
                name: "EmpresaSupervisorPins",
                columns: table => new
                {
                    EmpresaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UsuarioSupervisorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PinHash = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: false),
                    CreadoAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ActualizadoAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EmpresaSupervisorPins", x => new { x.EmpresaId, x.UsuarioSupervisorId });
                });

            migrationBuilder.InsertData(
                table: "SecurityPermisos",
                columns: new[] { "Id", "Descripcion", "Modulo", "NombrePermiso" },
                values: new object[,]
                {
                    { "auditoria.forense.consultar", "Consulta la bitácora forense inmutable de la empresa.", "Seguridad", "auditoria.forense.consultar" },
                    { "contabilidad.consolidada", "Panel multiempresa para estudio contable con empresas asignadas.", "Contabilidad", "contabilidad.consolidada" },
                    { "seguridad.aprobar-acciones", "Autorizar acciones sensibles mediante PIN de supervisor.", "Seguridad", "seguridad.aprobar-acciones" }
                });

            migrationBuilder.UpdateData(
                table: "SecurityUserEmpresas",
                keyColumns: new[] { "EmpresaId", "SecurityUserId" },
                keyValues: new object[] { new Guid("22222222-2222-2222-2222-222222222222"), new Guid("11111111-1111-1111-1111-111111111111") },
                column: "IsActive",
                value: true);

            migrationBuilder.InsertData(
                table: "SecurityRolPermisos",
                columns: new[] { "PermisoId", "RoleId" },
                values: new object[,]
                {
                    { "auditoria.forense.consultar", new Guid("19d227e4-c5c9-4b18-9525-d0bdcfe7f917") },
                    { "contabilidad.consolidada", new Guid("19d227e4-c5c9-4b18-9525-d0bdcfe7f917") },
                    { "seguridad.aprobar-acciones", new Guid("19d227e4-c5c9-4b18-9525-d0bdcfe7f917") },
                    { "auditoria.forense.consultar", new Guid("22222222-2222-2222-2222-222222222222") },
                    { "contabilidad.consolidada", new Guid("22222222-2222-2222-2222-222222222222") },
                    { "seguridad.aprobar-acciones", new Guid("22222222-2222-2222-2222-222222222222") },
                    { "auditoria.forense.consultar", new Guid("66666666-6666-6666-6666-666666666666") },
                    { "contabilidad.consolidada", new Guid("66666666-6666-6666-6666-666666666666") },
                    { "auditoria.forense.consultar", new Guid("77777777-7777-7777-7777-777777777777") },
                    { "contabilidad.consolidada", new Guid("77777777-7777-7777-7777-777777777777") },
                    { "seguridad.aprobar-acciones", new Guid("77777777-7777-7777-7777-777777777777") },
                    { "auditoria.forense.consultar", new Guid("99999999-9999-4999-8999-999999999999") },
                    { "contabilidad.consolidada", new Guid("99999999-9999-4999-8999-999999999999") },
                    { "seguridad.aprobar-acciones", new Guid("99999999-9999-4999-8999-999999999999") }
                });

            migrationBuilder.CreateIndex(
                name: "IX_AuditoriaForense_EmpresaId_Accion_FechaUtc",
                table: "AuditoriaForense",
                columns: new[] { "EmpresaId", "Accion", "FechaUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditoriaForense_EmpresaId_FechaUtc",
                table: "AuditoriaForense",
                columns: new[] { "EmpresaId", "FechaUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_EmpresaSupervisorPins_EmpresaId_UsuarioSupervisorId",
                table: "EmpresaSupervisorPins",
                columns: new[] { "EmpresaId", "UsuarioSupervisorId" },
                unique: true);

            migrationBuilder.Sql(@"CREATE TRIGGER dbo.TR_AuditoriaForense_AppendOnly ON dbo.AuditoriaForense
INSTEAD OF UPDATE, DELETE
AS
BEGIN
    SET NOCOUNT ON;
    THROW 51000, 'AuditoriaForense is append-only.', 1;
END;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS dbo.TR_AuditoriaForense_AppendOnly;");
            migrationBuilder.DropTable(
                name: "AuditoriaForense");

            migrationBuilder.DropTable(
                name: "EmpresaAuditoriaConfiguraciones");

            migrationBuilder.DropTable(
                name: "EmpresaSupervisorPins");

            migrationBuilder.DeleteData(
                table: "SecurityRolPermisos",
                keyColumns: new[] { "PermisoId", "RoleId" },
                keyValues: new object[] { "auditoria.forense.consultar", new Guid("19d227e4-c5c9-4b18-9525-d0bdcfe7f917") });

            migrationBuilder.DeleteData(
                table: "SecurityRolPermisos",
                keyColumns: new[] { "PermisoId", "RoleId" },
                keyValues: new object[] { "contabilidad.consolidada", new Guid("19d227e4-c5c9-4b18-9525-d0bdcfe7f917") });

            migrationBuilder.DeleteData(
                table: "SecurityRolPermisos",
                keyColumns: new[] { "PermisoId", "RoleId" },
                keyValues: new object[] { "seguridad.aprobar-acciones", new Guid("19d227e4-c5c9-4b18-9525-d0bdcfe7f917") });

            migrationBuilder.DeleteData(
                table: "SecurityRolPermisos",
                keyColumns: new[] { "PermisoId", "RoleId" },
                keyValues: new object[] { "auditoria.forense.consultar", new Guid("22222222-2222-2222-2222-222222222222") });

            migrationBuilder.DeleteData(
                table: "SecurityRolPermisos",
                keyColumns: new[] { "PermisoId", "RoleId" },
                keyValues: new object[] { "contabilidad.consolidada", new Guid("22222222-2222-2222-2222-222222222222") });

            migrationBuilder.DeleteData(
                table: "SecurityRolPermisos",
                keyColumns: new[] { "PermisoId", "RoleId" },
                keyValues: new object[] { "seguridad.aprobar-acciones", new Guid("22222222-2222-2222-2222-222222222222") });

            migrationBuilder.DeleteData(
                table: "SecurityRolPermisos",
                keyColumns: new[] { "PermisoId", "RoleId" },
                keyValues: new object[] { "auditoria.forense.consultar", new Guid("66666666-6666-6666-6666-666666666666") });

            migrationBuilder.DeleteData(
                table: "SecurityRolPermisos",
                keyColumns: new[] { "PermisoId", "RoleId" },
                keyValues: new object[] { "contabilidad.consolidada", new Guid("66666666-6666-6666-6666-666666666666") });

            migrationBuilder.DeleteData(
                table: "SecurityRolPermisos",
                keyColumns: new[] { "PermisoId", "RoleId" },
                keyValues: new object[] { "auditoria.forense.consultar", new Guid("77777777-7777-7777-7777-777777777777") });

            migrationBuilder.DeleteData(
                table: "SecurityRolPermisos",
                keyColumns: new[] { "PermisoId", "RoleId" },
                keyValues: new object[] { "contabilidad.consolidada", new Guid("77777777-7777-7777-7777-777777777777") });

            migrationBuilder.DeleteData(
                table: "SecurityRolPermisos",
                keyColumns: new[] { "PermisoId", "RoleId" },
                keyValues: new object[] { "seguridad.aprobar-acciones", new Guid("77777777-7777-7777-7777-777777777777") });

            migrationBuilder.DeleteData(
                table: "SecurityRolPermisos",
                keyColumns: new[] { "PermisoId", "RoleId" },
                keyValues: new object[] { "auditoria.forense.consultar", new Guid("99999999-9999-4999-8999-999999999999") });

            migrationBuilder.DeleteData(
                table: "SecurityRolPermisos",
                keyColumns: new[] { "PermisoId", "RoleId" },
                keyValues: new object[] { "contabilidad.consolidada", new Guid("99999999-9999-4999-8999-999999999999") });

            migrationBuilder.DeleteData(
                table: "SecurityRolPermisos",
                keyColumns: new[] { "PermisoId", "RoleId" },
                keyValues: new object[] { "seguridad.aprobar-acciones", new Guid("99999999-9999-4999-8999-999999999999") });

            migrationBuilder.DeleteData(
                table: "SecurityPermisos",
                keyColumn: "Id",
                keyValue: "auditoria.forense.consultar");

            migrationBuilder.DeleteData(
                table: "SecurityPermisos",
                keyColumn: "Id",
                keyValue: "contabilidad.consolidada");

            migrationBuilder.DeleteData(
                table: "SecurityPermisos",
                keyColumn: "Id",
                keyValue: "seguridad.aprobar-acciones");

            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "SecurityUserEmpresas");
        }
    }
}
