using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SICAFIN.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ProductoAhorroConTerminosYNombreCorto : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Fineract no tiene tramos de tasa por saldo en ahorro: se retiran (decision del 2026-10-11). Los productos
            // conservan su tasa base, que es la que ya se copiaba a las cuentas sin tramo.
            migrationBuilder.DropTable(
                name: "TramoTasaAhorro");

            migrationBuilder.AddColumn<string>(
                name: "Abono",
                table: "ProductosAhorro",
                type: "TEXT",
                maxLength: 30,
                nullable: false,
                defaultValue: "Mensual");

            migrationBuilder.AddColumn<int>(
                name: "BloqueoFrecuencia",
                table: "ProductosAhorro",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BloqueoUnidad",
                table: "ProductosAhorro",
                type: "TEXT",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Capitalizacion",
                table: "ProductosAhorro",
                type: "TEXT",
                maxLength: 20,
                nullable: false,
                defaultValue: "Mensual");

            migrationBuilder.AddColumn<bool>(
                name: "ComisionRetiroEnTransferencias",
                table: "ProductosAhorro",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "DiasAAbandono",
                table: "ProductosAhorro",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DiasADormida",
                table: "ProductosAhorro",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DiasAInactiva",
                table: "ProductosAhorro",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DiasDelAnio",
                table: "ProductosAhorro",
                type: "INTEGER",
                nullable: false,
                defaultValue: 365);

            migrationBuilder.AddColumn<bool>(
                name: "ExigeSaldoMinimo",
                table: "ProductosAhorro",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "LimiteGravamen",
                table: "ProductosAhorro",
                type: "TEXT",
                precision: 19,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "LimiteSobregiro",
                table: "ProductosAhorro",
                type: "TEXT",
                precision: 19,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "MetodoSaldo",
                table: "ProductosAhorro",
                type: "TEXT",
                maxLength: 30,
                nullable: false,
                defaultValue: "SaldoDiario");

            migrationBuilder.AddColumn<string>(
                name: "NombreCorto",
                table: "ProductosAhorro",
                type: "TEXT",
                maxLength: 4,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<bool>(
                name: "PermiteGravamen",
                table: "ProductosAhorro",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "PermiteSobregiro",
                table: "ProductosAhorro",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "SaldoMinimoInteresSobregiro",
                table: "ProductosAhorro",
                type: "TEXT",
                precision: 19,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "SaldoMinimoParaInteres",
                table: "ProductosAhorro",
                type: "TEXT",
                precision: 19,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "SaldoMinimoRequerido",
                table: "ProductosAhorro",
                type: "TEXT",
                precision: 19,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<bool>(
                name: "SeguimientoActivo",
                table: "ProductosAhorro",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "TasaSobregiroAnual",
                table: "ProductosAhorro",
                type: "TEXT",
                precision: 7,
                scale: 3,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "Abono",
                table: "CuentasAhorro",
                type: "TEXT",
                maxLength: 30,
                nullable: false,
                defaultValue: "Mensual");

            migrationBuilder.AddColumn<int>(
                name: "BloqueoFrecuencia",
                table: "CuentasAhorro",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BloqueoUnidad",
                table: "CuentasAhorro",
                type: "TEXT",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Capitalizacion",
                table: "CuentasAhorro",
                type: "TEXT",
                maxLength: 20,
                nullable: false,
                defaultValue: "Mensual");

            migrationBuilder.AddColumn<bool>(
                name: "ComisionRetiroEnTransferencias",
                table: "CuentasAhorro",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "DiasDelAnio",
                table: "CuentasAhorro",
                type: "INTEGER",
                nullable: false,
                defaultValue: 365);

            migrationBuilder.AddColumn<bool>(
                name: "ExigeSaldoMinimo",
                table: "CuentasAhorro",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "LimiteGravamen",
                table: "CuentasAhorro",
                type: "TEXT",
                precision: 19,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "LimiteSobregiro",
                table: "CuentasAhorro",
                type: "TEXT",
                precision: 19,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "MetodoSaldo",
                table: "CuentasAhorro",
                type: "TEXT",
                maxLength: 30,
                nullable: false,
                defaultValue: "SaldoDiario");

            migrationBuilder.AddColumn<bool>(
                name: "PermiteGravamen",
                table: "CuentasAhorro",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "PermiteSobregiro",
                table: "CuentasAhorro",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "SaldoMinimoApertura",
                table: "CuentasAhorro",
                type: "TEXT",
                precision: 19,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "SaldoMinimoInteresSobregiro",
                table: "CuentasAhorro",
                type: "TEXT",
                precision: 19,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "SaldoMinimoParaInteres",
                table: "CuentasAhorro",
                type: "TEXT",
                precision: 19,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "SaldoMinimoRequerido",
                table: "CuentasAhorro",
                type: "TEXT",
                precision: 19,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "TasaSobregiroAnual",
                table: "CuentasAhorro",
                type: "TEXT",
                precision: 7,
                scale: 3,
                nullable: false,
                defaultValue: 0m);

            // Los productos existentes no tenian nombre corto, que Fineract exige y es unico: se les asigna P001,
            // P002... en el orden en que se crearon. Se pueden renombrar despues con ActualizarProductoAhorro.
            migrationBuilder.Sql(
                "UPDATE ProductosAhorro SET NombreCorto = printf('P%03d', (" +
                "SELECT COUNT(*) FROM ProductosAhorro AS otro " +
                "WHERE otro.CreadoEn < ProductosAhorro.CreadoEn " +
                "OR (otro.CreadoEn = ProductosAhorro.CreadoEn AND otro.Id <= ProductosAhorro.Id)))");

            migrationBuilder.CreateIndex(
                name: "IX_ProductosAhorro_NombreCorto",
                table: "ProductosAhorro",
                column: "NombreCorto",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ProductosAhorro_NombreCorto",
                table: "ProductosAhorro");

            migrationBuilder.DropColumn(
                name: "Abono",
                table: "ProductosAhorro");

            migrationBuilder.DropColumn(
                name: "BloqueoFrecuencia",
                table: "ProductosAhorro");

            migrationBuilder.DropColumn(
                name: "BloqueoUnidad",
                table: "ProductosAhorro");

            migrationBuilder.DropColumn(
                name: "Capitalizacion",
                table: "ProductosAhorro");

            migrationBuilder.DropColumn(
                name: "ComisionRetiroEnTransferencias",
                table: "ProductosAhorro");

            migrationBuilder.DropColumn(
                name: "DiasAAbandono",
                table: "ProductosAhorro");

            migrationBuilder.DropColumn(
                name: "DiasADormida",
                table: "ProductosAhorro");

            migrationBuilder.DropColumn(
                name: "DiasAInactiva",
                table: "ProductosAhorro");

            migrationBuilder.DropColumn(
                name: "DiasDelAnio",
                table: "ProductosAhorro");

            migrationBuilder.DropColumn(
                name: "ExigeSaldoMinimo",
                table: "ProductosAhorro");

            migrationBuilder.DropColumn(
                name: "LimiteGravamen",
                table: "ProductosAhorro");

            migrationBuilder.DropColumn(
                name: "LimiteSobregiro",
                table: "ProductosAhorro");

            migrationBuilder.DropColumn(
                name: "MetodoSaldo",
                table: "ProductosAhorro");

            migrationBuilder.DropColumn(
                name: "NombreCorto",
                table: "ProductosAhorro");

            migrationBuilder.DropColumn(
                name: "PermiteGravamen",
                table: "ProductosAhorro");

            migrationBuilder.DropColumn(
                name: "PermiteSobregiro",
                table: "ProductosAhorro");

            migrationBuilder.DropColumn(
                name: "SaldoMinimoInteresSobregiro",
                table: "ProductosAhorro");

            migrationBuilder.DropColumn(
                name: "SaldoMinimoParaInteres",
                table: "ProductosAhorro");

            migrationBuilder.DropColumn(
                name: "SaldoMinimoRequerido",
                table: "ProductosAhorro");

            migrationBuilder.DropColumn(
                name: "SeguimientoActivo",
                table: "ProductosAhorro");

            migrationBuilder.DropColumn(
                name: "TasaSobregiroAnual",
                table: "ProductosAhorro");

            migrationBuilder.DropColumn(
                name: "Abono",
                table: "CuentasAhorro");

            migrationBuilder.DropColumn(
                name: "BloqueoFrecuencia",
                table: "CuentasAhorro");

            migrationBuilder.DropColumn(
                name: "BloqueoUnidad",
                table: "CuentasAhorro");

            migrationBuilder.DropColumn(
                name: "Capitalizacion",
                table: "CuentasAhorro");

            migrationBuilder.DropColumn(
                name: "ComisionRetiroEnTransferencias",
                table: "CuentasAhorro");

            migrationBuilder.DropColumn(
                name: "DiasDelAnio",
                table: "CuentasAhorro");

            migrationBuilder.DropColumn(
                name: "ExigeSaldoMinimo",
                table: "CuentasAhorro");

            migrationBuilder.DropColumn(
                name: "LimiteGravamen",
                table: "CuentasAhorro");

            migrationBuilder.DropColumn(
                name: "LimiteSobregiro",
                table: "CuentasAhorro");

            migrationBuilder.DropColumn(
                name: "MetodoSaldo",
                table: "CuentasAhorro");

            migrationBuilder.DropColumn(
                name: "PermiteGravamen",
                table: "CuentasAhorro");

            migrationBuilder.DropColumn(
                name: "PermiteSobregiro",
                table: "CuentasAhorro");

            migrationBuilder.DropColumn(
                name: "SaldoMinimoApertura",
                table: "CuentasAhorro");

            migrationBuilder.DropColumn(
                name: "SaldoMinimoInteresSobregiro",
                table: "CuentasAhorro");

            migrationBuilder.DropColumn(
                name: "SaldoMinimoParaInteres",
                table: "CuentasAhorro");

            migrationBuilder.DropColumn(
                name: "SaldoMinimoRequerido",
                table: "CuentasAhorro");

            migrationBuilder.DropColumn(
                name: "TasaSobregiroAnual",
                table: "CuentasAhorro");

            migrationBuilder.CreateTable(
                name: "TramoTasaAhorro",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Desde = table.Column<decimal>(type: "TEXT", precision: 19, scale: 2, nullable: false),
                    Hasta = table.Column<decimal>(type: "TEXT", precision: 19, scale: 2, nullable: true),
                    ProductoAhorroId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Tasa = table.Column<decimal>(type: "TEXT", precision: 7, scale: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TramoTasaAhorro", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TramoTasaAhorro_ProductosAhorro_ProductoAhorroId",
                        column: x => x.ProductoAhorroId,
                        principalTable: "ProductosAhorro",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TramoTasaAhorro_ProductoAhorroId",
                table: "TramoTasaAhorro",
                column: "ProductoAhorroId");
        }
    }
}
