using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SICAFIN.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CorreccionDeMovimientosDeAhorro : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "OperacionId",
                table: "MovimientoCaja",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ReversaMovimientoId",
                table: "MovimientoAhorro",
                type: "TEXT",
                nullable: true);

            // Quién corrige un depósito o un retiro: el Administrador, el Gerente y el Cajero (que corrige su propio turno),
            // como en una base nueva.
            migrationBuilder.Sql(
                "UPDATE Roles SET Permisos = json_insert(Permisos, '$[#]', 'ahorros.corregir') " +
                "WHERE Nombre IN ('Administrador', 'Gerente', 'Cajero') " +
                "AND NOT EXISTS (SELECT 1 FROM json_each(Roles.Permisos) WHERE value = 'ahorros.corregir')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                "UPDATE Roles SET Permisos = (SELECT json_group_array(value) FROM json_each(Roles.Permisos) " +
                "WHERE value <> 'ahorros.corregir')");

            migrationBuilder.DropColumn(
                name: "OperacionId",
                table: "MovimientoCaja");

            migrationBuilder.DropColumn(
                name: "ReversaMovimientoId",
                table: "MovimientoAhorro");
        }
    }
}
