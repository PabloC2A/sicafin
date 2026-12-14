using System.Globalization;
using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Dominio.Institucion;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.Regulacion;

/// <summary>Repositorio Dapper/SQLite para <c>cfg_capacidad</c> y <c>cfg_capacidad_institucion</c>.</summary>
public sealed class CapacidadInstitucionalRepositorio : ICapacidadInstitucionalRepositorio
{
    private const string SqlBase = """
        SELECT
            ci.capacidad_institucion_id AS CapacidadInstitucionId,
            c.capacidad_id              AS CapacidadId,
            c.codigo                    AS Codigo,
            c.nombre                    AS Nombre,
            c.categoria                 AS Categoria,
            c.puede_deshabilitarse      AS PuedeDeshabilitarse,
            c.permite_modalidad_externa AS PermiteModalidadExterna,
            c.descripcion               AS Descripcion,
            ci.estado                   AS Estado,
            ci.modalidad                AS Modalidad,
            ci.vigente_desde            AS VigenteDesde,
            ci.vigente_hasta            AS VigenteHasta,
            ci.motivo_cambio            AS MotivoCambio,
            ci.actualizado_por          AS ActualizadoPor,
            ci.actualizado_en           AS ActualizadoEn
        FROM cfg_capacidad c
        INNER JOIN cfg_capacidad_institucion ci ON ci.capacidad_id = c.capacidad_id
        """;

    private readonly ConsultaSql _consulta;

    /// <summary>Crea el repositorio.</summary>
    public CapacidadInstitucionalRepositorio(ConsultaSql consulta)
    {
        ArgumentNullException.ThrowIfNull(consulta);
        _consulta = consulta;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<CapacidadInstitucional>> ListarTodas(CancellationToken ct = default)
    {
        var filas = await _consulta.Consultar<FilaCapacidad>(
            $"{SqlBase} ORDER BY c.categoria, c.codigo",
            ct: ct).ConfigureAwait(false);
        return [.. filas.Select(Mapear)];
    }

    /// <inheritdoc />
    public async Task<CapacidadInstitucional?> ObtenerPorCodigo(string codigo, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(codigo);
        var fila = await _consulta.ConsultarUno<FilaCapacidad>(
            $"{SqlBase} WHERE c.codigo = @Codigo",
            new { Codigo = codigo.Trim().ToUpperInvariant() },
            ct).ConfigureAwait(false);
        return fila is null ? null : Mapear(fila);
    }

    /// <inheritdoc />
    public async Task<CapacidadInstitucional?> ObtenerPorCodigo(
        ITransaccionUnidadDeTrabajo tx,
        string codigo,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentException.ThrowIfNullOrWhiteSpace(codigo);
        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaCapacidad>(
            tx,
            $"{SqlBase} WHERE c.codigo = @Codigo",
            new { Codigo = codigo.Trim().ToUpperInvariant() },
            ct).ConfigureAwait(false);
        return fila is null ? null : Mapear(fila);
    }

    /// <inheritdoc />
    public async Task Actualizar(
        ITransaccionUnidadDeTrabajo tx,
        CapacidadInstitucional capacidad,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(capacidad);

        const string sql = """
            UPDATE cfg_capacidad_institucion
            SET estado = @Estado,
                modalidad = @Modalidad,
                vigente_desde = @VigenteDesde,
                vigente_hasta = @VigenteHasta,
                motivo_cambio = @MotivoCambio,
                actualizado_por = @ActualizadoPor,
                actualizado_en = @ActualizadoEn
            WHERE capacidad_institucion_id = @CapacidadInstitucionId
            """;

        var comando = new CommandDefinition(
            sql,
            new
            {
                CapacidadInstitucionId = capacidad.CapacidadInstitucionId.ToString("D"),
                Estado = FormatearEstado(capacidad.Estado),
                Modalidad = FormatearModalidad(capacidad.Modalidad),
                VigenteDesde = capacidad.VigenteDesde.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                VigenteHasta = capacidad.VigenteHasta?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                capacidad.MotivoCambio,
                ActualizadoPor = capacidad.ActualizadoPor?.ToString("D"),
                ActualizadoEn = capacidad.ActualizadoEn.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture),
            },
            tx.Transaccion,
            cancellationToken: ct);

        await tx.Conexion.ExecuteAsync(comando).ConfigureAwait(false);
    }

