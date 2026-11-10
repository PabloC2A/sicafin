using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SICAFIN.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TipoContabilidadProductoAhorro : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "TipoContabilidad",
                table: "ProductosAhorro",
                type: "TEXT",
                maxLength: 20,
                nullable: false,
                defaultValue: "Caja");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "TipoContabilidad",
                table: "ProductosAhorro");
        }
    }
}
