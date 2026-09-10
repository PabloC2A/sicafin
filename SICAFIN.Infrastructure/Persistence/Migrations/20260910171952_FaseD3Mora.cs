using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SICAFIN.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class FaseD3Mora : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "BaseMoraAnualDias",
                table: "ProductosCredito",
                type: "INTEGER",
                nullable: false,
                defaultValue: 365);

            migrationBuilder.AddColumn<int>(
                name: "BaseMoraDias",
                table: "Creditos",
                type: "INTEGER",
                nullable: false,
                defaultValue: 365);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "BaseMoraAnualDias",
                table: "ProductosCredito");

            migrationBuilder.DropColumn(
                name: "BaseMoraDias",
                table: "Creditos");
        }
    }
}
