using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.PersonasSociosYOrganos;

namespace SICAFIN.Aplicacion.Puertos.CajaYTesoreria;

/// <summary>Resumen de socio consultado para cobro de cargos en ventanilla (<c>CU-D1.5</c>).</summary>
public sealed record SocioResumenCobro(
    Guid SocioId,
    Guid PersonaId,
    string NumeroSocio,
    string Identificacion,
    string NombreTitular,
    string EstadoSocio);

/// <summary>Proyección de un cargo pendiente del socio con su concepto aprobado (<c>per_cargo_socio</c>, <c>per_concepto_cargo</c>).</summary>
public sealed record CargoPendienteSocioResumen(
    Guid CargoSocioId,
    Guid ConceptoId,
    string CodigoConcepto,
    string TipoValor,
    Guid? SesionId,
    DateOnly Fecha,
    long ValorCentavos,
    long PagadoCentavos,
    long SaldoPendienteCentavos,
    string Estado,
    Guid? ResolucionId);

/// <summary>Contexto transaccional del cargo al socio previo a su cobro (<c>CU-D1.5</c>).</summary>
public sealed record CargoSocioCobroContexto(
    CargoSocio Cargo,
    string CodigoConcepto,
    Guid? ResolucionConceptoId);

/// <summary>Definición de tipo de transacción consultada para cobro de cargo al socio (<c>tes_tipo_transaccion</c>).</summary>
public sealed record TipoTransaccionCobroCargoDatos(
    Guid TipoId,
    string Codigo,
    bool AfectaEfectivo,
    bool PermitidaNorma,
    bool RequiereDobleFirma,
    Dinero MontoDobleFirma);

/// <summary>Datos inmutables de la intención financiera de un cobro de cargo con doble firma (<c>aud_intencion_financiera</c>).</summary>
public sealed record IntencionFinancieraCobroCargoEntrada(
    Guid IntencionFinancieraId,
    int Version,
    string TipoOperacion,
    Guid CargoSocioId,
    Guid ConceptoId,
    long MontoCentavos,
    Guid TurnoId,
    DateOnly FechaOperativa,
    Guid SolicitanteId,
    string PayloadCanonicoJson,
    string HuellaIntencion,
    DateTimeOffset CreadaEnUtc);

/// <summary>Datos de creación de una solicitud pendiente de doble firma (<c>aud_solicitud_aprobacion</c>).</summary>
public sealed record SolicitudAprobacionCobroCargoEntrada(
    Guid SolicitudAprobacionId,
    string Operacion,
    string Tabla,
    string RegistroId,
    Guid SolicitanteId,
    DateTimeOffset FechaSolicitudUtc,
    Guid IntencionFinancieraId);

/// <summary>Contexto consolidado de una solicitud de aprobación y su intención inmutable (<c>CU-D1.5</c> CA-7).</summary>
public sealed record SolicitudAprobacionCobroCargoContexto(
    Guid SolicitudAprobacionId,
    string Operacion,
    string Tabla,
    string RegistroId,
    Guid SolicitanteId,
    Guid? AprobadorId,
    string Estado,
    DateTimeOffset FechaSolicitudUtc,
    DateTimeOffset? FechaResolucionUtc,
    Guid? IntencionFinancieraId,
    string? TipoOperacionIntencion,
    Guid? CargoSocioIdIntencion,
    Guid? ConceptoIdIntencion,
    long? MontoCentavosIntencion,
    Guid? TurnoIdIntencion,
    DateOnly? FechaOperativaIntencion,
    Guid? SolicitanteIdIntencion,
    string? HuellaIntencion,
    bool Consumida);

/// <summary>
/// Puerto de persistencia transaccional para consulta y cobro de cargos del socio en ventanilla
/// (<c>per_cargo_socio</c>, <c>per_concepto_cargo</c>, <c>tes_turno_caja</c>; <c>SCRUM-56 / CU-D1.5</c>, <c>ADR-035</c>).
/// </summary>
public interface ICobroCargoSocioRepositorio
{
    /// <summary>Busca al socio por identificador, número de socio o identificación de persona.</summary>
    Task<SocioResumenCobro?> ObtenerSocioParaCobro(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid? socioId,
        string? numeroSocio,
        string? identificacion,
        CancellationToken ct = default);

    /// <summary>Lista los cargos en estado <c>PENDIENTE</c> con saldo por cobrar del socio.</summary>
    Task<IReadOnlyList<CargoPendienteSocioResumen>> ListarCargosPendientesSocio(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid socioId,
        CancellationToken ct = default);

    /// <summary>Obtiene el cargo al socio y los datos de su concepto aprobado para validación y cobro.</summary>
    Task<CargoSocioCobroContexto?> ObtenerCargoParaCobro(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid cargoSocioId,
        CancellationToken ct = default);

    /// <summary>Obtiene el tipo de transacción por su código canónico en <c>tes_tipo_transaccion</c>.</summary>
    Task<TipoTransaccionCobroCargoDatos?> ObtenerTipoTransaccionPorCodigo(
        ITransaccionUnidadDeTrabajo transaccion,
        string codigo,
        CancellationToken ct = default);

    /// <summary>Persiste la intención inmutable en <c>aud_intencion_financiera</c> y su solicitud pendiente en <c>aud_solicitud_aprobacion</c>.</summary>
    Task RegistrarIntencionYSolicitudAprobacion(
        ITransaccionUnidadDeTrabajo transaccion,
        IntencionFinancieraCobroCargoEntrada intencion,
        SolicitudAprobacionCobroCargoEntrada solicitud,
        CancellationToken ct = default);

    /// <summary>Obtiene una solicitud de aprobación con su intención financiera inmutable y estado de consumo en <c>tes_transaccion</c>.</summary>
    Task<SolicitudAprobacionCobroCargoContexto?> ObtenerSolicitudAprobacion(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid solicitudAprobacionId,
        CancellationToken ct = default);

    /// <summary>Actualiza <c>pagado</c> y <c>estado</c> del cargo al socio de forma atómica.</summary>
    Task<bool> ActualizarPagoCargo(
        ITransaccionUnidadDeTrabajo transaccion,
        CargoSocio cargo,
        CancellationToken ct = default);

    /// <summary>Actualiza <c>tes_turno_caja.saldo_sistema</c> sumando el efectivo cobrado.</summary>
    Task IncrementarSaldoSistemaTurno(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid turnoId,
        Dinero monto,
        CancellationToken ct = default);
}
