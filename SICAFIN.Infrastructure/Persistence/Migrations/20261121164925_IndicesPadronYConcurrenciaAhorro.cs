using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SICAFIN.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class IndicesPadronYConcurrenciaAhorro : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_Clientes_Apellidos_Nombres_Id",
                table: "Clientes",
                columns: new[] { "Apellidos", "Nombres", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_Clientes_FechaIngreso_Estado",
                table: "Clientes",
                columns: new[] { "FechaIngreso", "Estado" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Clientes_Apellidos_Nombres_Id",
                table: "Clientes");

            migrationBuilder.DropIndex(
                name: "IX_Clientes_FechaIngreso_Estado",
                table: "Clientes");
        }
    }
}
