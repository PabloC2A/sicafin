using SICAFIN.Dominio.ProteccionDatos;
using SICAFIN.Dominio.Socios;

namespace SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;

/// <summary>Evaluación del deber legal de conservación documental para un socio titular (<c>CA-3</c>).</summary>
public sealed record ContextoConservacionTitular(
    bool TieneCuentasAhorro,
    bool TieneCreditos,
    bool TieneConsentimientos,
    DateOnly? FechaUltimaOperacion,
    int AniosConservacionFisico,
    int AniosConservacionDigital,
    bool SubsisteConservacionLegal,
    string ResumenSustento);

/// <summary>Dirección del propio titular incluida en exportación de portabilidad.</summary>
public sealed record DireccionPortabilidad(
    string Tipo,
    string ParroquiaId,
    string Direccion,
    string? Referencia,
    DateOnly VigenteDesde,
    DateOnly? VigenteHasta);

/// <summary>Medio de contacto del propio titular incluido en exportación de portabilidad.</summary>
public sealed record ContactoPortabilidad(
    string Tipo,
    string Valor,
    bool Principal);

/// <summary>Consentimiento LOPDP del propio titular incluido en exportación de portabilidad.</summary>
public sealed record ConsentimientoPortabilidad(
    Guid ConsentimientoId,
    string Finalidad,
    bool Otorgado,
    DateTimeOffset FechaUtc);

/// <summary>Cuenta de ahorro del propio titular incluida en exportación de portabilidad.</summary>
public sealed record CuentaAhorroPortabilidad(
    string NumeroCuenta,
    DateOnly FechaApertura,
    long SaldoContableCentavos,
    long SaldoBloqueadoCentavos,
    string Estado);

/// <summary>Operación crediticia del propio titular incluida en exportación de portabilidad (sin garantes terceros).</summary>
public sealed record CreditoPortabilidad(
    string NumeroOperacion,
    DateOnly FechaConcesion,
    DateOnly FechaVencimiento,
    long MontoCentavos,
    long SaldoCapitalCentavos,
    string Estado);

/// <summary>Datos personales y financieros del propio titular sin información de terceros (<c>CA-6</c>).</summary>
public sealed record DatosPortabilidadTitular(
    Guid SocioId,
    Guid PersonaId,
    string NumeroSocio,
    DateOnly FechaIngreso,
    string EstadoSocio,
    string TipoPersona,
    string TipoIdentificacion,
    string Identificacion,
    string Nombres,
    string? Apellidos,
    string? RazonSocial,
    DateOnly FechaNacimiento,
    string Genero,
    string EstadoCivil,
    string Nacionalidad,
    long IngresoMensualCentavos,
    IReadOnlyList<DireccionPortabilidad> Direcciones,
    IReadOnlyList<ContactoPortabilidad> Contactos,
    IReadOnlyList<ConsentimientoPortabilidad> Consentimientos,
    IReadOnlyList<CuentaAhorroPortabilidad> CuentasAhorro,
    IReadOnlyList<CreditoPortabilidad> Creditos);

/// <summary>
/// Puerto transaccional de persistencia para solicitudes de derechos del titular LOPDP
/// (<c>aud_solicitud_derecho_datos</c>; <c>CU-D13.7</c>, <c>SCRUM-110</c>, <c>ADR-035</c>).
/// </summary>
public interface ISolicitudDerechoDatosRepositorio
{
    /// <summary>Verifica si existe el socio en <c>per_socio</c>.</summary>
    Task<bool> SocioExiste(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid socioId,
        CancellationToken ct = default);

    /// <summary>Obtiene una solicitud de derechos por su identificador.</summary>
    Task<SolicitudDerechoDatos?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid solicitudDerechoId,
        CancellationToken ct = default);

    /// <summary>Lista todas las solicitudes registradas, opcionalmente filtradas por socio.</summary>
    Task<IReadOnlyList<SolicitudDerechoDatos>> Listar(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid? socioId = null,
        CancellationToken ct = default);

    /// <summary>Persiste una nueva solicitud en <c>aud_solicitud_derecho_datos</c>.</summary>
    Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        SolicitudDerechoDatos solicitud,
        CancellationToken ct = default);

    /// <summary>Actualiza únicamente <c>respondida</c> y <c>resultado</c> en <c>aud_solicitud_derecho_datos</c>.</summary>
    Task ActualizarRespuesta(
        ITransaccionUnidadDeTrabajo transaccion,
        SolicitudDerechoDatos solicitud,
        CancellationToken ct = default);

    /// <summary>Lista las fechas de feriados vigentes en <c>reg_feriado</c> dentro del intervalo indicado.</summary>
    Task<IReadOnlyList<DateOnly>> ListarFeriadosVigentes(
        ITransaccionUnidadDeTrabajo transaccion,
        DateOnly desde,
        DateOnly hasta,
        CancellationToken ct = default);

    /// <summary>Evalúa si subsisten plazos legales de conservación documental para el socio titular.</summary>
    Task<ContextoConservacionTitular> EvaluarConservacionDocumental(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid socioId,
        DateOnly fechaReferencia,
        CancellationToken ct = default);

    /// <summary>Obtiene los datos personales, consentimientos y productos del propio titular para portabilidad.</summary>
    Task<DatosPortabilidadTitular?> ObtenerDatosPortabilidad(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid socioId,
        CancellationToken ct = default);

    /// <summary>Registra un evento encadenado SHA-256 en <c>aud_bitacora_auditoria</c> dentro de la transacción.</summary>
    Task RegistrarEventoBitacora(
        ITransaccionUnidadDeTrabajo transaccion,
        string tabla,
        string registroId,
        string accion,
        string? valorAnteriorJson,
        string? valorNuevoJson,
        string motivo,
        DateTimeOffset fechaUtc,
        CancellationToken ct = default);
}
