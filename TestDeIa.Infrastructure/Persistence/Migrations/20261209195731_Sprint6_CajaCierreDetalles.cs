using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TestDeIa.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Sprint6_CajaCierreDetalles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CajaCierreDetalles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmpresaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CajaSesionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CodigoMedioPago = table.Column<string>(type: "varchar(2)", unicode: false, maxLength: 2, nullable: false),
                    Denominacion = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    Cantidad = table.Column<int>(type: "int", nullable: false),
                    MontoDeclarado = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CajaCierreDetalles", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CajaCierreDetalles_CajaSesiones_CajaSesionId",
                        column: x => x.CajaSesionId,
                        principalTable: "CajaSesiones",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CajaCierreDetalles_CajaSesionId",
                table: "CajaCierreDetalles",
                column: "CajaSesionId");

            migrationBuilder.CreateIndex(
                name: "IX_CajaCierreDetalles_EmpresaId_CajaSesionId",
                table: "CajaCierreDetalles",
                columns: new[] { "EmpresaId", "CajaSesionId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CajaCierreDetalles");
        }
    }
}
