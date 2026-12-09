using SICAFIN.Dominio.Catalogos;
using SICAFIN.Dominio.GestionDocumental;

namespace SICAFIN.Aplicacion.Puertos.TiposCompartidos;

/// <summary>
/// Puerto de persistencia para los entes reguladores emisores de catálogos
/// (<c>reg_ente_regulador</c>; SCRUM-36, ADR-035).
/// </summary>
public interface IEnteReguladorRepositorio
{
    /// <summary>Obtiene un ente por su código único normalizado, o <c>null</c> si aún no existe.</summary>
    Task<EnteRegulador?> ObtenerPorCodigo(
        ITransaccionUnidadDeTrabajo transaccion,
        string codigo,
        CancellationToken ct = default);

    /// <summary>Lista todos los entes reguladores registrados.</summary>
    Task<IReadOnlyList<EnteRegulador>> Listar(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default);

    /// <summary>Inserta un nuevo ente regulador dentro de la transacción activa.</summary>
    Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        EnteRegulador ente,
        CancellationToken ct = default);
}

/// <summary>
/// Puerto de persistencia para catálogos externos, sus valores vigentes y homologaciones
/// (<c>cmp_catalogo_externo</c>, <c>cmp_valor_catalogo</c>, <c>cmp_homologacion_codigo</c>; SCRUM-36).
/// </summary>
public interface ICatalogoExternoRepositorio
{
    /// <summary>Obtiene un catálogo externo por su clave natural <c>(ente_id, numero, version_fuente)</c>.</summary>
    Task<CatalogoExterno?> ObtenerPorClave(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid enteId,
        string numero,
        string versionFuente,
        CancellationToken ct = default);

    /// <summary>Lista catálogos externos (opcionalmente filtrados por ente) con sus valores y homologaciones.</summary>
    Task<IReadOnlyList<CatalogoExterno>> Listar(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid? enteId = null,
        bool incluirDetalle = true,
        CancellationToken ct = default);

    /// <summary>Lista los valores pertenecientes a un catálogo.</summary>
    Task<IReadOnlyList<ValorCatalogo>> ListarValoresPorCatalogo(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid catalogoId,
        CancellationToken ct = default);

    /// <summary>Lista las homologaciones asociadas a los valores de un catálogo.</summary>
    Task<IReadOnlyList<HomologacionCodigo>> ListarHomologacionesPorCatalogo(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid catalogoId,
        CancellationToken ct = default);

    /// <summary>
    /// Lista homologaciones por lista interna vigentes para el catálogo en la fecha operativa (filtrando opcionalmente por número de catálogo, código de ente o identificador de catálogo).
    /// </summary>
    Task<IReadOnlyList<(HomologacionCodigo Homologacion, ValorCatalogo Valor, string CatalogoNumero)>> ListarParaTraduccion(
        ITransaccionUnidadDeTrabajo transaccion,
        string listaInterna,
        DateOnly fechaOperativa,
        string? catalogoNumero = null,
        string? enteCodigo = null,
        Guid? catalogoId = null,
        CancellationToken ct = default);

    /// <summary>Inserta un catálogo externo junto con sus valores y homologaciones.</summary>
    Task InsertarCatalogo(
        ITransaccionUnidadDeTrabajo transaccion,
        CatalogoExterno catalogo,
        CancellationToken ct = default);

    /// <summary>Agrega valores y homologaciones nuevos a un catálogo existente.</summary>
    Task InsertarValoresYHomologaciones(
        ITransaccionUnidadDeTrabajo transaccion,
        IReadOnlyList<ValorCatalogo> valores,
        IReadOnlyList<HomologacionCodigo> homologaciones,
        CancellationToken ct = default);
}

/// <summary>
/// Puerto de persistencia para políticas de retención documental
/// (<c>aud_politica_retencion</c>; SCRUM-36, ADR-035).
/// </summary>
public interface IPoliticaRetencionRepositorio
{
    /// <summary>Lista todas las políticas de retención configuradas.</summary>
    Task<IReadOnlyList<PoliticaRetencion>> Listar(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default);

    /// <summary>Verifica si existe el artículo normativo referenciado en <c>reg_articulo_norma</c>.</summary>
    Task<bool> ArticuloExiste(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid articuloId,
        CancellationToken ct = default);

    /// <summary>Inserta una política de retención documental dentro de la transacción activa.</summary>
    Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        PoliticaRetencion politica,
        CancellationToken ct = default);
}
