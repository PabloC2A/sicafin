using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SICAFIN.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MotorFinancieroFase4 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "DevengaInteres",
                table: "ProductosCredito",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "DevengosInteres",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    CreditoId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Anio = table.Column<int>(type: "INTEGER", nullable: false),
                    Mes = table.Column<int>(type: "INTEGER", nullable: false),
                    Monto = table.Column<decimal>(type: "TEXT", precision: 19, scale: 2, nullable: false),
                    CreadoEn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreadoPor = table.Column<string>(type: "TEXT", nullable: true),
                    ModificadoEn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ModificadoPor = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DevengosInteres", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TramoTasaAhorro",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Desde = table.Column<decimal>(type: "TEXT", precision: 19, scale: 2, nullable: false),
                    Hasta = table.Column<decimal>(type: "TEXT", precision: 19, scale: 2, nullable: true),
                    Tasa = table.Column<decimal>(type: "TEXT", precision: 7, scale: 3, nullable: false),
                    ProductoAhorroId = table.Column<Guid>(type: "TEXT", nullable: false)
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
                name: "IX_DevengosInteres_CreditoId_Anio_Mes",
                table: "DevengosInteres",
                columns: new[] { "CreditoId", "Anio", "Mes" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TramoTasaAhorro_ProductoAhorroId",
                table: "TramoTasaAhorro",
                column: "ProductoAhorroId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DevengosInteres");

            migrationBuilder.DropTable(
                name: "TramoTasaAhorro");

            migrationBuilder.DropColumn(
                name: "DevengaInteres",
                table: "ProductosCredito");
        }
    }
}
