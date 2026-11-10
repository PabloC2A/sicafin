using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SICAFIN.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CargosDeAhorroPorProductoYCuenta : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CuentaIngresoCodigo",
                table: "Cargos",
                type: "TEXT",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DiaCobro",
                table: "Cargos",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Intervalo",
                table: "Cargos",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MesCobro",
                table: "Cargos",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TipoCalculo",
                table: "Cargos",
                type: "TEXT",
                maxLength: 30,
                nullable: false,
                defaultValue: "Fijo");

            migrationBuilder.CreateTable(
                name: "CargoDeProducto",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    CargoId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProductoAhorroId = table.Column<Guid>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CargoDeProducto", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CargoDeProducto_ProductosAhorro_ProductoAhorroId",
                        column: x => x.ProductoAhorroId,
                        principalTable: "ProductosAhorro",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CargosCuentaAhorro",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    CuentaId = table.Column<Guid>(type: "TEXT", nullable: false),
                    CargoId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Nombre = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Momento = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    TipoCalculo = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                    EsMulta = table.Column<bool>(type: "INTEGER", nullable: false),
                    Valor = table.Column<decimal>(type: "TEXT", precision: 19, scale: 2, nullable: false),
                    FechaVencimiento = table.Column<DateOnly>(type: "TEXT", nullable: true),
                    MesCobro = table.Column<int>(type: "INTEGER", nullable: true),
                    DiaCobro = table.Column<int>(type: "INTEGER", nullable: true),
                    Intervalo = table.Column<int>(type: "INTEGER", nullable: true),
                    MontoPendiente = table.Column<decimal>(type: "TEXT", precision: 19, scale: 2, nullable: false),
                    MontoPagado = table.Column<decimal>(type: "TEXT", precision: 19, scale: 2, nullable: false),
                    MontoExonerado = table.Column<decimal>(type: "TEXT", precision: 19, scale: 2, nullable: false),
                    Estado = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    FechaInactivacion = table.Column<DateOnly>(type: "TEXT", nullable: true),
                    CreadoEn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreadoPor = table.Column<string>(type: "TEXT", nullable: true),
                    ModificadoEn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ModificadoPor = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CargosCuentaAhorro", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AbonoCargoCuenta",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Tipo = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Monto = table.Column<decimal>(type: "TEXT", precision: 19, scale: 2, nullable: false),
                    Fecha = table.Column<DateTime>(type: "TEXT", nullable: false),
                    FechaValor = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    UsuarioId = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Motivo = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    CargoCuentaAhorroId = table.Column<Guid>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AbonoCargoCuenta", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AbonoCargoCuenta_CargosCuentaAhorro_CargoCuentaAhorroId",
                        column: x => x.CargoCuentaAhorroId,
                        principalTable: "CargosCuentaAhorro",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AbonoCargoCuenta_CargoCuentaAhorroId",
                table: "AbonoCargoCuenta",
                column: "CargoCuentaAhorroId");

            migrationBuilder.CreateIndex(
                name: "IX_CargoDeProducto_ProductoAhorroId_CargoId",
                table: "CargoDeProducto",
                columns: new[] { "ProductoAhorroId", "CargoId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CargosCuentaAhorro_CuentaId",
                table: "CargosCuentaAhorro",
                column: "CuentaId");

            migrationBuilder.CreateIndex(
                name: "IX_CargosCuentaAhorro_Estado_FechaVencimiento",
                table: "CargosCuentaAhorro",
                columns: new[] { "Estado", "FechaVencimiento" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AbonoCargoCuenta");

            migrationBuilder.DropTable(
                name: "CargoDeProducto");

            migrationBuilder.DropTable(
                name: "CargosCuentaAhorro");

            migrationBuilder.DropColumn(
                name: "CuentaIngresoCodigo",
                table: "Cargos");

            migrationBuilder.DropColumn(
                name: "DiaCobro",
                table: "Cargos");

            migrationBuilder.DropColumn(
                name: "Intervalo",
                table: "Cargos");

            migrationBuilder.DropColumn(
                name: "MesCobro",
                table: "Cargos");

            migrationBuilder.DropColumn(
                name: "TipoCalculo",
                table: "Cargos");
        }
    }
}
