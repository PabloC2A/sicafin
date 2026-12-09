using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Dominio.Comun;

using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Modulos.Comun;

namespace SICAFIN.Pruebas.Infraestructura;

[Trait("Historia", "SCRUM-81")]
public sealed partial class TraductorErroresPruebas : BaseDePrueba
{
    private const string MensajeRegistroNoEliminable =
        "El registro no se puede eliminar. Consulte si corresponde una baja o un reverso.";

    private const string MensajeGenerico =
        "No se pudo completar la operación. Si el problema continúa, contacte al administrador.";

    [Fact]
    [Trait("Criterio", "SCRUM-81/CA-1")]
    [Trait("Criterio", "SCRUM-81/CA-2")]
    [Trait("Criterio", "SCRUM-81/CA-3")]
    public void CatalogoEmbebido_CubreRechazosDelEsquemaYCoincideConLasConstantes()
    {
        var ruta = RutasRepositorio.Ruta("database", "sqlite", "03_disparadores.sql");
        var rechazos = RechazoSql().Matches(File.ReadAllText(ruta));
        Assert.NotEmpty(rechazos);

        using var flujo = typeof(FabricaConexiones).Assembly.GetManifestResourceStream("catalogo_errores.json");
        Assert.NotNull(flujo);
        var catalogo = JsonSerializer.Deserialize<Dictionary<string, string>>(flujo);
        Assert.NotNull(catalogo);

        foreach (Match rechazo in rechazos)
        {
            Assert.True(rechazo.Groups[1].Success, $"El rechazo en la posición {rechazo.Index} no empieza con un código E-….");
            var codigo = rechazo.Groups[1].Value;
            Assert.True(catalogo.ContainsKey(codigo), $"El código {codigo} del esquema no está en el catálogo.");
        }

        var constantes = typeof(CodigosError).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(campo => campo.IsLiteral && campo.FieldType == typeof(string))
            .Select(campo => Assert.IsType<string>(campo.GetRawConstantValue()));
        Assert.Equal(constantes.Order(StringComparer.Ordinal), catalogo.Keys.Order(StringComparer.Ordinal));
        Assert.All(catalogo.Values, mensaje => Assert.False(string.IsNullOrWhiteSpace(mensaje)));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-81/CA-1")]
    [Trait("Criterio", "SCRUM-81/CA-2")]
    [Trait("Criterio", "SCRUM-81/CA-3")]
    public void DisparadorVigente_DevuelveCodigoYMensajeSeguroDesdeElModuloDelServicio()
    {
        using var proveedor = CrearProveedor();
        var traductor = proveedor.GetRequiredService<ITraductorErrores>();
        using var conexion = AbrirConexion();
        using var comando = conexion.CreateCommand();
        comando.CommandText = """
            DELETE FROM reg_parametro_normativo
            WHERE parametro_id = (SELECT parametro_id FROM reg_parametro_normativo LIMIT 1);
            """;

        var excepcion = Assert.Throws<SqliteException>(() => comando.ExecuteNonQuery());
        Assert.Contains("E-DAT-001: reg_parametro_normativo", excepcion.Message, StringComparison.Ordinal);
        var error = traductor.Traducir(excepcion);

        Assert.Equal(TipoError.Funcional, error.Tipo);
        Assert.Equal("E-DAT-001", error.Codigo);
        Assert.Equal(MensajeRegistroNoEliminable, error.Mensaje);
        Assert.DoesNotContain("reg_parametro_normativo", error.Mensaje, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("E-DAT-001: detalle distinto", "E-DAT-001", MensajeRegistroNoEliminable)]
    [InlineData("SQLite Error 19: 'E-DAT-001: otro detalle'.", "E-DAT-001", MensajeRegistroNoEliminable)]
    [InlineData("SQLite Error 19: 'detalle interno E-DAT-001: no es el prefijo'.", "E-DAT-000", MensajeGenerico)]
    [InlineData("E-PRB-999: código sin catálogo", "E-DAT-000", MensajeGenerico)]
    [Trait("Criterio", "SCRUM-81/CA-2")]
    [Trait("Criterio", "SCRUM-81/CA-3")]
    public void PrefijoDelRechazo_DeterminaLaTraduccionSinCopiarElDetalle(
        string mensajeMotor, string codigoEsperado, string mensajeEsperado)
    {
        using var proveedor = CrearProveedor();
        var traducido = proveedor.GetRequiredService<ITraductorErrores>().TraducirRechazoBase(19, mensajeMotor);

        Assert.Equal(TipoError.Funcional, traducido.Tipo);
        Assert.Equal(codigoEsperado, traducido.Codigo);
        Assert.Equal(mensajeEsperado, traducido.Mensaje);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-81/CA-1")]
    public void RestriccionUnica_DevuelveMensajeSeguroSinLaColumna()
    {
        using var proveedor = CrearProveedor();
        var traductor = proveedor.GetRequiredService<ITraductorErrores>();
        using var conexion = AbrirConexion();
        using var comando = conexion.CreateCommand();
        comando.CommandText = """
            CREATE TEMP TABLE prueba_restriccion (valor TEXT UNIQUE) STRICT;
            INSERT INTO prueba_restriccion VALUES ('dato privado');
            """;
        comando.ExecuteNonQuery();
        comando.CommandText = "INSERT INTO prueba_restriccion VALUES ('dato privado');";

        var excepcion = Assert.Throws<SqliteException>(() => comando.ExecuteNonQuery());
        Assert.Contains("prueba_restriccion.valor", excepcion.Message, StringComparison.Ordinal);
        var error = traductor.Traducir(excepcion);

        Assert.Equal(TipoError.Funcional, error.Tipo);
        Assert.Equal("E-DAT-DUPLICADO", error.Codigo);
        Assert.Equal("Ya existe un registro con esos datos. Consulte el registro existente o corrija los datos.", error.Mensaje);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-81/CA-2")]
    public void VigenciaCerrada_OrientaAConsultarElRegistroOCrearUnaVersion()
    {
        SesionDePrueba = Guid.Parse("01920000-0000-7000-8000-000000000001");
        using var proveedor = CrearProveedor();
        var traductor = proveedor.GetRequiredService<ITraductorErrores>();
        using var conexion = AbrirConexion();
        using var transaccion = conexion.BeginTransaction(deferred: false);
        using var comando = conexion.CreateCommand();
        comando.Transaction = transaccion;
        comando.Parameters.AddWithValue("$producto", Guid.CreateVersion7().ToString());
        comando.CommandText = """
            INSERT INTO cmp_producto_financiero (producto_id, tipo, codigo, nombre, vigente_desde, vigente_hasta)
            VALUES ($producto, 'AHORRO', 'PRUEBA-VIGENCIA', 'Producto de prueba', '2026-01-01', '2026-02-01');
            """;
        Assert.Equal(1, comando.ExecuteNonQuery());

        comando.CommandText = """
            UPDATE cmp_producto_financiero SET vigente_hasta = '2026-03-01' WHERE producto_id = $producto;
            """;
        var excepcion = Assert.Throws<SqliteException>(() => comando.ExecuteNonQuery());
        Assert.Contains("E-DAT-004: cmp_producto_financiero: la vigencia ya estaba cerrada", excepcion.Message, StringComparison.Ordinal);

        var error = traductor.Traducir(excepcion);

        Assert.Equal(TipoError.Funcional, error.Tipo);
        Assert.Equal("E-DAT-004", error.Codigo);
        Assert.Equal("La vigencia del registro ya está cerrada. Consulte el registro o cree una nueva versión si corresponde.", error.Mensaje);
        Assert.DoesNotContain("cmp_producto_financiero", error.Mensaje, StringComparison.Ordinal);
        Assert.DoesNotContain("SQLite", error.Mensaje, StringComparison.Ordinal);

        comando.CommandText = "SELECT vigente_hasta FROM cmp_producto_financiero WHERE producto_id = $producto;";
        Assert.Equal("2026-02-01", Assert.IsType<string>(comando.ExecuteScalar()));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-81/CA-1")]
    [Trait("Criterio", "SCRUM-81/CA-2")]
    public void ExcepcionNoSqlite_ConservaTrazaYMensajeSanitizadoEnLogInternoYSoloDevuelveCodigoGenerico()
    {
        var excepcion = LanzarExcepcionNoSqliteConDatosSensibles();

        var registros = new ConcurrentQueue<(string Mensaje, Exception? Excepcion)>();
        var servicios = new ServiceCollection();
        servicios.AddLogging(b => b.AddProvider(new ProveedorLogsConExcepcion(registros)));
        new ModuloComun().RegistrarServicios(servicios, new ConfigurationManager());
        using var proveedor = servicios.BuildServiceProvider();
        var traductor = proveedor.GetRequiredService<ITraductorErrores>();

        var error = traductor.Traducir(excepcion);

        Assert.Equal(TipoError.Tecnico, error.Tipo);
        Assert.Equal(CodigosError.PersistenciaGenerico, error.Codigo);
        Assert.Equal(MensajeGenerico, error.Mensaje);
        Assert.DoesNotContain("clave_secreta", error.Mensaje, StringComparison.Ordinal);
        Assert.DoesNotContain("1712345678", error.Mensaje, StringComparison.Ordinal);
        Assert.DoesNotContain("socio@caja.ec", error.Mensaje, StringComparison.Ordinal);

        Assert.True(registros.TryDequeue(out var log));
        Assert.Contains(CodigosError.PersistenciaGenerico, log.Mensaje, StringComparison.Ordinal);
        Assert.DoesNotContain("01920000-0000-7000-8000-000000000001", log.Mensaje, StringComparison.Ordinal);
        Assert.DoesNotContain("clave_secreta", log.Mensaje, StringComparison.Ordinal);
        Assert.DoesNotContain("1712345678", log.Mensaje, StringComparison.Ordinal);
        Assert.DoesNotContain("socio@caja.ec", log.Mensaje, StringComparison.Ordinal);

        Assert.NotNull(log.Excepcion);
        Assert.Contains(nameof(LanzarExcepcionNoSqliteConDatosSensibles), log.Excepcion.StackTrace, StringComparison.Ordinal);
        var textoExcepcion = log.Excepcion.ToString();
        Assert.Contains("InvalidOperationException", textoExcepcion, StringComparison.Ordinal);
        Assert.Contains(nameof(LanzarExcepcionNoSqliteConDatosSensibles), textoExcepcion, StringComparison.Ordinal);
        Assert.DoesNotContain("01920000-0000-7000-8000-000000000001", textoExcepcion, StringComparison.Ordinal);
        Assert.DoesNotContain("clave_secreta", textoExcepcion, StringComparison.Ordinal);
        Assert.DoesNotContain("tok_interno", textoExcepcion, StringComparison.Ordinal);
        Assert.DoesNotContain("1712345678", textoExcepcion, StringComparison.Ordinal);
        Assert.DoesNotContain("1790012345001", textoExcepcion, StringComparison.Ordinal);
        Assert.DoesNotContain("socio@caja.ec", textoExcepcion, StringComparison.Ordinal);

        // Compatibilidad del constructor heredado de 3 argumentos y el sumidero de 4 argumentos.
        string? detalleHeredado = null;
        Exception? excepcionCapturada = null;
        var traductorDirecto = new TraductorErrores(
            (_, _, detalle) => detalleHeredado = detalle,
            (_, _, _, ex) => excepcionCapturada = ex);

        var errorDirecto = traductorDirecto.Traducir(excepcion);
        Assert.Equal(CodigosError.PersistenciaGenerico, errorDirecto.Codigo);
        Assert.NotNull(detalleHeredado);
        Assert.Contains(nameof(LanzarExcepcionNoSqliteConDatosSensibles), detalleHeredado, StringComparison.Ordinal);
        Assert.Contains("Fallo interno en repositorio", detalleHeredado, StringComparison.Ordinal);
        Assert.Same(excepcion, excepcionCapturada);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static InvalidOperationException LanzarExcepcionNoSqliteConDatosSensibles()
    {
        try
        {
            throw new InvalidOperationException(
                "Fallo interno en repositorio con Password=clave_secreta cedula 1712345678 correo socio@caja.ec sesion 01920000-0000-7000-8000-000000000001",
                new ArgumentException("Detalle interno Token=tok_interno ruc 1790012345001"));
        }
        catch (InvalidOperationException ex)
        {
            return ex;
        }
    }

    private sealed class ProveedorLogsConExcepcion(ConcurrentQueue<(string Mensaje, Exception? Excepcion)> destino) : ILoggerProvider
    {
        public ILogger CreateLogger(string categoryName) => new LoggerConExcepcion(destino);

        public void Dispose()
        {
        }

        private sealed class LoggerConExcepcion(ConcurrentQueue<(string Mensaje, Exception? Excepcion)> destino) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(
                LogLevel logLevel,
                EventId eventId,
                TState state,
                Exception? exception,
                Func<TState, Exception?, string> formatter) =>
                destino.Enqueue((formatter(state, exception), exception));
        }
    }

    private static ServiceProvider CrearProveedor()
    {
        var servicios = new ServiceCollection();
        servicios.AddLogging();
        new ModuloComun().RegistrarServicios(servicios, new ConfigurationManager());
        return servicios.BuildServiceProvider();
    }

    [GeneratedRegex(@"\bRAISE\s*\(\s*(?:ABORT|FAIL|ROLLBACK)\s*,\s*(?:'(E-[A-Z0-9]+(?:-[A-Z0-9]+)+):)?",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex RechazoSql();
}
