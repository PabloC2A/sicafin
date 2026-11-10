using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SICAFIN.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class BloqueosYRetencionesDeFondos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "BloqueoDeCreditos",
                table: "CuentasAhorro",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "BloqueoDeDebitos",
                table: "CuentasAhorro",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "MotivoBloqueoDeCreditos",
                table: "CuentasAhorro",
                type: "TEXT",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MotivoBloqueoDeDebitos",
                table: "CuentasAhorro",
                type: "TEXT",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "RetencionDeFondos",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Monto = table.Column<decimal>(type: "TEXT", precision: 19, scale: 2, nullable: false),
                    Motivo = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Gravamen = table.Column<bool>(type: "INTEGER", nullable: false),
                    Fecha = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    UsuarioId = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    FechaLiberacion = table.Column<DateOnly>(type: "TEXT", nullable: true),
                    LiberadaPor = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    CuentaId = table.Column<Guid>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RetencionDeFondos", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RetencionDeFondos_CuentasAhorro_CuentaId",
                        column: x => x.CuentaId,
                        principalTable: "CuentasAhorro",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RetencionDeFondos_CuentaId",
                table: "RetencionDeFondos",
                column: "CuentaId");

            // Quién bloquea cuentas y retiene fondos: el Administrador y el Gerente, como en una base nueva.
            migrationBuilder.Sql(
                "UPDATE Roles SET Permisos = json_insert(Permisos, '$[#]', 'ahorros.bloquear') " +
                "WHERE Nombre IN ('Administrador', 'Gerente') " +
                "AND NOT EXISTS (SELECT 1 FROM json_each(Roles.Permisos) WHERE value = 'ahorros.bloquear')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                "UPDATE Roles SET Permisos = (SELECT json_group_array(value) FROM json_each(Roles.Permisos) " +
                "WHERE value <> 'ahorros.bloquear')");

            migrationBuilder.DropTable(
                name: "RetencionDeFondos");

            migrationBuilder.DropColumn(
                name: "BloqueoDeCreditos",
                table: "CuentasAhorro");

            migrationBuilder.DropColumn(
                name: "BloqueoDeDebitos",
                table: "CuentasAhorro");

            migrationBuilder.DropColumn(
                name: "MotivoBloqueoDeCreditos",
                table: "CuentasAhorro");

            migrationBuilder.DropColumn(
                name: "MotivoBloqueoDeDebitos",
                table: "CuentasAhorro");
        }
    }
}