    private static CapacidadInstitucional Mapear(FilaCapacidad f) =>
        CapacidadInstitucional.Reconstruir(
            Guid.Parse(f.CapacidadInstitucionId),
            Guid.Parse(f.CapacidadId),
            f.Codigo,
            f.Nombre,
            ParsearCategoria(f.Categoria),
            f.PuedeDeshabilitarse != 0,
            f.PermiteModalidadExterna != 0,
            f.Descripcion,
            ParsearEstado(f.Estado),
            ParsearModalidad(f.Modalidad),
            DateOnly.ParseExact(f.VigenteDesde, "yyyy-MM-dd", CultureInfo.InvariantCulture),
            string.IsNullOrWhiteSpace(f.VigenteHasta)
                ? null
                : DateOnly.ParseExact(f.VigenteHasta, "yyyy-MM-dd", CultureInfo.InvariantCulture),
            f.MotivoCambio,
            string.IsNullOrWhiteSpace(f.ActualizadoPor) ? null : Guid.Parse(f.ActualizadoPor),
            DateTimeOffset.Parse(f.ActualizadoEn, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal));

    private static CategoriaCapacidad ParsearCategoria(string valor) => valor switch
    {
        "NUCLEO" => CategoriaCapacidad.Nucleo,
        "CONFIGURABLE" => CategoriaCapacidad.Configurable,
        "TRANSVERSAL" => CategoriaCapacidad.Transversal,
        "COMPLEMENTARIA" => CategoriaCapacidad.Complementaria,
        "EXTERNA" => CategoriaCapacidad.Externa,
        _ => throw new InvalidOperationException($"Categoría de capacidad desconocida: {valor}."),
    };

    private static EstadoCapacidadInstitucional ParsearEstado(string valor) => valor switch
    {
        "NO_CONFIGURADA" => EstadoCapacidadInstitucional.NoConfigurada,
        "CONFIGURACION" => EstadoCapacidadInstitucional.Configuracion,
        "ACTIVA" => EstadoCapacidadInstitucional.Activa,
        "EN_LIQUIDACION" => EstadoCapacidadInstitucional.EnLiquidacion,
        "SOLO_CONSULTA" => EstadoCapacidadInstitucional.SoloConsulta,
        "DESHABILITADA" => EstadoCapacidadInstitucional.Deshabilitada,
        _ => throw new InvalidOperationException($"Estado de capacidad desconocido: {valor}."),
    };

    private static string FormatearEstado(EstadoCapacidadInstitucional estado) => estado switch
    {
        EstadoCapacidadInstitucional.NoConfigurada => "NO_CONFIGURADA",
        EstadoCapacidadInstitucional.Configuracion => "CONFIGURACION",
        EstadoCapacidadInstitucional.Activa => "ACTIVA",
        EstadoCapacidadInstitucional.EnLiquidacion => "EN_LIQUIDACION",
        EstadoCapacidadInstitucional.SoloConsulta => "SOLO_CONSULTA",
        EstadoCapacidadInstitucional.Deshabilitada => "DESHABILITADA",
        _ => throw new ArgumentOutOfRangeException(nameof(estado), estado, null),
    };

    private static ModalidadCapacidad ParsearModalidad(string valor) => valor switch
    {
        "INTERNA" => ModalidadCapacidad.Interna,
        "EXTERNA" => ModalidadCapacidad.Externa,
        _ => throw new InvalidOperationException($"Modalidad de capacidad desconocida: {valor}."),
    };

    private static string FormatearModalidad(ModalidadCapacidad modalidad) => modalidad switch
    {
        ModalidadCapacidad.Interna => "INTERNA",
        ModalidadCapacidad.Externa => "EXTERNA",
        _ => throw new ArgumentOutOfRangeException(nameof(modalidad), modalidad, null),
    };

    private sealed class FilaCapacidad
    {
        public string CapacidadInstitucionId { get; set; } = string.Empty;
        public string CapacidadId { get; set; } = string.Empty;
        public string Codigo { get; set; } = string.Empty;
        public string Nombre { get; set; } = string.Empty;
        public string Categoria { get; set; } = string.Empty;
        public long PuedeDeshabilitarse { get; set; }
        public long PermiteModalidadExterna { get; set; }
        public string Descripcion { get; set; } = string.Empty;
        public string Estado { get; set; } = string.Empty;
        public string Modalidad { get; set; } = string.Empty;
        public string VigenteDesde { get; set; } = string.Empty;
        public string? VigenteHasta { get; set; }
        public string? MotivoCambio { get; set; }
        public string? ActualizadoPor { get; set; }
        public string ActualizadoEn { get; set; } = string.Empty;
    }
}
