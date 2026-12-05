using System.Globalization;
using System.Security.Cryptography;
using Microsoft.Data.Sqlite;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Operacion;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Infraestructura;

[Trait("Historia", "SCRUM-87")]
public sealed class RespaldoImagenAutonomaPruebas : BaseDePrueba
{
    [Theory]
    [InlineData("activa.db")]
    [InlineData("activa.db-wal")]
    [InlineData("activa.db-shm")]
    [InlineData("activa.rpo.json")]
    public async Task GenerarCopia_RechazaRutaDeBaseActivaYConservaBytes(string nombreDestino)
    {
        var clave = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        var ruta = Path.Combine(CarpetaTemporal, "activa.db");
        using (var conexion = new SqliteConnection(new SqliteConnectionStringBuilder(FabricaConexiones.CadenaConexion(ruta, clave)) { Mode = SqliteOpenMode.ReadWriteCreate }.ToString()))
        {
            conexion.Open();
            FuncionesSql.Registrar(conexion, () => Guid.Parse("01920000-0000-7000-8000-000000000001"));
            Ejecutar(conexion, "PRAGMA application_id = 1129463873; PRAGMA foreign_keys = ON;");
            Ejecutar(conexion, $"PRAGMA user_version = {FabricaConexiones.VersionEsquemaActual.ToString(CultureInfo.InvariantCulture)};");
            using (var transaccion = conexion.BeginTransaction(deferred: false))
            using (var comando = conexion.CreateCommand())
            {
                comando.Transaction = transaccion;
                comando.CommandText = File.ReadAllText(RutasRepositorio.Ruta("database", "sqlite", "schema_completo.sql"));
                comando.ExecuteNonQuery();
                transaccion.Commit();
            }
            Ejecutar(conexion, File.ReadAllText(RutasRepositorio.Ruta("database", "sqlite", "05_semilla.sql")));
            Ejecutar(conexion, "PRAGMA auto_vacuum = INCREMENTAL; VACUUM; PRAGMA journal_mode = WAL;");
        }
        var fabrica = new FabricaConexiones(new OpcionesConexion { RutaBase = ruta, ClaveBase = clave, Proteccion = ProteccionClave.Ninguna }, () => null);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        var bytes = File.ReadAllBytes(ruta);
        var resultado = await new RespaldoBase(fabrica, TimeProvider.System).GenerarCopia(Path.Combine(CarpetaTemporal, ".", nombreDestino), TestContext.Current.CancellationToken);
        Assert.True(resultado.EsFallo);
        Assert.Equal("E-OPE-RESPALDO-RUTA", resultado.Error.Codigo);
        Assert.Equal(bytes, File.ReadAllBytes(ruta));

        if (nombreDestino == "activa.db")
        {
            var servicio = new RespaldoBase(fabrica, TimeProvider.System);
            var copia = await servicio.GenerarCopia(Path.Combine(CarpetaTemporal, "copia.db"), TestContext.Current.CancellationToken);
            Assert.True(copia.EsExito, copia.EsFallo ? copia.Error.Mensaje : string.Empty);
            var verificacion = await servicio.VerificarCopia(copia.Valor.Ruta, copia.Valor.HuellaSha256, TestContext.Current.CancellationToken);
            Assert.True(verificacion.EsExito && verificacion.Valor);
            var otraFabrica = new FabricaConexiones(new OpcionesConexion { RutaBase = Path.Combine(CarpetaTemporal, "otra", "caja.db"), ClaveBase = clave, Proteccion = ProteccionClave.Ninguna }, () => null);
            var restauracion = await new RespaldoBase(otraFabrica, TimeProvider.System).Restaurar(copia.Valor.Ruta, copia.Valor.HuellaSha256, TestContext.Current.CancellationToken);
            Assert.True(restauracion.EsExito, restauracion.EsFallo ? restauracion.Error.Mensaje : string.Empty);
            File.WriteAllBytes(copia.Valor.Ruta + "-wal", []);
            var noAutonoma = await servicio.VerificarCopia(copia.Valor.Ruta, copia.Valor.HuellaSha256, TestContext.Current.CancellationToken);
            Assert.True(noAutonoma.EsFallo);
            Assert.Equal("E-OPE-RESPALDO-NO-AUTONOMO", noAutonoma.Error.Codigo);
        }
    }
    private static void Ejecutar(SqliteConnection conexion, string sql)
    {
        using var comando = conexion.CreateCommand();
        comando.CommandText = sql;
        comando.ExecuteNonQuery();
    }
}
