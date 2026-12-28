using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TestDeIa.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class OptimizeDashboardIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_FacturaDetalles_FacturaId",
                table: "FacturaDetalles");

            migrationBuilder.DropIndex(
                name: "IX_FacturaDetalles_ProductoId_FacturaId",
                table: "FacturaDetalles");

            migrationBuilder.DropIndex(
                name: "IX_EmpresaSupervisorPins_EmpresaId_UsuarioSupervisorId",
                table: "EmpresaSupervisorPins");

            migrationBuilder.DropIndex(
                name: "IX_Compras_EmpresaId_EstadoCompra_FechaEmision",
                table: "Compras");

            migrationBuilder.CreateIndex(
                name: "IX_OrdenesCompraBorradorDetalle_EmpresaId_OrdenCompraBorradorId",
                table: "OrdenesCompraBorradorDetalle",
                columns: new[] { "EmpresaId", "OrdenCompraBorradorId" });

            migrationBuilder.CreateIndex(
                name: "IX_KardexMovimientos_EmpresaId_TipoMovimiento_FechaMovimiento",
                table: "KardexMovimientos",
                columns: new[] { "EmpresaId", "TipoMovimiento", "FechaMovimiento" })
                .Annotation("SqlServer:Include", new[] { "CostoTotal", "CantidadSalida", "ProductoId", "BodegaId", "Concepto" });

            migrationBuilder.CreateIndex(
                name: "IX_Facturas_EmpresaId_Estado_FechaEmision",
                table: "Facturas",
                columns: new[] { "EmpresaId", "Estado", "FechaEmision" })
                .Annotation("SqlServer:Include", new[] { "Total", "UsuarioId" });

            migrationBuilder.CreateIndex(
                name: "IX_FacturaDetalles_FacturaId",
                table: "FacturaDetalles",
                column: "FacturaId")
                .Annotation("SqlServer:Include", new[] { "ProductoId", "Cantidad", "Total", "CostoHistoricoTotal", "CodigoProducto", "NombreProducto" });

            migrationBuilder.CreateIndex(
                name: "IX_FacturaDetalles_ProductoId_FacturaId",
                table: "FacturaDetalles",
                columns: new[] { "ProductoId", "FacturaId" })
                .Annotation("SqlServer:Include", new[] { "Cantidad", "Total", "CostoHistoricoTotal" });

            migrationBuilder.CreateIndex(
                name: "IX_ConteosInventarioDetalle_EmpresaId_ConteoInventarioId",
                table: "ConteosInventarioDetalle",
                columns: new[] { "EmpresaId", "ConteoInventarioId" });

            migrationBuilder.CreateIndex(
                name: "IX_Compras_EmpresaId_EstadoCompra_FechaEmision",
                table: "Compras",
                columns: new[] { "EmpresaId", "EstadoCompra", "FechaEmision" })
                .Annotation("SqlServer:Include", new[] { "ImporteTotal" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_OrdenesCompraBorradorDetalle_EmpresaId_OrdenCompraBorradorId",
                table: "OrdenesCompraBorradorDetalle");

            migrationBuilder.DropIndex(
                name: "IX_KardexMovimientos_EmpresaId_TipoMovimiento_FechaMovimiento",
                table: "KardexMovimientos");

            migrationBuilder.DropIndex(
                name: "IX_Facturas_EmpresaId_Estado_FechaEmision",
                table: "Facturas");

            migrationBuilder.DropIndex(
                name: "IX_FacturaDetalles_FacturaId",
                table: "FacturaDetalles");

            migrationBuilder.DropIndex(
                name: "IX_FacturaDetalles_ProductoId_FacturaId",
                table: "FacturaDetalles");

            migrationBuilder.DropIndex(
                name: "IX_ConteosInventarioDetalle_EmpresaId_ConteoInventarioId",
                table: "ConteosInventarioDetalle");

            migrationBuilder.DropIndex(
                name: "IX_Compras_EmpresaId_EstadoCompra_FechaEmision",
                table: "Compras");

            migrationBuilder.CreateIndex(
                name: "IX_FacturaDetalles_FacturaId",
                table: "FacturaDetalles",
                column: "FacturaId");

            migrationBuilder.CreateIndex(
                name: "IX_FacturaDetalles_ProductoId_FacturaId",
                table: "FacturaDetalles",
                columns: new[] { "ProductoId", "FacturaId" });

            migrationBuilder.CreateIndex(
                name: "IX_EmpresaSupervisorPins_EmpresaId_UsuarioSupervisorId",
                table: "EmpresaSupervisorPins",
                columns: new[] { "EmpresaId", "UsuarioSupervisorId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Compras_EmpresaId_EstadoCompra_FechaEmision",
                table: "Compras",
                columns: new[] { "EmpresaId", "EstadoCompra", "FechaEmision" });
        }
    }
}
