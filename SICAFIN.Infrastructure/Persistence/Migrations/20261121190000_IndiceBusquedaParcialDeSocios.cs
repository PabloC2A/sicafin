using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace SICAFIN.Infrastructure.Persistence.Migrations;

[DbContext(typeof(SicafinDbContext))]
[Migration("20261121190000_IndiceBusquedaParcialDeSocios")]
public sealed class IndiceBusquedaParcialDeSocios : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // La clave entera del índice se conserva incluso si SQLite reasigna los rowid de Clientes al compactar.
        migrationBuilder.Sql("""
            CREATE TABLE ClientesBusquedaClaves (
                Fila INTEGER PRIMARY KEY,
                ClienteId TEXT NOT NULL UNIQUE
            );
            CREATE VIRTUAL TABLE ClientesBusqueda USING fts5(
                Nombre, Documento, NumeroCliente,
                content='', columnsize=0, tokenize='trigram'
            );

            INSERT INTO ClientesBusquedaClaves (ClienteId) SELECT Id FROM Clientes;
            INSERT INTO ClientesBusqueda (rowid, Nombre, Documento, NumeroCliente)
                SELECT claves.Fila, c.Nombres || ' ' || c.Apellidos, c.NumeroDocumento, c.NumeroCliente
                FROM Clientes AS c
                JOIN ClientesBusquedaClaves AS claves ON claves.ClienteId = c.Id;

            CREATE TRIGGER ClientesBusquedaInsertar AFTER INSERT ON Clientes BEGIN
                INSERT INTO ClientesBusquedaClaves (ClienteId) VALUES (NEW.Id);
                INSERT INTO ClientesBusqueda (rowid, Nombre, Documento, NumeroCliente)
                    SELECT Fila, NEW.Nombres || ' ' || NEW.Apellidos, NEW.NumeroDocumento, NEW.NumeroCliente
                    FROM ClientesBusquedaClaves WHERE ClienteId = NEW.Id;
            END;

            CREATE TRIGGER ClientesBusquedaActualizar
            AFTER UPDATE OF Id, Nombres, Apellidos, NumeroDocumento, NumeroCliente ON Clientes BEGIN
                INSERT INTO ClientesBusqueda (ClientesBusqueda, rowid, Nombre, Documento, NumeroCliente)
                    SELECT 'delete', Fila, OLD.Nombres || ' ' || OLD.Apellidos, OLD.NumeroDocumento, OLD.NumeroCliente
                    FROM ClientesBusquedaClaves WHERE ClienteId = OLD.Id;
                UPDATE ClientesBusquedaClaves SET ClienteId = NEW.Id WHERE ClienteId = OLD.Id;
                INSERT INTO ClientesBusqueda (rowid, Nombre, Documento, NumeroCliente)
                    SELECT Fila, NEW.Nombres || ' ' || NEW.Apellidos, NEW.NumeroDocumento, NEW.NumeroCliente
                    FROM ClientesBusquedaClaves WHERE ClienteId = NEW.Id;
            END;

            CREATE TRIGGER ClientesBusquedaEliminar AFTER DELETE ON Clientes BEGIN
                INSERT INTO ClientesBusqueda (ClientesBusqueda, rowid, Nombre, Documento, NumeroCliente)
                    SELECT 'delete', Fila, OLD.Nombres || ' ' || OLD.Apellidos, OLD.NumeroDocumento, OLD.NumeroCliente
                    FROM ClientesBusquedaClaves WHERE ClienteId = OLD.Id;
                DELETE FROM ClientesBusquedaClaves WHERE ClienteId = OLD.Id;
            END;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DROP TRIGGER ClientesBusquedaEliminar;
            DROP TRIGGER ClientesBusquedaActualizar;
            DROP TRIGGER ClientesBusquedaInsertar;
            DROP TABLE ClientesBusqueda;
            DROP TABLE ClientesBusquedaClaves;
            """);
    }
}
