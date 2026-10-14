using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SICAFIN.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class EstadoDeProducto : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "DesactivadoPorUsuario",
                table: "ProductosCredito",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "DesactivadoPorUsuario",
                table: "ProductosAporte",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "DesactivadoPorUsuario",
                table: "ProductosAhorro",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DesactivadoPorUsuario",
                table: "ProductosCredito");

            migrationBuilder.DropColumn(
                name: "DesactivadoPorUsuario",
                table: "ProductosAporte");

            migrationBuilder.DropColumn(
                name: "DesactivadoPorUsuario",
                table: "ProductosAhorro");
        }
    }
}
