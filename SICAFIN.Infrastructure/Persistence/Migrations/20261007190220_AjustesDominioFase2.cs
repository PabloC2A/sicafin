using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SICAFIN.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AjustesDominioFase2 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "SecuenciaReversada",
                table: "TransaccionCredito",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "FechaUltimoAbono",
                table: "CuotaCredito",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "MoraPendienteAnterior",
                table: "CuotaCredito",
                type: "TEXT",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "RechazadoPor",
                table: "Creditos",
                type: "TEXT",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "AsientoReversoId",
                table: "AsientosContables",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "EsReversado",
                table: "AsientosContables",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SecuenciaReversada",
                table: "TransaccionCredito");

            migrationBuilder.DropColumn(
                name: "FechaUltimoAbono",
                table: "CuotaCredito");

            migrationBuilder.DropColumn(
                name: "MoraPendienteAnterior",
                table: "CuotaCredito");

            migrationBuilder.DropColumn(
                name: "RechazadoPor",
                table: "Creditos");

            migrationBuilder.DropColumn(
                name: "AsientoReversoId",
                table: "AsientosContables");

            migrationBuilder.DropColumn(
                name: "EsReversado",
                table: "AsientosContables");
        }
    }
}
