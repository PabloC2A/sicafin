using SICAFIN.Dominio.RegulacionYLimites;

namespace SICAFIN.Aplicacion.Puertos.RegulacionYLimites;

/// <summary>
/// Puerto de persistencia para la institución única configurada (<c>reg_institucion</c>;
/// SCRUM-34, ADR-035).
/// </summary>
public interface IInstitucionRepositorio
{
    /// <summary>Obtiene la institución configurada en la instalación, o <c>null</c> si aún no existe.</summary>
    Task<Institucion?> ObtenerUnica(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default);

    /// <summary>Inserta la única institución dentro de la transacción activa.</summary>
    Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        Institucion institucion,
        CancellationToken ct = default);
}

/// <summary>
/// Puerto de persistencia para la oficina única de la caja (<c>reg_oficina</c>;
/// SCRUM-34, ADR-035).
/// </summary>
public interface IOficinaRepositorio
{
    /// <summary>Obtiene la oficina asociada a la institución indicada.</summary>
    Task<Oficina?> ObtenerPorInstitucion(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid institucionId,
        CancellationToken ct = default);

    /// <summary>Obtiene la oficina por su identificador.</summary>
    Task<Oficina?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid oficinaId,
        CancellationToken ct = default);

    /// <summary>Inserta la oficina única dentro de la transacción activa.</summary>
    Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        Oficina oficina,
        CancellationToken ct = default);

    /// <summary>Actualiza dirección, referencia, parroquia y exhibición de autorización de la oficina.</summary>
    Task Actualizar(
        ITransaccionUnidadDeTrabajo transaccion,
        Oficina oficina,
        CancellationToken ct = default);

    /// <summary>Comprueba si la parroquia existe en el catálogo territorial <c>reg_parroquia</c>.</summary>
    Task<bool> ParroquiaExiste(
        ITransaccionUnidadDeTrabajo transaccion,
        string parroquiaId,
        CancellationToken ct = default);
}

/// <summary>
/// Puerto de persistencia para el vínculo común institucional (<c>reg_vinculo_comun</c>;
/// SCRUM-34, ADR-035).
/// </summary>
public interface IVinculoComunRepositorio
{
    /// <summary>Obtiene el vínculo común actualmente vigente (<c>vigente_hasta IS NULL</c>).</summary>
    Task<VinculoComun?> ObtenerVigentePorInstitucion(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid institucionId,
        CancellationToken ct = default);

    /// <summary>Lista el historial completo de vínculos comunes registrados para la institución.</summary>
    Task<IReadOnlyList<VinculoComun>> ListarPorInstitucion(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid institucionId,
        CancellationToken ct = default);

    /// <summary>Inserta un nuevo vínculo común dentro de la transacción activa.</summary>
    Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        VinculoComun vinculo,
        CancellationToken ct = default);

    /// <summary>Registra el cierre de vigencia (<c>vigente_hasta</c>) de un vínculo común previo.</summary>
    Task ActualizarVigencia(
        ITransaccionUnidadDeTrabajo transaccion,
        VinculoComun vinculo,
        CancellationToken ct = default);
}
