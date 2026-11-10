using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SICAFIN.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LibroMovimientosAhorro : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "MontoSobregiro",
                table: "MovimientoAhorro",
                type: "TEXT",
                precision: 19,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<Guid>(
                name: "OperacionId",
                table: "MovimientoAhorro",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "SaldoPosterior",
                table: "MovimientoAhorro",
                type: "TEXT",
                precision: 19,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            // El saldo corriente de los renglones que ya existían se reconstruye en el orden en que se registraron (Fecha y
            // rowid, que desempata los de un mismo instante). Se suma en centavos enteros para que el redondeo no acumule
            // error. El sobregiro no existía antes: ningún débito pudo dejar una cuenta bajo cero, así que MontoSobregiro
            // queda en cero. El último renglón de cada cuenta tiene que igualar su saldo; lo verifica la prueba de migración.
            migrationBuilder.Sql(@"
                UPDATE MovimientoAhorro
                SET SaldoPosterior = (
                    SELECT printf('%.2f',
                        SUM(CASE WHEN previo.Tipo IN ('Deposito', 'Interes') THEN 1 ELSE -1 END
                            * ROUND(previo.Monto * 100)) / 100.0)
                    FROM MovimientoAhorro AS previo
                    WHERE previo.CuentaId = MovimientoAhorro.CuentaId
                      AND (previo.Fecha < MovimientoAhorro.Fecha
                           OR (previo.Fecha = MovimientoAhorro.Fecha AND previo.rowid <= MovimientoAhorro.rowid)));");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "MontoSobregiro",
                table: "MovimientoAhorro");

            migrationBuilder.DropColumn(
                name: "OperacionId",
                table: "MovimientoAhorro");

            migrationBuilder.DropColumn(
                name: "SaldoPosterior",
                table: "MovimientoAhorro");
        }
    }
}
