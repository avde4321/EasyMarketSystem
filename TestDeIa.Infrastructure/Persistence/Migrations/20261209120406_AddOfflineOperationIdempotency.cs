using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TestDeIa.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddOfflineOperationIdempotency : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "OfflineOperacionId",
                table: "Facturas",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Facturas_EmpresaId_OfflineOperacionId",
                table: "Facturas",
                columns: new[] { "EmpresaId", "OfflineOperacionId" },
                unique: true,
                filter: "[OfflineOperacionId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Facturas_EmpresaId_OfflineOperacionId",
                table: "Facturas");

            migrationBuilder.DropColumn(
                name: "OfflineOperacionId",
                table: "Facturas");

        }
    }
}
