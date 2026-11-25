using System.Text;
using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Infraestructura.Datos.Conexion;

namespace SICAFIN.Infraestructura.Datos.Persistencia;

/// <summary>
/// Ejecutor de consultas SQL parametrizadas con Dapper sobre vistas <c>v_*</c> y reportes básicos
/// (U-01 CA-10, ADR-035). En lecturas sueltas abre y cierra su conexión sin pool (<c>ADR-039</c>);
/// dentro de escritura reutiliza la conexión y transacción de <see cref="ITransaccionUnidadDeTrabajo"/>.
/// </summary>
public sealed class ConsultaSql
{
    private readonly FabricaConexiones _fabrica;

    /// <summary>Inicializa el ejecutor y garantiza el registro de los manejadores de tipo.</summary>
    public ConsultaSql(FabricaConexiones fabrica)
    {
        ArgumentNullException.ThrowIfNull(fabrica);
        ManejadoresDeTipo.Registrar();
        _fabrica = fabrica;
    }

    /// <summary>Ejecuta una consulta de solo lectura abriendo y cerrando una conexión sin pool.</summary>
    public async Task<IReadOnlyList<T>> Consultar<T>(string sql, object? parametros = null, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sql);
        await using var conexion = _fabrica.Abrir();
        var comando = new CommandDefinition(sql, parametros, cancellationToken: ct);
        var filas = await conexion.QueryAsync<T>(comando).ConfigureAwait(false);
        return filas.AsList();
    }

    /// <summary>Ejecuta una consulta dentro de la conexión y transacción activa de escritura.</summary>
    public static async Task<IReadOnlyList<T>> ConsultarEnTransaccion<T>(
        ITransaccionUnidadDeTrabajo transaccion,
        string sql,
        object? parametros = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentException.ThrowIfNullOrWhiteSpace(sql);
        var comando = new CommandDefinition(sql, parametros, transaccion.Transaccion, cancellationToken: ct);
        var filas = await transaccion.Conexion.QueryAsync<T>(comando).ConfigureAwait(false);
        return filas.AsList();
    }

    /// <summary>Consulta una fila o <c>default</c> abriendo y cerrando una conexión sin pool.</summary>
    public async Task<T?> ConsultarUno<T>(string sql, object? parametros = null, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sql);
        await using var conexion = _fabrica.Abrir();
        var comando = new CommandDefinition(sql, parametros, cancellationToken: ct);
        return await conexion.QueryFirstOrDefaultAsync<T>(comando).ConfigureAwait(false);
    }

    /// <summary>Consulta una fila o <c>default</c> dentro de una transacción activa.</summary>
    public static async Task<T?> ConsultarUnoEnTransaccion<T>(
        ITransaccionUnidadDeTrabajo transaccion,
        string sql,
        object? parametros = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentException.ThrowIfNullOrWhiteSpace(sql);
        var comando = new CommandDefinition(sql, parametros, transaccion.Transaccion, cancellationToken: ct);
        return await transaccion.Conexion.QueryFirstOrDefaultAsync<T>(comando).ConfigureAwait(false);
    }

    /// <summary>Consulta un valor escalar abriendo y cerrando una conexión sin pool.</summary>
    public async Task<T?> ConsultarEscalar<T>(string sql, object? parametros = null, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sql);
        await using var conexion = _fabrica.Abrir();
        var comando = new CommandDefinition(sql, parametros, cancellationToken: ct);
        return await conexion.ExecuteScalarAsync<T>(comando).ConfigureAwait(false);
    }

    /// <summary>Consulta un valor escalar dentro de una transacción activa.</summary>
    public static async Task<T?> ConsultarEscalarEnTransaccion<T>(
        ITransaccionUnidadDeTrabajo transaccion,
        string sql,
        object? parametros = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentException.ThrowIfNullOrWhiteSpace(sql);
        var comando = new CommandDefinition(sql, parametros, transaccion.Transaccion, cancellationToken: ct);
        return await transaccion.Conexion.ExecuteScalarAsync<T>(comando).ConfigureAwait(false);
    }

    /// <summary>
    /// Extrae las consultas nombradas (<c>-- [CLAVE]</c>) desde
    /// <c>03_datos/modelo-fisico-sqlite/06_consultas_reportes_basicos.sql</c>.
    /// </summary>
    public static IReadOnlyDictionary<string, string> CargarConsultasReportesBasicos(string rutaArchivo)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rutaArchivo);
        var resultado = new Dictionary<string, string>(StringComparer.Ordinal);
        string? claveActual = null;
        var sqlActual = new StringBuilder();

        foreach (var linea in File.ReadLines(rutaArchivo))
        {
            if (linea.StartsWith("-- [", StringComparison.Ordinal))
            {
                var cierre = linea.IndexOf(']', 4);
                if (cierre > 4)
                {
                    GuardarBloque();
                    claveActual = linea[4..cierre];
                    continue;
                }
            }

            if (claveActual is not null && !linea.StartsWith("--", StringComparison.Ordinal))
            {
                sqlActual.AppendLine(linea);
            }
        }

        GuardarBloque();
        return resultado;

        void GuardarBloque()
        {
            if (claveActual is not null)
            {
                var sql = sqlActual.ToString().Trim();
                if (sql.Length > 0)
                {
                    resultado[claveActual] = sql;
                }

                sqlActual.Clear();
            }
        }
    }
}
