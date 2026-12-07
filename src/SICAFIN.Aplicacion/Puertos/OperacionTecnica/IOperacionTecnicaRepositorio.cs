namespace SICAFIN.Aplicacion.Puertos.OperacionTecnica;

/// <summary>
/// Puerto de consultas operativas previas y posteriores a la migración de esquema
/// (<c>SCRUM-140 / CU-D16.2</c>).
/// </summary>
public interface IOperacionTecnicaRepositorio
{
    /// <summary>Cuenta los turnos de caja actualmente abiertos en <c>tes_turno_caja</c>.</summary>
    Task<long> ContarTurnosCajaAbiertos(ITransaccionUnidadDeTrabajo tx, CancellationToken ct = default);

    /// <summary>
    /// Cuenta las sesiones activas de otros usuarios distintas de la sesión administrativa actual
    /// y de la sesión técnica del sistema.
    /// </summary>
    Task<long> ContarOtrasSesionesActivas(
        ITransaccionUnidadDeTrabajo tx,
        Guid sesionActualId,
        Guid sesionTecnicaSistemaId,
        CancellationToken ct = default);

    /// <summary>Cuenta rupturas en la vista de integridad <c>v_aud_cadena_rota</c>.</summary>
    Task<long> ContarRupturasCadenaBitacora(ITransaccionUnidadDeTrabajo tx, CancellationToken ct = default);
}
