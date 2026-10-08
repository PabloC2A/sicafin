using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SICAFIN.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MotorFinancieroFase3 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "Desde",
                table: "SolicitudesReestructura",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "RecalcularInteres",
                table: "SolicitudesReestructura",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "MotivoAnulacion",
                table: "CargosCliente",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MotivoAnulacion",
                table: "CargoCredito",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "GrupoTransaccionId",
                table: "AsientosContables",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Desde",
                table: "SolicitudesReestructura");

            migrationBuilder.DropColumn(
                name: "RecalcularInteres",
                table: "SolicitudesReestructura");

            migrationBuilder.DropColumn(
                name: "MotivoAnulacion",
                table: "CargosCliente");

            migrationBuilder.DropColumn(
                name: "MotivoAnulacion",
                table: "CargoCredito");

            migrationBuilder.DropColumn(
                name: "GrupoTransaccionId",
                table: "AsientosContables");
        }
    }
}
