using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SICAFIN.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TurnoOperador : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "OperadorUsuario",
                table: "TurnosCaja",
                type: "TEXT",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            // Invariante anterior: operador == abridor. Se conserva en histórico.
            migrationBuilder.Sql("UPDATE TurnosCaja SET OperadorUsuario = AbiertoPor WHERE OperadorUsuario = ''");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "OperadorUsuario",
                table: "TurnosCaja");
        }
    }
}
