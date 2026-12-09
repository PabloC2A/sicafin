using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Dominio.Comun;

using static SQLitePCL.raw;

namespace SICAFIN.Infraestructura.Datos.Errores;

/// <summary>Traduce rechazos de persistencia a mensajes del catálogo en español ecuatoriano.</summary>
public sealed partial class TraductorErrores : ITraductorErrores
{
    // SQLitePCLRaw no expone aún el código extendido para tablas STRICT.
    private const int RestriccionTipoDeDato = 3091;

    private readonly Dictionary<string, string> _catalogo = CargarCatalogo();

    private readonly Action<string, int, string>? _registrarInterno;
    private readonly Action<string, int, string, Exception?>? _registrarConExcepcion;

    /// <summary>Inicializa el traductor con sumideros opcionales de diagnóstico interno.</summary>
    /// <param name="registrarInterno">Sumidero opcional heredado (código estable, código SQLite, detalle).</param>
    /// <param name="registrarConExcepcion">
    /// Sumidero opcional que recibe la excepción original y un detalle sin texto libre: el código
    /// <c>E-…</c> del rechazo, la descripción fija del código de motor SQLite o el tipo de la
    /// excepción ajena a SQLite (U-01 CA-14).
    /// </param>
    public TraductorErrores(
        Action<string, int, string>? registrarInterno = null,
        Action<string, int, string, Exception?>? registrarConExcepcion = null)
    {
        _registrarInterno = registrarInterno;
        _registrarConExcepcion = registrarConExcepcion;
    }

    /// <inheritdoc />
    public Error Traducir(Exception excepcion)
    {
        ArgumentNullException.ThrowIfNull(excepcion);

        for (Exception? actual = excepcion; actual is not null; actual = actual.InnerException)
        {
            if (actual is SqliteException sqlite)
            {
                return TraducirRechazoBaseInterno(sqlite.SqliteExtendedErrorCode, sqlite.Message, excepcion);
            }
        }

        return CrearError(
            CodigosError.PersistenciaGenerico,
            TipoError.Tecnico,
            -1,
            _registrarInterno is null ? string.Empty : excepcion.ToString(),
            excepcion,
            detalleSeguro: excepcion.GetType().FullName);
    }

    /// <inheritdoc />
    public Error TraducirRechazoBase(int codigoMotor, string mensajeMotor) =>
        TraducirRechazoBaseInterno(codigoMotor, mensajeMotor, excepcion: null);

    private Error TraducirRechazoBaseInterno(int codigoMotor, string mensajeMotor, Exception? excepcion)
    {
        var codigoPrimario = codigoMotor & 0xFF;
        var detalle = string.IsNullOrWhiteSpace(mensajeMotor) ? $"SQLite Error {codigoMotor}" : mensajeMotor;
        if (codigoPrimario == SQLITE_CONSTRAINT)
        {
            var coincidencia = CodigoDeRechazo().Match(mensajeMotor ?? string.Empty);
            if (coincidencia.Success)
            {
                var codigo = coincidencia.Groups[1].Value;
                return CrearError(codigo, TipoError.Funcional, codigoMotor, detalle, excepcion);
            }

            var codigoRestriccion = codigoMotor switch
            {
                SQLITE_CONSTRAINT_FOREIGNKEY => CodigosError.PersistenciaReferencia,
                SQLITE_CONSTRAINT_UNIQUE or SQLITE_CONSTRAINT_PRIMARYKEY or SQLITE_CONSTRAINT_ROWID
                    => CodigosError.PersistenciaDuplicado,
                SQLITE_CONSTRAINT_NOTNULL => CodigosError.PersistenciaObligatorio,
                SQLITE_CONSTRAINT_CHECK or RestriccionTipoDeDato => CodigosError.PersistenciaValidacion,
                _ => CodigosError.PersistenciaGenerico,
            };
            return CrearError(codigoRestriccion, TipoError.Funcional, codigoMotor, detalle, excepcion);
        }

        var codigoTecnico = codigoPrimario switch
        {
            SQLITE_BUSY or SQLITE_LOCKED => CodigosError.PersistenciaOcupada,
            SQLITE_ERROR or SQLITE_READONLY or SQLITE_IOERR or SQLITE_CORRUPT or SQLITE_FULL
                or SQLITE_CANTOPEN or SQLITE_NOTADB => CodigosError.PersistenciaMotor,
            _ => CodigosError.PersistenciaGenerico,
        };
        return CrearError(codigoTecnico, TipoError.Tecnico, codigoMotor, detalle, excepcion);
    }

    private Error CrearError(
        string codigo,
        TipoError tipo,
        int codigoMotor,
        string detalle,
        Exception? excepcion,
        string? detalleSeguro = null)
    {
        if (!_catalogo.TryGetValue(codigo, out var mensaje))
        {
            codigo = CodigosError.PersistenciaGenerico;
            mensaje = _catalogo[codigo];
        }

        _registrarInterno?.Invoke(codigo, codigoMotor, detalle);
        _registrarConExcepcion?.Invoke(codigo, codigoMotor, detalleSeguro ?? DescribirSinTextoLibre(codigoMotor, detalle), excepcion);
        return tipo == TipoError.Funcional ? Error.Funcional(codigo, mensaje) : Error.Tecnico(codigo, mensaje);
    }

    // El mensaje del motor puede repetir datos de la operación: de él solo sale el código del rechazo.
    private static string DescribirSinTextoLibre(int codigoMotor, string mensajeMotor)
    {
        var rechazo = CodigoDeRechazo().Match(mensajeMotor);
        if (rechazo.Success)
        {
            return rechazo.Groups[1].Value;
        }

        // El constructor estático de SqliteConnection inicializa una sola vez el proveedor nativo.
        RuntimeHelpers.RunClassConstructor(typeof(SqliteConnection).TypeHandle);
        return sqlite3_errstr(codigoMotor).utf8_to_string();
    }

    private static Dictionary<string, string> CargarCatalogo()
    {
        using var flujo = typeof(TraductorErrores).Assembly.GetManifestResourceStream("catalogo_errores.json")
            ?? throw new InvalidOperationException("No se encontró el catálogo de errores de persistencia.");
        return JsonSerializer.Deserialize<Dictionary<string, string>>(flujo)
            ?? throw new InvalidOperationException("El catálogo de errores de persistencia está vacío.");
    }

    [GeneratedRegex(@"\A(?:SQLite Error 19: ')?(E-[A-Z0-9]+(?:-[A-Z0-9]+)+):", RegexOptions.CultureInvariant)]
    private static partial Regex CodigoDeRechazo();
}
