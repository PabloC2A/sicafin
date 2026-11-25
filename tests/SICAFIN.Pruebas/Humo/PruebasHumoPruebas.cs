using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Humo;

/// <summary>Humo del propio proyecto de pruebas: la copia temporal de la base (U-00 CA-3).</summary>
[Trait("Categoria", "Humo")]
[Trait("Historia", "U-00")]
public sealed class PruebasHumoPruebas : BaseDePrueba
{
    [Fact]
    [Trait("Criterio", "U-00/CA-5")]
    public void Pruebas_Carga() => Ensamblados.CargarYVerificar("SICAFIN.Pruebas");

    [Fact]
    [Trait("Criterio", "U-00/CA-3")]
    public void Copia_EsIndependienteDeLaBaseEntregada()
    {
        Assert.NotEqual(Path.GetFullPath(RutasRepositorio.BaseEntregada), Path.GetFullPath(RutaBase));
        Assert.StartsWith(Path.GetFullPath(Path.GetTempPath()), Path.GetFullPath(RutaBase), StringComparison.OrdinalIgnoreCase);
        Assert.Equal(Huella(RutasRepositorio.BaseEntregada), Huella(RutaBase));
    }

    [Fact]
    [Trait("Criterio", "U-00/CA-3")]
    public void Conexion_AplicaLosPragmasDelEsquema()
    {
        using var conexion = AbrirConexion();

        // Los siete pragmas de 00_pragmas.sql, con el valor que deja SQLite tras aplicarlos.
        Assert.Equal(1L, Escalar(conexion, "PRAGMA foreign_keys;"));
        Assert.Equal("wal", Escalar(conexion, "PRAGMA journal_mode;"));
        Assert.Equal(2L, Escalar(conexion, "PRAGMA synchronous;"));         // FULL
        Assert.Equal(5000L, Escalar(conexion, "PRAGMA busy_timeout;"));
        Assert.Equal(2L, Escalar(conexion, "PRAGMA temp_store;"));          // MEMORY
        Assert.Equal(-16000L, Escalar(conexion, "PRAGMA cache_size;"));
        Assert.Equal(0L, Escalar(conexion, "PRAGMA recursive_triggers;"));
        Assert.Equal("ok", Escalar(conexion, "PRAGMA integrity_check;"));
    }

    [Fact]
    [Trait("Criterio", "U-00/CA-3")]
    public void EscribirEnLaCopia_NoModificaLaBaseEntregada()
    {
        var huellaOriginal = Huella(RutasRepositorio.BaseEntregada);

        using (var conexion = AbrirConexion())
        using (var comando = conexion.CreateCommand())
        {
            comando.CommandText = "CREATE TABLE prueba_humo (id INTEGER PRIMARY KEY) STRICT; INSERT INTO prueba_humo VALUES (1);";
            comando.ExecuteNonQuery();
        }

        Assert.Equal(huellaOriginal, Huella(RutasRepositorio.BaseEntregada));
    }

    private static object? Escalar(Microsoft.Data.Sqlite.SqliteConnection conexion, string sql)
    {
        using var comando = conexion.CreateCommand();
        comando.CommandText = sql;
        return comando.ExecuteScalar();
    }
}
