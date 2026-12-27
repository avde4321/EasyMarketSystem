using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TestDeIa.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddEmpresaOnboarding : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "EmpresaOnboarding",
                columns: table => new
                {
                    EmpresaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OmitidoTemporalmente = table.Column<bool>(type: "bit", nullable: false),
                    FechaOmitido = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Completado = table.Column<bool>(type: "bit", nullable: false),
                    FechaCompletado = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    UltimoPasoVisto = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    ActualizadoAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UsuarioActualizacionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EmpresaOnboarding", x => x.EmpresaId);
                    table.ForeignKey(
                        name: "FK_EmpresaOnboarding_EmpresasEmisoras_EmpresaId",
                        column: x => x.EmpresaId,
                        principalTable: "EmpresasEmisoras",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EmpresaOnboarding");
        }
    }
}
