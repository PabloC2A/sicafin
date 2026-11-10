using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SICAFIN.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AsientoManualPorCuentaYAgenciaDelAsiento : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Hasta ahora toda cuenta admitía asientos manuales: las existentes conservan ese comportamiento.
            migrationBuilder.AddColumn<bool>(
                name: "PermiteAsientoManual",
                table: "CuentasContables",
                type: "INTEGER",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SucursalId",
                table: "AsientosContables",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PermiteAsientoManual",
                table: "CuentasContables");

            migrationBuilder.DropColumn(
                name: "SucursalId",
                table: "AsientosContables");
        }
    }
}
