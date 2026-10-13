using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SICAFIN.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MapeoRolesDeAporteYEjercicioDeExcedentes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Ejercicio",
                table: "MovimientoAporte",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "MapeosRolAporte",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProductoAporteId = table.Column<Guid>(type: "TEXT", nullable: false),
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
                    table.PrimaryKey("PK_MapeosRolAporte", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MapeosRolAporte_ProductoAporteId_Rol_MedioPagoId",
                table: "MapeosRolAporte",
                columns: new[] { "ProductoAporteId", "Rol", "MedioPagoId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MapeosRolAporte");

            migrationBuilder.DropColumn(
                name: "Ejercicio",
                table: "MovimientoAporte");
        }
    }
}
