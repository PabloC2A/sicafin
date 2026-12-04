using SICAFIN.Dominio.Comun;

namespace SICAFIN.Aplicacion.Puertos.RegulacionYLimites;

/// <summary>
/// Estado actual de saldo y créditos en la ventana vigente consultado desde <c>v_pla_tope_resu</c>
/// (<c>SCRUM-85</c> CA-4).
/// </summary>
public sealed record TopeResuCuentaDatos(
    Guid CuentaAhorroId,
    Guid SocioId,
    Dinero SaldoActual,
    Dinero CreditosVentana);

/// <summary>
/// Datos necesarios para registrar una alerta PLA en <c>pla_alerta_lavado</c> en estado
/// <c>PENDIENTE</c> tras un rechazo por límite normativo (<c>SCRUM-85</c> CA-5).
/// </summary>
public sealed record AlertaLavadoRegistro(
    Guid AlertaLavadoId,
    Guid? ContraparteId,
    Guid SenalId,
    DateOnly Fecha,
    Dinero Monto,
    string Motivo,
    Guid OficialId);

/// <summary>
/// Puerto de persistencia de soporte para verificación de límites normativos y registro de alertas
/// por rechazo de tope RESU dentro de transacciones <c>BEGIN IMMEDIATE</c> (<c>ADR-034</c>, <c>ADR-035</c>).
/// </summary>
public interface ILimitesNormativosRepositorio
{
    /// <summary>Obtiene la fecha operativa vigente en estado <c>ABIERTA</c> o <c>EN_CIERRE</c>.</summary>
    Task<DateOnly?> ObtenerFechaOperativaVigente(ITransaccionUnidadDeTrabajo tx, CancellationToken ct = default);

    /// <summary>Consulta el saldo y créditos en ventana de una cuenta desde <c>v_pla_tope_resu</c>.</summary>
    Task<TopeResuCuentaDatos?> ObtenerTopeResuCuenta(
        ITransaccionUnidadDeTrabajo tx,
        Guid cuentaAhorroId,
        CancellationToken ct = default);

    /// <summary>Cuenta las oficinas operativas registradas en <c>reg_oficina</c>.</summary>
    Task<int> ContarOficinas(ITransaccionUnidadDeTrabajo tx, CancellationToken ct = default);

    /// <summary>Obtiene el identificador del oficial de cumplimiento vigente en <paramref name="fecha"/>.</summary>
    Task<Guid?> ObtenerOficialCumplimientoVigente(
        ITransaccionUnidadDeTrabajo tx,
        DateOnly fecha,
        CancellationToken ct = default);

    /// <summary>Obtiene el identificador de una señal de alerta PLA por su código exacto.</summary>
    Task<Guid?> ObtenerSenalAlertaPorCodigo(
        ITransaccionUnidadDeTrabajo tx,
        string codigo,
        CancellationToken ct = default);

    /// <summary>Resuelve el identificador de contraparte vigente asociado al socio, si existe.</summary>
    Task<Guid?> ObtenerContrapartePorSocio(
        ITransaccionUnidadDeTrabajo tx,
        Guid socioId,
        CancellationToken ct = default);

    /// <summary>Inserta una alerta PLA en estado <c>PENDIENTE</c> y sin transacción asociada.</summary>
    Task InsertarAlertaLavado(
        ITransaccionUnidadDeTrabajo tx,
        AlertaLavadoRegistro alerta,
        CancellationToken ct = default);
}
