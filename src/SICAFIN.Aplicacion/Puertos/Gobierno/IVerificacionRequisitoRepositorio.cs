using SICAFIN.Dominio.PersonasSociosYOrganos;

namespace SICAFIN.Aplicacion.Puertos.Gobierno;

/// <summary>Dignatario reconstruido junto con su estado vigente de ejercicio en el cargo.</summary>
public sealed record DignatarioContexto(Dignatario Dignatario, bool EnFunciones);

/// <summary>Conteo de vocales principales y suplentes en funciones para evaluar composición del órgano.</summary>
public sealed record ComposicionOrganoConteo(int Principales, int Suplentes);

/// <summary>
/// Puerto de persistencia transaccional para verificación de requisitos del cargo
/// (<c>gob_verificacion_requisito</c>, <c>gob_dignatario</c>; <c>SCRUM-107</c>, <c>ADR-035</c>).
/// </summary>
public interface IVerificacionRequisitoRepositorio
{
    /// <summary>Obtiene el dignatario y su órgano institucional por identificador.</summary>
    Task<DignatarioContexto?> ObtenerDignatario(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid dignatarioId,
        CancellationToken ct = default);

    /// <summary>Lista las verificaciones históricas de requisitos de un dignatario en orden cronológico.</summary>
    Task<IReadOnlyList<VerificacionRequisito>> ListarPorDignatario(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid dignatarioId,
        CancellationToken ct = default);

    /// <summary>Cuenta vocales principales y suplentes en funciones del órgano indicado.</summary>
    Task<ComposicionOrganoConteo> ContarComposicionOrgano(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid organoId,
        CancellationToken ct = default);

    /// <summary>Obtiene la fecha operativa vigente (<c>ABIERTA</c> para escrituras; opcionalmente <c>EN_CIERRE</c> para lectura).</summary>
    Task<DateOnly?> ObtenerFechaOperativa(
        ITransaccionUnidadDeTrabajo transaccion,
        bool soloAbierta,
        CancellationToken ct = default);

    /// <summary>Verifica si existe la política de retención documental en <c>aud_politica_retencion</c>.</summary>
    Task<bool> PoliticaRetencionExiste(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid politicaRetencionId,
        CancellationToken ct = default);

    /// <summary>Inserta una verificación de requisito en <c>gob_verificacion_requisito</c>.</summary>
    Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid verificacionId,
        VerificacionRequisito verificacion,
        CancellationToken ct = default);
}
