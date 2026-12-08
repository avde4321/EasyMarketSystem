using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TestDeIa.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddWhatsAppCompanyNumberAndPolicies : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "WhatsAppDisplayPhoneNumber",
                table: "EmpresaConfiguracionServicios",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "WhatsAppEnviarComprobantesAutomaticamente",
                table: "EmpresaConfiguracionServicios",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "WhatsAppPermitirRecordatoriosCobro",
                table: "EmpresaConfiguracionServicios",
                type: "bit",
                nullable: false,
                defaultValue: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "WhatsAppDisplayPhoneNumber",
                table: "EmpresaConfiguracionServicios");

            migrationBuilder.DropColumn(
                name: "WhatsAppEnviarComprobantesAutomaticamente",
                table: "EmpresaConfiguracionServicios");

            migrationBuilder.DropColumn(
                name: "WhatsAppPermitirRecordatoriosCobro",
                table: "EmpresaConfiguracionServicios");
        }
    }
}
