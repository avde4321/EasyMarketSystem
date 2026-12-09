using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TestDeIa.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSriReconciliationAndTenantPreventiveAlerts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "EmpresaAlertaConfiguraciones",
                columns: table => new
                {
                    EmpresaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CertificadoAvisoDias = table.Column<int>(type: "int", nullable: false, defaultValue: 30),
                    SriPendienteHoras = table.Column<int>(type: "int", nullable: false, defaultValue: 2),
                    RetencionPlazoDias = table.Column<int>(type: "int", nullable: false, defaultValue: 5),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EmpresaAlertaConfiguraciones", x => x.EmpresaId);
                    table.ForeignKey(
                        name: "FK_EmpresaAlertaConfiguraciones_EmpresasEmisoras_EmpresaId",
                        column: x => x.EmpresaId,
                        principalTable: "EmpresasEmisoras",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "EmpresaAlertas",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmpresaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Clave = table.Column<string>(type: "nvarchar(180)", maxLength: 180, nullable: false),
                    Severidad = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Modulo = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    ReferenciaId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Titulo = table.Column<string>(type: "nvarchar(180)", maxLength: 180, nullable: false),
                    Detalle = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    Enlace = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Estado = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    DetectadaAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UltimaEvaluacionAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RevisadaAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EmpresaAlertas", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EmpresaAlertas_EmpresasEmisoras_EmpresaId",
                        column: x => x.EmpresaId,
                        principalTable: "EmpresasEmisoras",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SriRecibidoLotes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmpresaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NombreArchivo = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false),
                    FechaImportacion = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UsuarioImportacionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CantidadArchivos = table.Column<int>(type: "int", nullable: false),
                    ComprobantesProcesados = table.Column<int>(type: "int", nullable: false),
                    Errores = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SriRecibidoLotes", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SriComprobantesRecibidos",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmpresaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LoteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TipoDocumento = table.Column<byte>(type: "tinyint", nullable: false),
                    EstadoConciliacion = table.Column<byte>(type: "tinyint", nullable: false),
                    ClaveAcceso = table.Column<string>(type: "nvarchar(49)", maxLength: 49, nullable: false),
                    NumeroAutorizacion = table.Column<string>(type: "nvarchar(49)", maxLength: 49, nullable: true),
                    RucEmisor = table.Column<string>(type: "nvarchar(13)", maxLength: 13, nullable: false),
                    RazonSocialEmisor = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    RucReceptor = table.Column<string>(type: "nvarchar(13)", maxLength: 13, nullable: false),
                    CodigoDocumento = table.Column<string>(type: "nvarchar(2)", maxLength: 2, nullable: false),
                    NumeroDocumento = table.Column<string>(type: "nvarchar(17)", maxLength: 17, nullable: false),
                    NumeroDocumentoSustento = table.Column<string>(type: "nvarchar(17)", maxLength: 17, nullable: true),
                    FechaEmision = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    BaseIva0 = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    BaseIva5 = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    BaseIva8 = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    BaseIva15 = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    IvaTotal = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    Total = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    RetencionRentaRecibida = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    RetencionIvaRecibida = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    XmlContenido = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CompraId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    FacturaId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RetencionEmitidaId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    EsAnulado = table.Column<bool>(type: "bit", nullable: false),
                    ObservacionConciliacion = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SriComprobantesRecibidos", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SriComprobantesRecibidos_Compras_CompraId",
                        column: x => x.CompraId,
                        principalTable: "Compras",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_SriComprobantesRecibidos_ComprobantesRetencion_RetencionEmitidaId",
                        column: x => x.RetencionEmitidaId,
                        principalTable: "ComprobantesRetencion",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_SriComprobantesRecibidos_Facturas_FacturaId",
                        column: x => x.FacturaId,
                        principalTable: "Facturas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_SriComprobantesRecibidos_SriRecibidoLotes_LoteId",
                        column: x => x.LoteId,
                        principalTable: "SriRecibidoLotes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EmpresaAlertas_EmpresaId_Clave",
                table: "EmpresaAlertas",
                columns: new[] { "EmpresaId", "Clave" },
                unique: true,
                filter: "[Estado] <> 'Resuelta'");

            migrationBuilder.CreateIndex(
                name: "IX_EmpresaAlertas_EmpresaId_Estado_Severidad_UltimaEvaluacionAt",
                table: "EmpresaAlertas",
                columns: new[] { "EmpresaId", "Estado", "Severidad", "UltimaEvaluacionAt" });

            migrationBuilder.CreateIndex(
                name: "IX_SriComprobantesRecibidos_CompraId",
                table: "SriComprobantesRecibidos",
                column: "CompraId");

            migrationBuilder.CreateIndex(
                name: "IX_SriComprobantesRecibidos_EmpresaId_ClaveAcceso",
                table: "SriComprobantesRecibidos",
                columns: new[] { "EmpresaId", "ClaveAcceso" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SriComprobantesRecibidos_EmpresaId_EstadoConciliacion_FechaEmision",
                table: "SriComprobantesRecibidos",
                columns: new[] { "EmpresaId", "EstadoConciliacion", "FechaEmision" });

            migrationBuilder.CreateIndex(
                name: "IX_SriComprobantesRecibidos_FacturaId",
                table: "SriComprobantesRecibidos",
                column: "FacturaId");

            migrationBuilder.CreateIndex(
                name: "IX_SriComprobantesRecibidos_LoteId",
                table: "SriComprobantesRecibidos",
                column: "LoteId");

            migrationBuilder.CreateIndex(
                name: "IX_SriComprobantesRecibidos_RetencionEmitidaId",
                table: "SriComprobantesRecibidos",
                column: "RetencionEmitidaId");

            migrationBuilder.CreateIndex(
                name: "IX_SriRecibidoLotes_EmpresaId_FechaImportacion",
                table: "SriRecibidoLotes",
                columns: new[] { "EmpresaId", "FechaImportacion" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EmpresaAlertaConfiguraciones");

            migrationBuilder.DropTable(
                name: "EmpresaAlertas");

            migrationBuilder.DropTable(
                name: "SriComprobantesRecibidos");

            migrationBuilder.DropTable(
                name: "SriRecibidoLotes");
        }
    }
}
