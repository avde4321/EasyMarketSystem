using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TestDeIa.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Sprint7ForensicAuditForeignKeys : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_EmpresaSupervisorPins_UsuarioSupervisorId",
                table: "EmpresaSupervisorPins",
                column: "UsuarioSupervisorId");

            migrationBuilder.CreateIndex(
                name: "IX_AuditoriaForense_UsuarioAutorizadorId",
                table: "AuditoriaForense",
                column: "UsuarioAutorizadorId");

            migrationBuilder.CreateIndex(
                name: "IX_AuditoriaForense_UsuarioEjecutorId",
                table: "AuditoriaForense",
                column: "UsuarioEjecutorId");

            migrationBuilder.AddForeignKey(
                name: "FK_AuditoriaForense_EmpresasEmisoras_EmpresaId",
                table: "AuditoriaForense",
                column: "EmpresaId",
                principalTable: "EmpresasEmisoras",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_AuditoriaForense_SecurityUsers_UsuarioAutorizadorId",
                table: "AuditoriaForense",
                column: "UsuarioAutorizadorId",
                principalTable: "SecurityUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_AuditoriaForense_SecurityUsers_UsuarioEjecutorId",
                table: "AuditoriaForense",
                column: "UsuarioEjecutorId",
                principalTable: "SecurityUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_EmpresaAuditoriaConfiguraciones_EmpresasEmisoras_EmpresaId",
                table: "EmpresaAuditoriaConfiguraciones",
                column: "EmpresaId",
                principalTable: "EmpresasEmisoras",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_EmpresaSupervisorPins_EmpresasEmisoras_EmpresaId",
                table: "EmpresaSupervisorPins",
                column: "EmpresaId",
                principalTable: "EmpresasEmisoras",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_EmpresaSupervisorPins_SecurityUsers_UsuarioSupervisorId",
                table: "EmpresaSupervisorPins",
                column: "UsuarioSupervisorId",
                principalTable: "SecurityUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AuditoriaForense_EmpresasEmisoras_EmpresaId",
                table: "AuditoriaForense");

            migrationBuilder.DropForeignKey(
                name: "FK_AuditoriaForense_SecurityUsers_UsuarioAutorizadorId",
                table: "AuditoriaForense");

            migrationBuilder.DropForeignKey(
                name: "FK_AuditoriaForense_SecurityUsers_UsuarioEjecutorId",
                table: "AuditoriaForense");

            migrationBuilder.DropForeignKey(
                name: "FK_EmpresaAuditoriaConfiguraciones_EmpresasEmisoras_EmpresaId",
                table: "EmpresaAuditoriaConfiguraciones");

            migrationBuilder.DropForeignKey(
                name: "FK_EmpresaSupervisorPins_EmpresasEmisoras_EmpresaId",
                table: "EmpresaSupervisorPins");

            migrationBuilder.DropForeignKey(
                name: "FK_EmpresaSupervisorPins_SecurityUsers_UsuarioSupervisorId",
                table: "EmpresaSupervisorPins");

            migrationBuilder.DropIndex(
                name: "IX_EmpresaSupervisorPins_UsuarioSupervisorId",
                table: "EmpresaSupervisorPins");

            migrationBuilder.DropIndex(
                name: "IX_AuditoriaForense_UsuarioAutorizadorId",
                table: "AuditoriaForense");

            migrationBuilder.DropIndex(
                name: "IX_AuditoriaForense_UsuarioEjecutorId",
                table: "AuditoriaForense");
        }
    }
}
