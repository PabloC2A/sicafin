using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SICAFIN.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MapeosRolYActividadFinanciera : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "MapeosActividadFinanciera",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Actividad = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                    CuentaCodigo = table.Column<string>(type: "TEXT", maxLength: 15, nullable: false),
                    CreadoEn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreadoPor = table.Column<string>(type: "TEXT", nullable: true),
                    ModificadoEn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ModificadoPor = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MapeosActividadFinanciera", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MapeosRolProducto",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProductoId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Rol = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                    MedioPagoId = table.Column<Guid>(type: "TEXT", nullable: false),
                    CuentaCodigo = table.Column<string>(type: "TEXT", maxLength: 15, nullable: false),
                    CreadoEn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreadoPor = table.Column<string>(type: "TEXT", nullable: true),
                    ModificadoEn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ModificadoPor = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MapeosRolProducto", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MapeosActividadFinanciera_Actividad",
                table: "MapeosActividadFinanciera",
                column: "Actividad",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MapeosRolProducto_ProductoId_Rol_MedioPagoId",
                table: "MapeosRolProducto",
                columns: new[] { "ProductoId", "Rol", "MedioPagoId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MapeosActividadFinanciera");

            migrationBuilder.DropTable(
                name: "MapeosRolProducto");
        }
    }
}
