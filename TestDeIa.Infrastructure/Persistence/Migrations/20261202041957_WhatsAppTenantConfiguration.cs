using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TestDeIa.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class WhatsAppTenantConfiguration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "IdempotencyKey",
                table: "WhatsAppNotificacionesLog",
                type: "nvarchar(140)",
                maxLength: 140,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Intentos",
                table: "WhatsAppNotificacionesLog",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AlterColumn<string>(
                name: "WhatsAppApiToken",
                table: "EmpresaConfiguracionServicios",
                type: "nvarchar(2048)",
                maxLength: 2048,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(600)",
                oldMaxLength: 600,
                oldNullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WhatsAppComprobanteTemplateName",
                table: "EmpresaConfiguracionServicios",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "WhatsAppHabilitado",
                table: "EmpresaConfiguracionServicios",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "WhatsAppHabilitadoDesde",
                table: "EmpresaConfiguracionServicios",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WhatsAppRecordatorioTemplateName",
                table: "EmpresaConfiguracionServicios",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_WhatsAppNotificacionesLog_IdempotencyKey",
                table: "WhatsAppNotificacionesLog",
                column: "IdempotencyKey",
                unique: true,
                filter: "[IdempotencyKey] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_WhatsAppNotificacionesLog_IdempotencyKey",
                table: "WhatsAppNotificacionesLog");

            migrationBuilder.DropColumn(
                name: "IdempotencyKey",
                table: "WhatsAppNotificacionesLog");

            migrationBuilder.DropColumn(
                name: "Intentos",
                table: "WhatsAppNotificacionesLog");

            migrationBuilder.DropColumn(
                name: "WhatsAppComprobanteTemplateName",
                table: "EmpresaConfiguracionServicios");

            migrationBuilder.DropColumn(
                name: "WhatsAppHabilitado",
                table: "EmpresaConfiguracionServicios");

            migrationBuilder.DropColumn(
                name: "WhatsAppHabilitadoDesde",
                table: "EmpresaConfiguracionServicios");

            migrationBuilder.DropColumn(
                name: "WhatsAppRecordatorioTemplateName",
                table: "EmpresaConfiguracionServicios");

            migrationBuilder.AlterColumn<string>(
                name: "WhatsAppApiToken",
                table: "EmpresaConfiguracionServicios",
                type: "nvarchar(600)",
                maxLength: 600,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(2048)",
                oldMaxLength: 2048,
                oldNullable: true);
        }
    }
}
