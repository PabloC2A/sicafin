using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SICAFIN.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DevengoInteresYProvisionDiaria : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ProvisionesCartera_Anio_Mes_CreditoId",
                table: "ProvisionesCartera");

            migrationBuilder.AddColumn<decimal>(
                name: "Ajuste",
                table: "ProvisionesCartera",
                type: "TEXT",
                precision: 19,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<DateOnly>(
                name: "Fecha",
                table: "ProvisionesCartera",
                type: "TEXT",
                nullable: false,
                defaultValue: new DateOnly(1, 1, 1));

            migrationBuilder.AddColumn<DateOnly>(
                name: "FechaUltimoDevengo",
                table: "CuentasAhorro",
                type: "TEXT",
                nullable: false,
                defaultValue: new DateOnly(1, 1, 1));

            migrationBuilder.AddColumn<decimal>(
                name: "InteresCausado",
                table: "CuentasAhorro",
                type: "TEXT",
                precision: 19,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "ProvisionAcumulada",
                table: "Creditos",
                type: "TEXT",
                precision: 19,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            // Datos existentes. Las provisiones mensuales previas se fechan al último día de su mes y cuentan como ajustes
            // ya asentados (nunca se revirtieron, así que su suma es la provisión acumulada de cada crédito).
            migrationBuilder.Sql(
                "UPDATE \"ProvisionesCartera\" SET \"Fecha\" = date(printf('%04d-%02d-01', \"Anio\", \"Mes\"), '+1 month', '-1 day');");
            migrationBuilder.Sql(
                "UPDATE \"ProvisionesCartera\" SET \"Ajuste\" = \"Monto\";");
            migrationBuilder.Sql(
                "UPDATE \"Creditos\" SET \"ProvisionAcumulada\" = ROUND(COALESCE((SELECT SUM(p.\"Monto\") FROM \"ProvisionesCartera\" AS p WHERE p.\"CreditoId\" = \"Creditos\".\"Id\"), 0), 2);");

            // El interés causado empieza a devengarse desde el último abono: lo anterior ya quedó abonado.
            migrationBuilder.Sql(
                "UPDATE \"CuentasAhorro\" SET \"FechaUltimoDevengo\" = \"FechaUltimoInteres\";");

            migrationBuilder.CreateIndex(
                name: "IX_ProvisionesCartera_Fecha_CreditoId",
                table: "ProvisionesCartera",
                columns: new[] { "Fecha", "CreditoId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ProvisionesCartera_Fecha_CreditoId",
                table: "ProvisionesCartera");

            migrationBuilder.DropColumn(
                name: "Ajuste",
                table: "ProvisionesCartera");

            migrationBuilder.DropColumn(
                name: "Fecha",
                table: "ProvisionesCartera");

            migrationBuilder.DropColumn(
                name: "FechaUltimoDevengo",
                table: "CuentasAhorro");

            migrationBuilder.DropColumn(
                name: "InteresCausado",
                table: "CuentasAhorro");

            migrationBuilder.DropColumn(
                name: "ProvisionAcumulada",
                table: "Creditos");

            migrationBuilder.CreateIndex(
                name: "IX_ProvisionesCartera_Anio_Mes_CreditoId",
                table: "ProvisionesCartera",
                columns: new[] { "Anio", "Mes", "CreditoId" },
                unique: true);
        }
    }
}
