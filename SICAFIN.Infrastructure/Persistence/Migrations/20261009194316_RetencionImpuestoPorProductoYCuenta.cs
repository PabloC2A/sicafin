using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SICAFIN.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RetencionImpuestoPorProductoYCuenta : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "GrupoImpuestoId",
                table: "ProductosAhorro",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "RetieneImpuesto",
                table: "ProductosAhorro",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "GrupoImpuestoId",
                table: "CuentasAhorro",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "RetieneImpuesto",
                table: "CuentasAhorro",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            // Hasta ahora toda cuenta retenía con el grupo RETENCION_RENTA, sin importar su producto. Para que ningún
            // producto ni cuenta existente deje de retener solo por migrar, cada producto adopta ese grupo (si existe)
            // y cada cuenta copia la configuración de su producto, que es lo que hará al abrirse de aquí en adelante.
            migrationBuilder.Sql("""
                UPDATE ProductosAhorro
                SET RetieneImpuesto = 1,
                    GrupoImpuestoId = (SELECT Id FROM GruposImpuestos WHERE Nombre = 'RETENCION_RENTA' LIMIT 1)
                WHERE EXISTS (SELECT 1 FROM GruposImpuestos WHERE Nombre = 'RETENCION_RENTA');
                """);

            migrationBuilder.Sql("""
                UPDATE CuentasAhorro
                SET RetieneImpuesto = (SELECT p.RetieneImpuesto FROM ProductosAhorro p WHERE p.Id = CuentasAhorro.ProductoAhorroId),
                    GrupoImpuestoId = (SELECT p.GrupoImpuestoId FROM ProductosAhorro p WHERE p.Id = CuentasAhorro.ProductoAhorroId)
                WHERE EXISTS (SELECT 1 FROM ProductosAhorro p WHERE p.Id = CuentasAhorro.ProductoAhorroId);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "GrupoImpuestoId",
                table: "ProductosAhorro");

            migrationBuilder.DropColumn(
                name: "RetieneImpuesto",
                table: "ProductosAhorro");

            migrationBuilder.DropColumn(
                name: "GrupoImpuestoId",
                table: "CuentasAhorro");

            migrationBuilder.DropColumn(
                name: "RetieneImpuesto",
                table: "CuentasAhorro");
        }
    }
}
