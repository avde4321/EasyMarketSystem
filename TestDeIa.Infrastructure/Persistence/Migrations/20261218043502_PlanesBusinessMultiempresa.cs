using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TestDeIa.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PlanesBusinessMultiempresa : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "SuscripcionPrincipalId",
                table: "SaasSuscripciones",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "PermiteMultiempresa",
                table: "SaasPlanes",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.UpdateData(
                table: "SaasPlanes",
                keyColumn: "Id",
                keyValue: 1,
                column: "PermiteMultiempresa",
                value: false);

            migrationBuilder.UpdateData(
                table: "SaasPlanes",
                keyColumn: "Id",
                keyValue: 2,
                columns: new[] { "Nombre", "PermiteMultiempresa", "PrecioMensual" },
                values: new object[] { "Business", true, 89.99m });

            migrationBuilder.UpdateData(
                table: "SaasPlanes",
                keyColumn: "Id",
                keyValue: 3,
                column: "PermiteMultiempresa",
                value: false);

            migrationBuilder.UpdateData(
                table: "SaasSuscripciones",
                keyColumn: "Id",
                keyValue: new Guid("33333333-3333-3333-3333-333333333333"),
                column: "SuscripcionPrincipalId",
                value: null);

            migrationBuilder.CreateIndex(
                name: "IX_SaasSuscripciones_SuscripcionPrincipalId",
                table: "SaasSuscripciones",
                column: "SuscripcionPrincipalId");

            migrationBuilder.AddForeignKey(
                name: "FK_SaasSuscripciones_SaasSuscripciones_SuscripcionPrincipalId",
                table: "SaasSuscripciones",
                column: "SuscripcionPrincipalId",
                principalTable: "SaasSuscripciones",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_SaasSuscripciones_SaasSuscripciones_SuscripcionPrincipalId",
                table: "SaasSuscripciones");

            migrationBuilder.DropIndex(
                name: "IX_SaasSuscripciones_SuscripcionPrincipalId",
                table: "SaasSuscripciones");

            migrationBuilder.DropColumn(
                name: "SuscripcionPrincipalId",
                table: "SaasSuscripciones");

            migrationBuilder.DropColumn(
                name: "PermiteMultiempresa",
                table: "SaasPlanes");

            migrationBuilder.UpdateData(
                table: "SaasPlanes",
                keyColumn: "Id",
                keyValue: 2,
                columns: new[] { "Nombre", "PrecioMensual" },
                values: new object[] { "Pro", 79.99m });

        }
    }
}
