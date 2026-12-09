using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TestDeIa.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Sprint5ReplenishmentAndCycleCount : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "DiasEntregaProveedor",
                table: "ProductosBodega",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<Guid>(
                name: "ProveedorId",
                table: "ProductosBodega",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "StockObjetivo",
                table: "ProductosBodega",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateTable(
                name: "ConteosInventario",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmpresaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BodegaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Concepto = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Estado = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Observacion = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    FechaApertura = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UsuarioAperturaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FechaAprobacion = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    UsuarioAprobacionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConteosInventario", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ConteosInventario_Bodegas_BodegaId",
                        column: x => x.BodegaId,
                        principalTable: "Bodegas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ListasPrecio",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmpresaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Nombre = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    SegmentoCliente = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    Prioridad = table.Column<int>(type: "int", nullable: false),
                    VigenteDesde = table.Column<DateOnly>(type: "date", nullable: false),
                    VigenteHasta = table.Column<DateOnly>(type: "date", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ListasPrecio", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ListasPrecio_EmpresasEmisoras_EmpresaId",
                        column: x => x.EmpresaId,
                        principalTable: "EmpresasEmisoras",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OrdenesCompraBorrador",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmpresaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProveedorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BodegaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Estado = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    FechaCreacion = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UsuarioCreacionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrdenesCompraBorrador", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PromocionesPrecio",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmpresaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Nombre = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    SegmentoCliente = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    VigenteDesde = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    VigenteHasta = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    TipoBeneficio = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ValorBeneficio = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PromocionesPrecio", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PromocionesPrecio_EmpresasEmisoras_EmpresaId",
                        column: x => x.EmpresaId,
                        principalTable: "EmpresasEmisoras",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SaldoFavorCuentas",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmpresaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClienteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SaldoActual = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SaldoFavorCuentas", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SaldoFavorCuentas_EmpresasEmisoras_EmpresaId",
                        column: x => x.EmpresaId,
                        principalTable: "EmpresasEmisoras",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ConteosInventarioDetalle",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmpresaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ConteoInventarioId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StockTeorico = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    CantidadContada = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    Diferencia = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConteosInventarioDetalle", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ConteosInventarioDetalle_ConteosInventario_ConteoInventarioId",
                        column: x => x.ConteoInventarioId,
                        principalTable: "ConteosInventario",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ConteosInventarioDetalle_Productos_ProductoId",
                        column: x => x.ProductoId,
                        principalTable: "Productos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ListaPrecioReglas",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmpresaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ListaPrecioId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CantidadMinima = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    PrecioUnitario = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ListaPrecioReglas", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ListaPrecioReglas_ListasPrecio_ListaPrecioId",
                        column: x => x.ListaPrecioId,
                        principalTable: "ListasPrecio",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ListaPrecioReglas_Productos_ProductoId",
                        column: x => x.ProductoId,
                        principalTable: "Productos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OrdenesCompraBorradorDetalle",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmpresaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrdenCompraBorradorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CantidadSugerida = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrdenesCompraBorradorDetalle", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OrdenesCompraBorradorDetalle_OrdenesCompraBorrador_OrdenCompraBorradorId",
                        column: x => x.OrdenCompraBorradorId,
                        principalTable: "OrdenesCompraBorrador",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_OrdenesCompraBorradorDetalle_Productos_ProductoId",
                        column: x => x.ProductoId,
                        principalTable: "Productos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PromocionPrecioDetalles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmpresaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PromocionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CantidadRequerida = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PromocionPrecioDetalles", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PromocionPrecioDetalles_Productos_ProductoId",
                        column: x => x.ProductoId,
                        principalTable: "Productos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PromocionPrecioDetalles_PromocionesPrecio_PromocionId",
                        column: x => x.PromocionId,
                        principalTable: "PromocionesPrecio",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SaldoFavorMovimientos",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmpresaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CuentaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClienteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NotaCreditoId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    FacturaId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Tipo = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ClaveIdempotencia = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Monto = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    SaldoPosterior = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SaldoFavorMovimientos", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SaldoFavorMovimientos_EmpresasEmisoras_EmpresaId",
                        column: x => x.EmpresaId,
                        principalTable: "EmpresasEmisoras",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SaldoFavorMovimientos_Facturas_FacturaId",
                        column: x => x.FacturaId,
                        principalTable: "Facturas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SaldoFavorMovimientos_SaldoFavorCuentas_CuentaId",
                        column: x => x.CuentaId,
                        principalTable: "SaldoFavorCuentas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ProductosBodega_ProveedorId",
                table: "ProductosBodega",
                column: "ProveedorId");

            migrationBuilder.CreateIndex(
                name: "IX_ConteosInventario_BodegaId",
                table: "ConteosInventario",
                column: "BodegaId");

            migrationBuilder.CreateIndex(
                name: "IX_ConteosInventario_EmpresaId_BodegaId",
                table: "ConteosInventario",
                columns: new[] { "EmpresaId", "BodegaId" },
                unique: true,
                filter: "[Estado] = 'Abierto'");

            migrationBuilder.CreateIndex(
                name: "IX_ConteosInventario_EmpresaId_Estado_FechaApertura",
                table: "ConteosInventario",
                columns: new[] { "EmpresaId", "Estado", "FechaApertura" });

            migrationBuilder.CreateIndex(
                name: "IX_ConteosInventarioDetalle_ConteoInventarioId_ProductoId",
                table: "ConteosInventarioDetalle",
                columns: new[] { "ConteoInventarioId", "ProductoId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ConteosInventarioDetalle_ProductoId",
                table: "ConteosInventarioDetalle",
                column: "ProductoId");

            migrationBuilder.CreateIndex(
                name: "IX_ListaPrecioReglas_EmpresaId_ListaPrecioId_ProductoId_CantidadMinima",
                table: "ListaPrecioReglas",
                columns: new[] { "EmpresaId", "ListaPrecioId", "ProductoId", "CantidadMinima" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ListaPrecioReglas_ListaPrecioId",
                table: "ListaPrecioReglas",
                column: "ListaPrecioId");

            migrationBuilder.CreateIndex(
                name: "IX_ListaPrecioReglas_ProductoId",
                table: "ListaPrecioReglas",
                column: "ProductoId");

            migrationBuilder.CreateIndex(
                name: "IX_ListasPrecio_EmpresaId_IsActive_SegmentoCliente_VigenteDesde_VigenteHasta_Prioridad",
                table: "ListasPrecio",
                columns: new[] { "EmpresaId", "IsActive", "SegmentoCliente", "VigenteDesde", "VigenteHasta", "Prioridad" });

            migrationBuilder.CreateIndex(
                name: "IX_OrdenesCompraBorrador_EmpresaId_Estado_FechaCreacion",
                table: "OrdenesCompraBorrador",
                columns: new[] { "EmpresaId", "Estado", "FechaCreacion" });

            migrationBuilder.CreateIndex(
                name: "IX_OrdenesCompraBorradorDetalle_OrdenCompraBorradorId",
                table: "OrdenesCompraBorradorDetalle",
                column: "OrdenCompraBorradorId");

            migrationBuilder.CreateIndex(
                name: "IX_OrdenesCompraBorradorDetalle_ProductoId",
                table: "OrdenesCompraBorradorDetalle",
                column: "ProductoId");

            migrationBuilder.CreateIndex(
                name: "IX_PromocionesPrecio_EmpresaId_IsActive_VigenteDesde_VigenteHasta",
                table: "PromocionesPrecio",
                columns: new[] { "EmpresaId", "IsActive", "VigenteDesde", "VigenteHasta" });

            migrationBuilder.CreateIndex(
                name: "IX_PromocionPrecioDetalles_EmpresaId_PromocionId_ProductoId",
                table: "PromocionPrecioDetalles",
                columns: new[] { "EmpresaId", "PromocionId", "ProductoId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PromocionPrecioDetalles_ProductoId",
                table: "PromocionPrecioDetalles",
                column: "ProductoId");

            migrationBuilder.CreateIndex(
                name: "IX_PromocionPrecioDetalles_PromocionId",
                table: "PromocionPrecioDetalles",
                column: "PromocionId");

            migrationBuilder.CreateIndex(
                name: "IX_SaldoFavorCuentas_EmpresaId_ClienteId",
                table: "SaldoFavorCuentas",
                columns: new[] { "EmpresaId", "ClienteId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SaldoFavorMovimientos_CuentaId",
                table: "SaldoFavorMovimientos",
                column: "CuentaId");

            migrationBuilder.CreateIndex(
                name: "IX_SaldoFavorMovimientos_EmpresaId_ClaveIdempotencia",
                table: "SaldoFavorMovimientos",
                columns: new[] { "EmpresaId", "ClaveIdempotencia" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SaldoFavorMovimientos_EmpresaId_ClienteId_CreatedAt",
                table: "SaldoFavorMovimientos",
                columns: new[] { "EmpresaId", "ClienteId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_SaldoFavorMovimientos_FacturaId",
                table: "SaldoFavorMovimientos",
                column: "FacturaId");

            migrationBuilder.AddForeignKey(
                name: "FK_ProductosBodega_Proveedores_ProveedorId",
                table: "ProductosBodega",
                column: "ProveedorId",
                principalTable: "Proveedores",
                principalColumn: "PersonaId",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ProductosBodega_Proveedores_ProveedorId",
                table: "ProductosBodega");

            migrationBuilder.DropTable(
                name: "ConteosInventarioDetalle");

            migrationBuilder.DropTable(
                name: "ListaPrecioReglas");

            migrationBuilder.DropTable(
                name: "OrdenesCompraBorradorDetalle");

            migrationBuilder.DropTable(
                name: "PromocionPrecioDetalles");

            migrationBuilder.DropTable(
                name: "SaldoFavorMovimientos");

            migrationBuilder.DropTable(
                name: "ConteosInventario");

            migrationBuilder.DropTable(
                name: "ListasPrecio");

            migrationBuilder.DropTable(
                name: "OrdenesCompraBorrador");

            migrationBuilder.DropTable(
                name: "PromocionesPrecio");

            migrationBuilder.DropTable(
                name: "SaldoFavorCuentas");

            migrationBuilder.DropIndex(
                name: "IX_ProductosBodega_ProveedorId",
                table: "ProductosBodega");

            migrationBuilder.DropColumn(
                name: "DiasEntregaProveedor",
                table: "ProductosBodega");

            migrationBuilder.DropColumn(
                name: "ProveedorId",
                table: "ProductosBodega");

            migrationBuilder.DropColumn(
                name: "StockObjetivo",
                table: "ProductosBodega");
        }
    }
}
