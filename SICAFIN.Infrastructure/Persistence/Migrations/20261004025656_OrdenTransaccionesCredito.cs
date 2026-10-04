using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SICAFIN.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class OrdenTransaccionesCredito : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Secuencia",
                table: "TransaccionCredito",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            // Recupera el orden de las filas existentes sin cambiar importes ni estados.
            // La fecha valor puede repetirse; rowid conserva el registro físico histórico.
            migrationBuilder.Sql("""
                WITH movimientos AS (
                    SELECT Id, ROW_NUMBER() OVER (PARTITION BY CreditoId ORDER BY rowid) AS ordinal
                    FROM TransaccionCredito
                )
                UPDATE TransaccionCredito SET Secuencia = (
                    SELECT ordinal FROM movimientos WHERE movimientos.Id = TransaccionCredito.Id
                );
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Secuencia",
                table: "TransaccionCredito");
        }
    }
}
