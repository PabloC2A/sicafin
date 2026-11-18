using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SICAFIN.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CuentaAhorroConCicloDeVida : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ActivadaPor",
                table: "CuentasAhorro",
                type: "TEXT",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AprobadaPor",
                table: "CuentasAhorro",
                type: "TEXT",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "BloqueadaHasta",
                table: "CuentasAhorro",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CerradaPor",
                table: "CuentasAhorro",
                type: "TEXT",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "FechaAprobacion",
                table: "CuentasAhorro",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "FechaCierre",
                table: "CuentasAhorro",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "FechaSolicitud",
                table: "CuentasAhorro",
                type: "TEXT",
                nullable: false,
                defaultValue: new DateOnly(1, 1, 1));

            migrationBuilder.AddColumn<string>(
                name: "MotivoCierre",
                table: "CuentasAhorro",
                type: "TEXT",
                maxLength: 500,
                nullable: true);

            // Las cuentas que ya existen se abrieron de una vez: la solicitud, la aprobación y la activación fueron el
            // mismo dia (el de apertura) y de la misma persona. Las cerradas toman como cierre el dia de su ultimo
            // movimiento, que es el retiro que las dejo en cero.
            migrationBuilder.Sql(
                "UPDATE CuentasAhorro SET FechaSolicitud = FechaApertura");
            migrationBuilder.Sql(
                "UPDATE CuentasAhorro SET FechaAprobacion = FechaApertura, AprobadaPor = CreadoPor, " +
                "ActivadaPor = CreadoPor WHERE Estado IN ('Activa', 'Cerrada')");
            migrationBuilder.Sql(
                "UPDATE CuentasAhorro SET " +
                "FechaCierre = COALESCE((SELECT MAX(m.FechaValor) FROM MovimientoAhorro AS m " +
                "WHERE m.CuentaId = CuentasAhorro.Id), FechaApertura), " +
                "CerradaPor = COALESCE(ModificadoPor, CreadoPor) WHERE Estado = 'Cerrada'");

            // Quien aprueba solicitudes de cuenta: el Administrador y el Gerente, como en una base nueva.
            migrationBuilder.Sql(
                "UPDATE Roles SET Permisos = json_insert(Permisos, '$[#]', 'ahorros.aprobar') " +
                "WHERE Nombre IN ('Administrador', 'Gerente') " +
                "AND NOT EXISTS (SELECT 1 FROM json_each(Roles.Permisos) WHERE value = 'ahorros.aprobar')");

            migrationBuilder.CreateIndex(
                name: "IX_CuentasAhorro_Estado",
                table: "CuentasAhorro",
                column: "Estado");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                "UPDATE Roles SET Permisos = (SELECT json_group_array(value) FROM json_each(Roles.Permisos) " +
                "WHERE value <> 'ahorros.aprobar')");

            migrationBuilder.DropIndex(
                name: "IX_CuentasAhorro_Estado",
                table: "CuentasAhorro");

            migrationBuilder.DropColumn(
                name: "ActivadaPor",
                table: "CuentasAhorro");

            migrationBuilder.DropColumn(
                name: "AprobadaPor",
                table: "CuentasAhorro");

            migrationBuilder.DropColumn(
                name: "BloqueadaHasta",
                table: "CuentasAhorro");

            migrationBuilder.DropColumn(
                name: "CerradaPor",
                table: "CuentasAhorro");

            migrationBuilder.DropColumn(
                name: "FechaAprobacion",
                table: "CuentasAhorro");

            migrationBuilder.DropColumn(
                name: "FechaCierre",
                table: "CuentasAhorro");

            migrationBuilder.DropColumn(
                name: "FechaSolicitud",
                table: "CuentasAhorro");

            migrationBuilder.DropColumn(
                name: "MotivoCierre",
                table: "CuentasAhorro");
        }
    }
}
