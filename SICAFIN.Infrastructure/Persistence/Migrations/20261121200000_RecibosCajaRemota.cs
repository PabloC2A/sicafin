using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace SICAFIN.Infrastructure.Persistence.Migrations;

[DbContext(typeof(SicafinDbContext))]
[Migration("20261121200000_RecibosCajaRemota")]
public sealed class RecibosCajaRemota : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        CREATE TABLE RecibosCajaRemota (
            UsuarioId TEXT NOT NULL,
            Clave TEXT NOT NULL,
            Operacion TEXT NOT NULL,
            Huella TEXT NOT NULL,
            Recibo TEXT NOT NULL,
            PRIMARY KEY (UsuarioId, Clave)
        );
        """);

    protected override void Down(MigrationBuilder migrationBuilder)
        => migrationBuilder.Sql("DROP TABLE RecibosCajaRemota;");
}
