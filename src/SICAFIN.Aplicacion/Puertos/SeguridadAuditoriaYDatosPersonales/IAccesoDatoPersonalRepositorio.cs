using SICAFIN.Dominio.SeguridadAuditoriaYDatosPersonales;

namespace SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;

/// <summary>
/// Puerto transaccional de persistencia de accesos a datos personales del titular
/// (<c>aud_log_acceso_dato</c>; <c>SCRUM-62</c>, <c>SCRUM-110</c>, <c>ADR-035</c>).
/// </summary>
public interface IAccesoDatoPersonalRepositorio
{
    /// <summary>Inserta un registro inmutable de acceso a dato personal dentro de la transacción activa.</summary>
    Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        AccesoDatoPersonal acceso,
        CancellationToken ct = default);

    /// <summary>Lista los accesos registrados para un socio ordenados del más reciente al más antiguo.</summary>
    Task<IReadOnlyList<AccesoDatoPersonal>> ListarPorSocio(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid socioId,
        CancellationToken ct = default);
}
