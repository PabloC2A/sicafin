using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SICAFIN.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AjustesDeProvisionIntradia : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ProvisionesCartera_Fecha_CreditoId",
                table: "ProvisionesCartera");

            migrationBuilder.CreateIndex(
                name: "IX_ProvisionesCartera_Fecha_CreditoId",
                table: "ProvisionesCartera",
                columns: new[] { "Fecha", "CreditoId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ProvisionesCartera_Fecha_CreditoId",
                table: "ProvisionesCartera");

            migrationBuilder.CreateIndex(
                name: "IX_ProvisionesCartera_Fecha_CreditoId",
                table: "ProvisionesCartera",
                columns: new[] { "Fecha", "CreditoId" },
                unique: true);
        }
    }
}
