using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SICAFIN.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class FaseD6Cierre : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "FechaValor",
                table: "MovimientoCaja",
                type: "TEXT",
                nullable: false,
                defaultValue: new DateOnly(1, 1, 1));

            migrationBuilder.AddColumn<DateOnly>(
                name: "FechaValor",
                table: "MovimientoAporte",
                type: "TEXT",
                nullable: false,
                defaultValue: new DateOnly(1, 1, 1));

            migrationBuilder.AddColumn<DateOnly>(
                name: "FechaValor",
                table: "MovimientoAhorro",
                type: "TEXT",
                nullable: false,
                defaultValue: new DateOnly(1, 1, 1));

            migrationBuilder.AddColumn<DateOnly>(
                name: "FechaValor",
                table: "AbonoCargo",
                type: "TEXT",
                nullable: false,
                defaultValue: new DateOnly(1, 1, 1));

            // Filas existentes: la fecha valor era el día de sistema.
            migrationBuilder.Sql("UPDATE \"MovimientoCaja\" SET \"FechaValor\" = date(\"Fecha\")");
            migrationBuilder.Sql("UPDATE \"MovimientoAporte\" SET \"FechaValor\" = date(\"Fecha\")");
            migrationBuilder.Sql("UPDATE \"MovimientoAhorro\" SET \"FechaValor\" = date(\"Fecha\")");
            migrationBuilder.Sql("UPDATE \"AbonoCargo\" SET \"FechaValor\" = date(\"Fecha\")");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FechaValor",
                table: "MovimientoCaja");

            migrationBuilder.DropColumn(
                name: "FechaValor",
                table: "MovimientoAporte");

            migrationBuilder.DropColumn(
                name: "FechaValor",
                table: "MovimientoAhorro");

            migrationBuilder.DropColumn(
                name: "FechaValor",
                table: "AbonoCargo");
        }
    }
}
