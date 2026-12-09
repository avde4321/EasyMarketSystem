using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TestDeIa.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCustomerCollectionPortal : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CobranzaGestiones",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmpresaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClienteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FacturaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TipoGestion = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Etapa = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    Canal = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    ClaveIdempotencia = table.Column<string>(type: "nvarchar(180)", maxLength: 180, nullable: true),
                    Estado = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Resultado = table.Column<string>(type: "nvarchar(1200)", maxLength: 1200, nullable: true),
                    FechaGestion = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    PromesaFechaPago = table.Column<DateOnly>(type: "date", nullable: true),
                    PromesaMonto = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    Observacion = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    UsuarioId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CobranzaGestiones", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CobranzaGestiones_EmpresasEmisoras_EmpresaId",
                        column: x => x.EmpresaId,
                        principalTable: "EmpresasEmisoras",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CobranzaGestiones_Facturas_FacturaId",
                        column: x => x.FacturaId,
                        principalTable: "Facturas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "EmpresaCobranzaConfiguraciones",
                columns: table => new
                {
                    EmpresaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AutomatizacionHabilitada = table.Column<bool>(type: "bit", nullable: false),
                    DiasAvisoPrevio = table.Column<int>(type: "int", nullable: false, defaultValue: 3),
                    DiasFrecuenciaMora = table.Column<int>(type: "int", nullable: false, defaultValue: 7),
                    DiasCreditoPorDefecto = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    DiasVigenciaToken = table.Column<int>(type: "int", nullable: false, defaultValue: 30),
                    EnviarEmail = table.Column<bool>(type: "bit", nullable: false),
                    EnviarWhatsApp = table.Column<bool>(type: "bit", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EmpresaCobranzaConfiguraciones", x => x.EmpresaId);
                    table.ForeignKey(
                        name: "FK_EmpresaCobranzaConfiguraciones_EmpresasEmisoras_EmpresaId",
                        column: x => x.EmpresaId,
                        principalTable: "EmpresasEmisoras",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PortalClienteTokens",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmpresaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClienteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TokenProtegido = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    CreadoAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ExpiraAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RevocadoAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    UsuarioCreacionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PortalClienteTokens", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PortalClienteTokens_EmpresasEmisoras_EmpresaId",
                        column: x => x.EmpresaId,
                        principalTable: "EmpresasEmisoras",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CobranzaGestiones_EmpresaId_ClaveIdempotencia",
                table: "CobranzaGestiones",
                columns: new[] { "EmpresaId", "ClaveIdempotencia" },
                unique: true,
                filter: "[ClaveIdempotencia] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_CobranzaGestiones_EmpresaId_ClienteId_FechaGestion",
                table: "CobranzaGestiones",
                columns: new[] { "EmpresaId", "ClienteId", "FechaGestion" });

            migrationBuilder.CreateIndex(
                name: "IX_CobranzaGestiones_EmpresaId_FacturaId_FechaGestion",
                table: "CobranzaGestiones",
                columns: new[] { "EmpresaId", "FacturaId", "FechaGestion" });

            migrationBuilder.CreateIndex(
                name: "IX_CobranzaGestiones_FacturaId",
                table: "CobranzaGestiones",
                column: "FacturaId");

            migrationBuilder.CreateIndex(
                name: "IX_PortalClienteTokens_EmpresaId_ClienteId",
                table: "PortalClienteTokens",
                columns: new[] { "EmpresaId", "ClienteId" },
                unique: true,
                filter: "[RevocadoAt] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PortalClienteTokens_EmpresaId_ClienteId_ExpiraAt_RevocadoAt",
                table: "PortalClienteTokens",
                columns: new[] { "EmpresaId", "ClienteId", "ExpiraAt", "RevocadoAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CobranzaGestiones");

            migrationBuilder.DropTable(
                name: "EmpresaCobranzaConfiguraciones");

            migrationBuilder.DropTable(
                name: "PortalClienteTokens");
        }
    }
}
