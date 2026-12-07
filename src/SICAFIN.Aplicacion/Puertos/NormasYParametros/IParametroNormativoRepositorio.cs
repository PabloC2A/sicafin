using SICAFIN.Dominio.RegulacionYLimites;

namespace SICAFIN.Aplicacion.Puertos.NormasYParametros;

/// <summary>Información normativa del artículo que fundamenta un parámetro o requisito.</summary>
public sealed record ArticuloNormaRegistro(
    Guid ArticuloId,
    Guid NormaId,
    string NumeroArticulo,
    EstadoVigenciaArticulo EstadoVigencia,
    DateOnly? FechaDerogacion,
    DateOnly NormaVigenteDesde,
    DateOnly? NormaVigenteHasta,
    int NivelJerarquico,
    string TipoNorma,
    string NumeroNorma);

/// <summary>Parámetro normativo acompañado de la jerarquía de su norma de respaldo.</summary>
public sealed record ParametroConNormaRegistro(
    ParametroNormativo Parametro,
    Guid NormaId,
    int NivelJerarquico,
    string NumeroNorma);

/// <summary>
/// Puerto de persistencia para <see cref="ParametroNormativo"/> (<c>reg_parametro_normativo</c>)
/// y <see cref="ValidacionJerarquica"/> (<c>reg_validacion_jerarquica</c>; <c>SCRUM-63</c>, <c>ADR-035</c>).
/// </summary>
public interface IParametroNormativoRepositorio
{
    /// <summary>Lista todas las versiones históricas y vigentes de un código de parámetro.</summary>
    Task<IReadOnlyList<ParametroNormativo>> ObtenerPorCodigo(
        ITransaccionUnidadDeTrabajo transaccion,
        string codigo,
        CancellationToken ct = default);

    /// <summary>Obtiene un parámetro normativo y su jerarquía por identificador.</summary>
    Task<ParametroConNormaRegistro?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid parametroId,
        CancellationToken ct = default);

    /// <summary>Obtiene el parámetro de norma superior (<c>nivel_jerarquico &lt; nivelInferior</c>) vigente o más reciente para el código.</summary>
    Task<ParametroConNormaRegistro?> ObtenerParametroSuperiorParaCodigo(
        ITransaccionUnidadDeTrabajo transaccion,
        string codigo,
        int nivelJerarquicoInferior,
        CancellationToken ct = default);

    /// <summary>Obtiene el artículo normativo y los metadatos de vigencia y jerarquía de su norma.</summary>
    Task<ArticuloNormaRegistro?> ObtenerArticuloConNorma(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid articuloId,
        CancellationToken ct = default);

    /// <summary>Cierra la vigencia de una versión abierta actualizando únicamente <c>vigente_hasta</c>.</summary>
    Task CerrarVigencia(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid parametroId,
        DateOnly vigenteHasta,
        CancellationToken ct = default);

    /// <summary>Inserta una nueva versión de parámetro normativo.</summary>
    Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        ParametroNormativo parametro,
        CancellationToken ct = default);

    /// <summary>Registra una validación jerárquica en <c>reg_validacion_jerarquica</c>.</summary>
    Task InsertarValidacionJerarquica(
        ITransaccionUnidadDeTrabajo transaccion,
        ValidacionJerarquica validacion,
        CancellationToken ct = default);

    /// <summary>
    /// Registra en <c>aud_bitacora_auditoria</c> (manteniendo el encadenamiento SHA-256) una
    /// validación jerárquica rechazada por contradecir una norma superior (<c>CA-2</c>, <c>CA-6</c>).
    /// </summary>
    Task RegistrarValidacionContradictoriaEnBitacora(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid validacionId,
        string valorNuevoJson,
        string motivo,
        DateTimeOffset fechaUtc,
        CancellationToken ct = default);

    /// <summary>Lista parámetros normativos en solo lectura.</summary>
    Task<IReadOnlyList<ParametroNormativo>> ListarParametros(
        string? codigo = null,
        bool soloVigentes = true,
        DateOnly? fechaConsulta = null,
        CancellationToken ct = default);
}
