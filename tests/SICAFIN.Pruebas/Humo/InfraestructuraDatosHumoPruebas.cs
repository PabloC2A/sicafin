using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Humo;

[Trait("Categoria", "Humo")]
[Trait("Historia", "U-00")]
public sealed class InfraestructuraDatosHumoPruebas : BaseDePrueba
{
    [Fact]
    [Trait("Criterio", "U-00/CA-5")]
    public void InfraestructuraDatos_Carga() => Ensamblados.CargarYVerificar("SICAFIN.Infraestructura.Datos");

    [Fact]
    [Trait("Criterio", "U-00/CA-5")]
    public void MotorSqlite_EsSqlite3MultipleCiphers()
    {
        // Comprueba que el motor cargado es SQLite3 Multiple Ciphers y no un SQLite sin cifrado (ADR-031).
        using var conexion = AbrirConexion();
        using var comando = conexion.CreateCommand();
        comando.CommandText = "SELECT sqlite3mc_version();";

        var version = comando.ExecuteScalar() as string;

        Assert.False(string.IsNullOrWhiteSpace(version));
        Assert.Contains("SQLite3 Multiple Ciphers", version, StringComparison.OrdinalIgnoreCase);
    }
}
