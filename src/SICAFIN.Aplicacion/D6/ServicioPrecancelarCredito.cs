using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.D11;
using SICAFIN.Aplicacion.D13;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Ahorro;
using SICAFIN.Aplicacion.Puertos.CajaYTesoreria;
using SICAFIN.Aplicacion.Puertos.Cobranza;
using SICAFIN.Aplicacion.Puertos.CobranzaYGarantias;
using SICAFIN.Aplicacion.Puertos.Credito;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Aplicacion.Puertos.Socios;
using SICAFIN.Dominio.Ahorro;
using SICAFIN.Dominio.AuditoriaInterna;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Cobranza;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Contabilidad;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.Credito;
using SICAFIN.Dominio.PrevencionLavado;
using SICAFIN.Dominio.Productos;
using SICAFIN.Dominio.Socios;


namespace SICAFIN.Aplicacion.D6;

/// <summary>Consulta para simular una precancelación total o parcial sin penalidad (<c>SCRUM-95 / CU-D6.2</c>).</summary>
public sealed record SimularPrecancelacionConsulta(
    Guid? CreditoId = null,
    string? NumeroOperacion = null,
    bool Total = true,
    long? MontoAbonoCapitalCentavos = null,
    string? Recalculo = null);

/// <summary>Proyección libre de dominio de una cuota recalculada en precancelación (<c>SCRUM-95</c>).</summary>
public sealed record CuotaPrecancelacionDto(
    Guid CuotaId,
    int Numero,
    DateOnly Vencimiento,
    long CapitalCentavos,
    long InteresCentavos,
    string Estado);

/// <summary>Resultado de simulación de precancelación sin penalidad (<c>SCRUM-95</c>).</summary>
public sealed record SimulacionPrecancelacionDto(
    Guid CreditoId,
    string NumeroOperacion,
    DateOnly FechaCorte,
    bool Total,
    string Recalculo,
    long CapitalPendienteAnteriorCentavos,
    long CapitalAbonadoCentavos,
    long CapitalPendienteResultanteCentavos,
    long InteresDevengadoAlCorteCentavos,
    long MoraPendienteCentavos,
    long PenalidadCentavos,
    long TotalAPagarCentavos,
    int CuotasPendientesAnteriores,
    int CuotasPendientesResultantes,
    DateOnly NuevaFechaVencimiento,
    IReadOnlyList<CuotaPrecancelacionDto> CuotasRecalculadas);

/// <summary>Comando idempotente para precancelar total o parcialmente un crédito (<c>SCRUM-95 / CU-D6.2</c>).</summary>
public sealed record PrecancelarCreditoComando(
    Guid ComandoId,
    Guid? CreditoId = null,
    string? NumeroOperacion = null,
    bool Total = true,
    long? MontoAbonoCapitalCentavos = null,
    string? Recalculo = null,
    Guid? TurnoId = null,
    string? CanalCodigo = null,
    string? DocumentoSoporte = null,
    Guid? SolicitudAprobacionId = null,
    Guid? AprobadoPor = null,
    DatosFormularioLicitudEntrada? FormularioLicitud = null,
    string? CodigoTipoTransaccion = null);

/// <summary>Comprobante PDF emitido tras el <c>COMMIT</c> de una precancelación (<c>SCRUM-95</c>).</summary>
public sealed record ComprobantePrecancelacionDto(
    string NombreArchivo,
    string TipoContenido,
    byte[] Contenido,
    string HuellaSha256);

/// <summary>Resultado confirmado de la precancelación o solicitud pendiente de doble firma (<c>SCRUM-95</c>).</summary>
public sealed record PrecancelacionCreditoDto(
    bool PendienteDobleFirma,
    Guid? SolicitudAprobacionId,
    Guid? IntencionFinancieraId,
    Guid? PrecancelacionId,
    Guid? PagoId,
    Guid? TransaccionId,
    string? Comprobante,
    Guid? AsientoId,
    string? NumeroAsiento,
    Guid CreditoId,
    string NumeroOperacion,
    Guid SocioId,
    bool Total,
    string Recalculo,
    Guid? TurnoId,
    DateOnly FechaContable,
    long CapitalAbonadoCentavos,
    long InteresDevengadoPagadoCentavos,
    long MoraPagadaCentavos,
    long PenalidadCentavos,
    long TotalPagadoCentavos,
    long SaldoCapitalAnteriorCentavos,
    long SaldoCapitalResultanteCentavos,
    string EstadoCreditoResultante,
    int GarantiasRealesLiberadas,
    int BloqueosAhorroLiberados,
    long MontoBloqueosLiberadosCentavos,
    Guid? FormularioLicitudId,
    ComprobantePrecancelacionDto? ComprobantePdf,
    string HuellaSolicitud);

/// <summary>
/// Caso de uso <c>CU-D6.2 Precancelar crédito</c> (<c>SD-D6.2</c>, <c>SCRUM-95</c>):
/// simula y ejecuta precancelación total o parcial sin penalidad (COMYF/JPRF), liquida capital,
/// interés devengado al corte y mora pendiente, exige turno <c>ABIERTO</c> solo cuando hay efectivo
/// (<c>R-01</c>), aplica control PLA (<c>SD-C2</c>) en efectivo y doble firma (<c>R-03</c>),
/// contabiliza atómicamente con <see cref="Contabilizar"/> (<c>SD-C1</c>), recalcula tabla o cancela
/// el crédito liberando garantías reales y bloqueos de ahorro asociados (<c>CA-1..CA-11</c>).
/// </summary>
public sealed class ServicioPrecancelarCredito
{
    /// <summary>Permiso RBAC requerido en <c>aud_rol_permiso</c> para ejecutar <c>CU-D6.2</c>.</summary>
    public const string PermisoPrecancelarCredito = "d6.precancelar_credito";

    /// <summary>Nombre estable de la operación idempotente en <c>aud_comando_procesado</c> y <c>aud_solicitud_aprobacion</c>.</summary>
    public const string OperacionPrecancelarCredito = "D6.PrecancelarCredito";

    /// <summary>Código por defecto del tipo de transacción en <c>tes_tipo_transaccion</c>.</summary>
    public const string CodigoTipoTransaccionPorDefecto = "PAGO_CRE";

    /// <summary>Código por defecto del canal de pago en <c>cre_canal_pago</c>.</summary>
    public const string CodigoCanalPorDefecto = "VENTANILLA";

    private const string RolOficialCredito = "OFICIAL_CREDITO";
    private const string RolCajero = "CAJERO";
    private const string RolAuditor = "AUDITOR";
    private const string TablaCancelacionAnticipada = "cre_cancelacion_anticipada";
    private const string TablaTransaccion = "tes_transaccion";
    private const string CodigoErrorLicitudRequerida = "E-PLA-LICITUD-REQUERIDA";
    private const string CodigoErrorIntencionDistinta = "E-AUD-INTENCION-DISTINTA";

    private static readonly JsonSerializerOptions OpcionesJsonCanonico = new()
    {
        WriteIndented = false,
    };

    private readonly EjecutorComandoIdempotente _ejecutor;
    private readonly IUnidadDeTrabajo _unidadDeTrabajo;
    private readonly ISesion _sesion;
    private readonly ISesionUsuarioRepositorio _sesiones;
    private readonly IUsuarioAccesoRepositorio _usuarios;
    private readonly ITurnoCajaRepositorio _turnos;
    private readonly ISocioRepositorio _socios;
    private readonly ICreditoRepositorio _creditos;
    private readonly IPagoCreditoRepositorio _pagos;
    private readonly ICobranzaRepositorio _cobranza;
    private readonly IGarantiaCreditoRepositorio _garantias;
    private readonly ICuentaAhorroRepositorio _cuentas;
    private readonly IBloqueoAhorroRepositorio _bloqueos;
    private readonly IParametrosVigentes _parametrosVigentes;
    private readonly Contabilizar _contabilizar;
    private readonly ServicioControlLavadoEnEfectivo _controlLavado;
    private readonly ITraductorErrores _traductorErrores;
    private readonly TimeProvider _reloj;
    private readonly IExportadorReporte? _exportadorReporte;

    /// <summary>Inicializa el servicio transaccional de precancelación de crédito (<c>CU-D6.2</c>).</summary>
    public ServicioPrecancelarCredito(
        EjecutorComandoIdempotente ejecutor,
        IUnidadDeTrabajo unidadDeTrabajo,
        ISesion sesion,
        ISesionUsuarioRepositorio sesiones,
        IUsuarioAccesoRepositorio usuarios,
        ITurnoCajaRepositorio turnos,
        ISocioRepositorio socios,
        ICreditoRepositorio creditos,
        IPagoCreditoRepositorio pagos,
        ICobranzaRepositorio cobranza,
        IGarantiaCreditoRepositorio garantias,
        ICuentaAhorroRepositorio cuentas,
        IBloqueoAhorroRepositorio bloqueos,
        IParametrosVigentes parametrosVigentes,
        Contabilizar contabilizar,
        ServicioControlLavadoEnEfectivo controlLavado,
        ITraductorErrores traductorErrores,
        TimeProvider? reloj = null,
        IExportadorReporte? exportadorReporte = null)
    {
        ArgumentNullException.ThrowIfNull(ejecutor);
        ArgumentNullException.ThrowIfNull(unidadDeTrabajo);
        ArgumentNullException.ThrowIfNull(sesion);
        ArgumentNullException.ThrowIfNull(sesiones);
        ArgumentNullException.ThrowIfNull(usuarios);
        ArgumentNullException.ThrowIfNull(turnos);
        ArgumentNullException.ThrowIfNull(socios);
        ArgumentNullException.ThrowIfNull(creditos);
        ArgumentNullException.ThrowIfNull(pagos);
        ArgumentNullException.ThrowIfNull(cobranza);
        ArgumentNullException.ThrowIfNull(garantias);
        ArgumentNullException.ThrowIfNull(cuentas);
        ArgumentNullException.ThrowIfNull(bloqueos);
        ArgumentNullException.ThrowIfNull(parametrosVigentes);
        ArgumentNullException.ThrowIfNull(contabilizar);
        ArgumentNullException.ThrowIfNull(controlLavado);
        ArgumentNullException.ThrowIfNull(traductorErrores);

        _ejecutor = ejecutor;
        _unidadDeTrabajo = unidadDeTrabajo;
        _sesion = sesion;
        _sesiones = sesiones;
        _usuarios = usuarios;
        _turnos = turnos;
        _socios = socios;
        _creditos = creditos;
        _pagos = pagos;
        _cobranza = cobranza;
        _garantias = garantias;
        _cuentas = cuentas;
        _bloqueos = bloqueos;
        _parametrosVigentes = parametrosVigentes;
        _contabilizar = contabilizar;
        _controlLavado = controlLavado;
        _traductorErrores = traductorErrores;
        _reloj = reloj ?? TimeProvider.System;
        _exportadorReporte = exportadorReporte;
    }

    /// <summary>Simula la precancelación total o parcial mostrando el valor a pagar sin penalidad (<c>CU-D6.2</c> pasos 1-2).</summary>
    public async Task<RespuestaAplicacion<SimulacionPrecancelacionDto>> SimularPrecancelacion(
        SimularPrecancelacionConsulta consulta,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(consulta);

        var actor = ValidarSesionBasica();
        if (actor.EsFallo)
        {
            return RespuestaAplicacion.Desde<SimulacionPrecancelacionDto>(actor.Error);
        }

        if ((consulta.CreditoId is null || consulta.CreditoId == Guid.Empty)
            && string.IsNullOrWhiteSpace(consulta.NumeroOperacion))
        {
            return RespuestaAplicacion.Fallo<SimulacionPrecancelacionDto>(
                "E-CRE-CREDITO-ID",
                "Indique el identificador o el número de operación del crédito para simular la precancelación.");
        }

        var recalculoRes = CancelacionAnticipada.ParsearRecalculo(consulta.Recalculo);
        if (recalculoRes.EsFallo)
        {
            return RespuestaAplicacion.Desde<SimulacionPrecancelacionDto>(recalculoRes.Error);
        }

        try
        {
            await using var tx = await _unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            var autRes = await AutorizarActorAsync(tx, actor.Valor, permitirAuditor: true, ct).ConfigureAwait(false);
            if (autRes.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return RespuestaAplicacion.Desde<SimulacionPrecancelacionDto>(autRes.Error);
            }

            var fechaOperativa = await _usuarios.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
            if (fechaOperativa is not { } fecha)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return RespuestaAplicacion.Fallo<SimulacionPrecancelacionDto>(
                    CodigosError.Reg013,
                    "No existe una fecha operativa abierta para simular la precancelación.");
            }

            var credito = await ResolverCreditoAsync(tx, consulta.CreditoId, consulta.NumeroOperacion, ct).ConfigureAwait(false);
            if (credito is null)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return RespuestaAplicacion.Fallo<SimulacionPrecancelacionDto>(
                    "E-CRE-NO-ENCONTRADO",
                    "El crédito indicado no existe.");
            }

            var cargosExistentes = await _pagos.ListarCargosPorCredito(tx, credito.CreditoId, ct).ConfigureAwait(false);
            await tx.Deshacer(ct).ConfigureAwait(false);

            var parametrosMoraRes = await LeerParametrosMoraAsync(fecha, ct).ConfigureAwait(false);
            if (parametrosMoraRes.EsFallo)
            {
                return RespuestaAplicacion.Desde<SimulacionPrecancelacionDto>(parametrosMoraRes.Error);
            }

            var (tramosMora, baseDiasAnio) = parametrosMoraRes.Valor;
            var cargosProyectados = cargosExistentes;
            if (credito.Estado == EstadoCredito.Vigente)
            {
                var cargosRes = credito.GenerarCargos(fecha, cargosExistentes, tramosMora, baseDiasAnio);
                if (cargosRes.EsFallo)
                {
                    return RespuestaAplicacion.Desde<SimulacionPrecancelacionDto>(cargosRes.Error);
                }

                cargosProyectados = cargosRes.Valor.CargosTotales;
            }

            var abonoSolicitado = consulta.MontoAbonoCapitalCentavos.HasValue
                ? Dinero.DeCentavos(consulta.MontoAbonoCapitalCentavos.Value)
                : (Dinero?)null;

            var calcRes = CancelacionAnticipada.Calcular(
                credito,
                fecha,
                consulta.Total,
                recalculoRes.Valor,
                abonoSolicitado,
                cargosProyectados,
                baseDiasAnio);
            if (calcRes.EsFallo)
            {
                return RespuestaAplicacion.Desde<SimulacionPrecancelacionDto>(calcRes.Error);
            }

            var calc = calcRes.Valor;
            var cuotasDto = calc.CuotasActualizadas
                .Select(static c => new CuotaPrecancelacionDto(
                    c.CuotaId,
                    c.Numero,
                    c.Vencimiento,
                    c.Capital.Centavos,
                    c.Interes.Centavos,
                    c.Estado switch
                    {
                        EstadoCuotaCredito.Pendiente => "PENDIENTE",
                        EstadoCuotaCredito.Parcial => "PARCIAL",
                        EstadoCuotaCredito.Pagada => "PAGADA",
                        EstadoCuotaCredito.Vencida => "VENCIDA",
                        _ => "PENDIENTE",
                    }))
                .ToArray();

            return RespuestaAplicacion.Exito(new SimulacionPrecancelacionDto(
                credito.CreditoId,
                credito.NumeroOperacion,
                fecha,
                calc.EsTotal,
                calc.Recalculo == TipoRecalculoPrecancelacion.ReducePlazo ? "REDUCE_PLAZO" : "REDUCE_CUOTA",
                calc.CapitalPendienteAnterior.Centavos,
                calc.CapitalAbonado.Centavos,
                calc.CapitalPendienteResultante.Centavos,
                calc.InteresDevengadoAlCorte.Centavos,
                calc.MoraPendiente.Centavos,
                calc.Penalidad.Centavos,
                calc.TotalAPagar.Centavos,
                calc.CuotasPendientesAnteriores,
                calc.CuotasPendientesResultantes,
                calc.NuevaFechaVencimiento,
                cuotasDto));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return RespuestaAplicacion.Desde<SimulacionPrecancelacionDto>(_traductorErrores.Traducir(ex));
        }
    }

    /// <summary>
    /// Ejecuta la precancelación total o parcial de un crédito en una sola unidad de trabajo
    /// (<c>BEGIN IMMEDIATE … COMMIT</c>) y emite el comprobante PDF tras el <c>COMMIT</c>.
    /// </summary>
    public async Task<RespuestaAplicacion<PrecancelacionCreditoDto>> Precancelar(
        PrecancelarCreditoComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionBasica();
        if (actor.EsFallo)
        {
            return RespuestaAplicacion.Desde<PrecancelacionCreditoDto>(actor.Error);
        }

        if (comando.ComandoId == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<PrecancelacionCreditoDto>(
                "E-COM-COMANDO-ID",
                "El identificador del comando es obligatorio.");
        }

        if ((comando.CreditoId is null || comando.CreditoId == Guid.Empty)
            && string.IsNullOrWhiteSpace(comando.NumeroOperacion))
        {
            return RespuestaAplicacion.Fallo<PrecancelacionCreditoDto>(
                "E-CRE-CREDITO-ID",
                "Indique el identificador o el número de operación del crédito.");
        }

        if (comando.TurnoId == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<PrecancelacionCreditoDto>(
                "E-TES-TURNO-ID-INVALIDO",
                "El identificador del turno de caja no es válido.");
        }

        if (comando.SolicitudAprobacionId == Guid.Empty || comando.AprobadoPor == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<PrecancelacionCreditoDto>(
                CodigosError.Tes013,
                "Los identificadores de solicitud de aprobación o aprobador no son válidos.");
        }

        var recalculoRes = CancelacionAnticipada.ParsearRecalculo(comando.Recalculo);
        if (recalculoRes.EsFallo)
        {
            return RespuestaAplicacion.Desde<PrecancelacionCreditoDto>(recalculoRes.Error);
        }

        var huellaSolicitud = CalcularHuellaSolicitud(comando);
        var estrategia = new EstrategiaPrecancelarCredito(this, comando, recalculoRes.Valor, actor.Valor, huellaSolicitud);
        var respuesta = await _ejecutor.EjecutarParaServicio(estrategia, ct).ConfigureAwait(false);

        if (respuesta.EsFallo)
        {
            if (estrategia.RechazoPlaPendiente is { } rechazoPla)
            {
                await RegistrarAlertaSecuencialTrasRechazoAsync(rechazoPla, ct).ConfigureAwait(false);
            }

            return respuesta;
        }

        var datos = respuesta.Datos!;
        if (datos.PendienteDobleFirma)
        {
            return respuesta;
        }

        var comprobante = await EmitirComprobantePostCommitAsync(datos, ct).ConfigureAwait(false);
        return comprobante is null
            ? respuesta
            : RespuestaAplicacion.Exito(datos with { ComprobantePdf = comprobante });
    }

    private Resultado<Guid> ValidarSesionBasica() =>
        !_sesion.Autenticada
        || _sesion.EsSistema
        || _sesion.UsuarioId is not { Version: 7 } actorId
        || _sesion.SesionId is not { Version: 7 }
            ? Error.Funcional(
                "E-SEG-SESION",
                "Se requiere una sesión de usuario autenticada para precancelar créditos.")
            : actorId;

    private async Task<Resultado> AutorizarActorAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        bool permitirAuditor,
        CancellationToken ct)
    {
        var usuario = await _usuarios.ObtenerPorId(tx, actorId, ct).ConfigureAwait(false);
        if (usuario is null || usuario.Estado != EstadoUsuario.Activo)
        {
            return Error.Funcional(
                "E-SEG-SESION",
                "El usuario de la sesión no se encuentra activo para precancelar créditos.");
        }

        var rolesYPermisos = await _sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        if (permitirAuditor && rolesYPermisos.Roles.Contains(RolAuditor, StringComparer.Ordinal))
        {
            return Resultado.Exito();
        }

        var tieneRolOperativo = rolesYPermisos.Roles.Contains(RolOficialCredito, StringComparer.Ordinal)
            || rolesYPermisos.Roles.Contains(RolCajero, StringComparer.Ordinal);

        if (!permitirAuditor
            && rolesYPermisos.Roles.Contains(RolAuditor, StringComparer.Ordinal)
            && !tieneRolOperativo)
        {
            return Error.Funcional(
                "E-SEG-AUDITOR-SOLO-LECTURA",
                "El rol Auditor tiene acceso de solo lectura y no puede ejecutar precancelaciones.");
        }

        if (!tieneRolOperativo || !rolesYPermisos.Permisos.Contains(PermisoPrecancelarCredito, StringComparer.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-PERMISO-DENEGADO",
                "Solo un usuario autorizado con el permiso d6.precancelar_credito puede precancelar créditos.");
        }

        return Resultado.Exito();
    }

    private async Task<Resultado<SalidaComando<PrecancelacionCreditoDto>>> EjecutarPrecancelacionEnTransaccionAsync(
        ITransaccionUnidadDeTrabajo tx,
        PrecancelarCreditoComando comando,
        TipoRecalculoPrecancelacion recalculo,
        Guid actorId,
        string huellaSolicitud,
        Action<RechazoPlaPendiente> registrarRechazoPla,
        CancellationToken ct)
    {
        var fechaOperativa = await _usuarios.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
        if (fechaOperativa is not { } fecha)
        {
            return Error.Funcional(
                CodigosError.Reg013,
                "No existe una fecha operativa abierta para precancelar el crédito.");
        }

        var credito = await ResolverCreditoAsync(tx, comando.CreditoId, comando.NumeroOperacion, ct).ConfigureAwait(false);
        if (credito is null)
        {
            return Error.Funcional("E-CRE-NO-ENCONTRADO", "El crédito indicado no existe.");
        }

        if (credito.Estado != EstadoCredito.Vigente)
        {
            return Error.Funcional(
                "E-CRE-ESTADO-PRECANCELACION",
                "Solo un crédito en estado VIGENTE puede precancelarse.");
        }

        var socio = await _socios.ObtenerPorId(tx, credito.SocioId, ct).ConfigureAwait(false);
        if (socio is null)
        {
            return Error.Funcional("E-PER-SOCIO-NO-ENCONTRADO", "El socio titular del crédito no existe.");
        }

        if (socio.Estado != EstadoSocio.Activo)
        {
            return Error.Funcional(
                "E-PER-SOCIO-NO-ACTIVO",
                "Solo un socio en estado ACTIVO puede precancelar créditos.");
        }

        var segmentoId = await _pagos.ObtenerSegmentoProducto(tx, credito.ProductoId, ct).ConfigureAwait(false);
        if (segmentoId is not { } segId || segId == Guid.Empty)
        {
            return Error.Funcional("E-CRE-PRODUCTO-NO-ENCONTRADO", "El producto de crédito asociado no existe.");
        }

        var codigoCanal = string.IsNullOrWhiteSpace(comando.CanalCodigo)
            ? CodigoCanalPorDefecto
            : comando.CanalCodigo.Trim().ToUpperInvariant();
        var canal = await _pagos.ObtenerCanalPagoPorCodigo(tx, codigoCanal, ct).ConfigureAwait(false);
        if (canal is null)
        {
            return Error.Funcional("E-CRE-CANAL-NO-ENCONTRADO", $"No existe el canal de pago '{codigoCanal}'.");
        }

        var codigoTipo = string.IsNullOrWhiteSpace(comando.CodigoTipoTransaccion)
            ? CodigoTipoTransaccionPorDefecto
            : comando.CodigoTipoTransaccion.Trim().ToUpperInvariant();
        var tipo = await _pagos.ObtenerTipoTransaccionPorCodigo(tx, codigoTipo, ct).ConfigureAwait(false);
        if (tipo is null)
        {
            return Error.Tecnico(
                "E-TES-TIPO-NO-CONFIGURADO",
                $"No existe el tipo de transacción {codigoTipo} configurado en tes_tipo_transaccion.");
        }

        if (!tipo.PermitidaNorma)
        {
            return Error.Funcional(
                CodigosError.Tes010,
                "Este tipo de operación no está permitido por la normativa vigente (JPRF Art. 316).");
        }

        var usaEfectivo = tipo.AfectaEfectivo;
        TurnoCaja? turno = null;
        if (usaEfectivo)
        {
            var turnoRes = await ResolverTurnoAbiertoAsync(tx, comando.TurnoId, actorId, fecha, ct).ConfigureAwait(false);
            if (turnoRes.EsFallo)
            {
                return turnoRes.Error;
            }

            turno = turnoRes.Valor;
        }

        var cargosExistentes = await _pagos.ListarCargosPorCredito(tx, credito.CreditoId, ct).ConfigureAwait(false);
        var parametrosMoraRes = await LeerParametrosMoraAsync(fecha, ct).ConfigureAwait(false);
        if (parametrosMoraRes.EsFallo)
        {
            return parametrosMoraRes.Error;
        }

        var (tramosMora, baseDiasAnio) = parametrosMoraRes.Valor;
        var cargosGenRes = credito.GenerarCargos(fecha, cargosExistentes, tramosMora, baseDiasAnio);
        if (cargosGenRes.EsFallo)
        {
            return cargosGenRes.Error;
        }

        var cargosTotales = cargosGenRes.Valor.CargosTotales;
        var nuevosCargos = cargosGenRes.Valor.NuevosCargos;

        var abonoSolicitado = comando.MontoAbonoCapitalCentavos.HasValue
            ? Dinero.DeCentavos(comando.MontoAbonoCapitalCentavos.Value)
            : (Dinero?)null;

        var calcRes = CancelacionAnticipada.Calcular(
            credito,
            fecha,
            comando.Total,
            recalculo,
            abonoSolicitado,
            cargosTotales,
            baseDiasAnio);
        if (calcRes.EsFallo)
        {
            return calcRes.Error;
        }

        var calc = calcRes.Valor;
        var totalAPagar = calc.TotalAPagar;

        EvaluacionControlEfectivoEnTransaccion? evalPla = null;
        if (usaEfectivo)
        {
            var controlEfectivoRes = await EvaluarControlEfectivoAsync(
                tx,
                comando,
                socio,
                tipo.TipoId,
                credito.NumeroOperacion,
                totalAPagar,
                registrarRechazoPla,
                ct).ConfigureAwait(false);
            if (controlEfectivoRes.EsFallo)
            {
                return controlEfectivoRes.Error;
            }

            evalPla = controlEfectivoRes.Valor;
        }

        var turnoIntencionId = turno?.TurnoId ?? Guid.Empty;
        var (payloadIntencionJson, huellaIntencion) = ConstruirIntencionFinancieraCanon(
            credito.CreditoId,
            canal.CanalId,
            totalAPagar.Centavos,
            turnoIntencionId,
            fecha,
            actorId);

        var requiereDobleFirma = tipo.RequiereDobleFirma
            && (tipo.MontoDobleFirma.Centavos == 0 || totalAPagar.Centavos >= tipo.MontoDobleFirma.Centavos);

        Guid? aprobadorEfectivo = comando.AprobadoPor;
        if (requiereDobleFirma && comando.SolicitudAprobacionId is null)
        {
            var intencionId = Guid.CreateVersion7();
            var solicitudId = Guid.CreateVersion7();
            var ahoraUtc = _reloj.GetUtcNow();

            await _pagos
                .RegistrarIntencionYSolicitudAprobacion(
                    tx,
                    new IntencionFinancieraPagoCreditoEntrada(
                        intencionId,
                        Version: 1,
                        OperacionPrecancelarCredito,
                        credito.CreditoId,
                        canal.CanalId,
                        totalAPagar.Centavos,
                        turnoIntencionId,
                        fecha,
                        actorId,
                        payloadIntencionJson,
                        huellaIntencion,
                        ahoraUtc),
                    new SolicitudAprobacionPagoCreditoEntrada(
                        solicitudId,
                        OperacionPrecancelarCredito,
                        TablaTransaccion,
                        credito.CreditoId.ToString("D"),
                        actorId,
                        ahoraUtc,
                        intencionId),
                    ct)
                .ConfigureAwait(false);

            var pendienteDto = new PrecancelacionCreditoDto(
                PendienteDobleFirma: true,
                SolicitudAprobacionId: solicitudId,
                IntencionFinancieraId: intencionId,
                PrecancelacionId: null,
                PagoId: null,
                TransaccionId: null,
                Comprobante: null,
                AsientoId: null,
                NumeroAsiento: null,
                CreditoId: credito.CreditoId,
                NumeroOperacion: credito.NumeroOperacion,
                SocioId: socio.SocioId,
                Total: calc.EsTotal,
                Recalculo: calc.Recalculo == TipoRecalculoPrecancelacion.ReducePlazo ? "REDUCE_PLAZO" : "REDUCE_CUOTA",
                TurnoId: turno?.TurnoId,
                FechaContable: fecha,
                CapitalAbonadoCentavos: calc.CapitalAbonado.Centavos,
                InteresDevengadoPagadoCentavos: calc.InteresDevengadoAlCorte.Centavos,
                MoraPagadaCentavos: calc.MoraPendiente.Centavos,
                PenalidadCentavos: 0L,
                TotalPagadoCentavos: totalAPagar.Centavos,
                SaldoCapitalAnteriorCentavos: calc.CapitalPendienteAnterior.Centavos,
                SaldoCapitalResultanteCentavos: calc.CapitalPendienteAnterior.Centavos,
                EstadoCreditoResultante: credito.EstadoComoTexto(),
                GarantiasRealesLiberadas: 0,
                BloqueosAhorroLiberados: 0,
                MontoBloqueosLiberadosCentavos: 0L,
                FormularioLicitudId: null,
                ComprobantePdf: null,
                HuellaSolicitud: huellaSolicitud);

            return new SalidaComando<PrecancelacionCreditoDto>(
                solicitudId.ToString("D", CultureInfo.InvariantCulture),
                pendienteDto);
        }

        if (comando.SolicitudAprobacionId is { } solicitudAprobacionId)
        {
            var validacionSolicitud = await ValidarSolicitudAprobacionAsync(
                tx,
                solicitudAprobacionId,
                actorId,
                comando.AprobadoPor,
                credito.CreditoId,
                canal.CanalId,
                totalAPagar.Centavos,
                turnoIntencionId,
                fecha,
                huellaIntencion,
                ct).ConfigureAwait(false);
            if (validacionSolicitud.EsFallo)
            {
                return validacionSolicitud.Error;
            }

            aprobadorEfectivo = validacionSolicitud.Valor;
        }

        var documentoSoporteLimpio = string.IsNullOrWhiteSpace(comando.DocumentoSoporte)
            ? credito.NumeroOperacion
            : comando.DocumentoSoporte.Trim();
        if (documentoSoporteLimpio.Length > 200)
        {
            documentoSoporteLimpio = documentoSoporteLimpio[..200];
        }

        var estadoCarteraTexto = credito.EstadoCarteraComoTexto();
        var partidas = new List<PartidaAContabilizar>(3);
        if (calc.MoraPendiente.Centavos > 0)
        {
            partidas.Add(new PartidaAContabilizar(
                calc.MoraPendiente,
                Componente: "MORA",
                ProductoId: credito.ProductoId,
                SegmentoId: segId,
                EstadoCartera: estadoCarteraTexto,
                SocioId: socio.SocioId,
                Referencia: documentoSoporteLimpio));
        }

        if (calc.InteresDevengadoAlCorte.Centavos > 0)
        {
            partidas.Add(new PartidaAContabilizar(
                calc.InteresDevengadoAlCorte,
                Componente: "INTERES",
                ProductoId: credito.ProductoId,
                SegmentoId: segId,
                EstadoCartera: estadoCarteraTexto,
                SocioId: socio.SocioId,
                Referencia: documentoSoporteLimpio));
        }

        if (calc.CapitalAbonado.Centavos > 0)
        {
            partidas.Add(new PartidaAContabilizar(
                calc.CapitalAbonado,
                Componente: "CAPITAL",
                ProductoId: credito.ProductoId,
                SegmentoId: segId,
                EstadoCartera: estadoCarteraTexto,
                SocioId: socio.SocioId,
                Referencia: documentoSoporteLimpio));
        }

        var tipoEtiqueta = calc.EsTotal ? "Precancelación total" : "Abono extraordinario";
        var solicitudContab = new SolicitudContabilizacion(
            tipo.TipoId,
            totalAPagar,
            $"{tipoEtiqueta} crédito {credito.NumeroOperacion} al socio {socio.NumeroSocio}",
            TurnoId: turno?.TurnoId,
            SocioId: socio.SocioId,
            DocumentoSoporte: documentoSoporteLimpio,
            FechaContable: fecha,
            AprobadoPor: aprobadorEfectivo,
            SolicitudAprobacionId: comando.SolicitudAprobacionId,
            Partidas: partidas);

        var contabRes = await _contabilizar.EjecutarEnTransaccion(tx, solicitudContab, ct).ConfigureAwait(false);
        if (contabRes.EsFallo)
        {
            return contabRes.Error;
        }

        var contab = contabRes.Valor;

        Guid? formularioLicitudId = null;
        if (evalPla is { RequiereFormularioLicitud: true })
        {
            var licitudRes = await _controlLavado
                .RegistrarFormularioLicitudEnTransaccion(
                    tx,
                    new RegistrarFormularioLicitudEnTransaccionComando(
                        contab.TransaccionId,
                        evalPla.ContraparteId,
                        fecha,
                        evalPla.EfectivoAcumuladoMesCentavos,
                        comando.FormularioLicitud!),
                    ct)
                .ConfigureAwait(false);
            if (licitudRes.EsFallo)
            {
                return licitudRes.Error;
            }

            formularioLicitudId = licitudRes.Valor.LicitudId;
        }

        if (turno is not null && usaEfectivo)
        {
            var turnoRegistroRes = turno.Registrar(totalAPagar, esIngreso: true);
            if (turnoRegistroRes.EsFallo)
            {
                return turnoRegistroRes.Error;
            }
        }

        // Insertar cargos nuevos de mora antes de actualizar cuotas y detalles de pago.
        if (nuevosCargos.Count > 0)
        {
            await _pagos.InsertarCargos(tx, nuevosCargos, ct).ConfigureAwait(false);
        }

        var pagoId = Guid.CreateVersion7();
        var detallesPago = new List<PagoDetalleCredito>();
        var cargosModificados = new List<CargoCredito>();
        var cuotaPorId = credito.Cuotas.ToDictionary(static c => c.CuotaId);

        foreach (var cargo in cargosTotales)
        {
            var saldoCargo = cargo.SaldoPendiente;
            if (saldoCargo.Centavos <= 0)
            {
                continue;
            }

            var cargoPagado = CargoCredito.Reconstruir(
                cargo.CargoId,
                cargo.CuotaId,
                cargo.BaseCapitalVencido,
                cargo.Valor,
                cargo.Pagado + saldoCargo,
                cargo.Condonado,
                cargo.ResolucionId);

            cargosModificados.Add(cargoPagado);
            var numCuota = cuotaPorId.TryGetValue(cargo.CuotaId, out var q) ? q.Numero : 1;
            var detRes = PagoDetalleCredito.Crear(
                Guid.CreateVersion7(),
                pagoId,
                cargo.CuotaId,
                numCuota,
                cargo.CargoId,
                ComponentePago.Mora,
                saldoCargo);
            if (detRes.EsFallo)
            {
                return detRes.Error;
            }

            detallesPago.Add(detRes.Valor);
        }

        var primeraCuota = calc.CuotasActualizadas[0];
        if (calc.InteresDevengadoAlCorte.Centavos > 0)
        {
            var detInt = PagoDetalleCredito.Crear(
                Guid.CreateVersion7(),
                pagoId,
                primeraCuota.CuotaId,
                primeraCuota.Numero,
                cargoId: null,
                ComponentePago.Interes,
                calc.InteresDevengadoAlCorte);
            if (detInt.EsFallo)
            {
                return detInt.Error;
            }

            detallesPago.Add(detInt.Valor);
        }

        if (calc.CapitalAbonado.Centavos > 0)
        {
            var detCap = PagoDetalleCredito.Crear(
                Guid.CreateVersion7(),
                pagoId,
                primeraCuota.CuotaId,
                primeraCuota.Numero,
                cargoId: null,
                ComponentePago.Capital,
                calc.CapitalAbonado);
            if (detCap.EsFallo)
            {
                return detCap.Error;
            }

            detallesPago.Add(detCap.Valor);
        }

        var pagoRes = PagoCredito.Crear(pagoId, contab.TransaccionId, credito.CreditoId, canal.CanalId, totalAPagar, detallesPago);
        if (pagoRes.EsFallo)
        {
            return pagoRes.Error;
        }

        var cancelacionRes = CancelacionAnticipada.Crear(
            Guid.CreateVersion7(),
            credito.CreditoId,
            fecha,
            calc.CapitalAbonado,
            calc.EsTotal,
            calc.Recalculo);
        if (cancelacionRes.EsFallo)
        {
            return cancelacionRes.Error;
        }

        var cancelacion = cancelacionRes.Valor;

        if (cargosModificados.Count > 0)
        {
            await _pagos.ActualizarCargosPagados(tx, cargosModificados, ct).ConfigureAwait(false);
        }

        await _cobranza.ActualizarCuotasRecalculadas(tx, calc.CuotasActualizadas, ct).ConfigureAwait(false);

        var estadoCreditoResultante = calc.EsTotal ? "CANCELADO" : "VIGENTE";
        var estadoCarteraResultante = calc.EsTotal ? "POR_VENCER" : "POR_VENCER";

        await _cobranza.ActualizarCreditoTrasPrecancelacion(
            tx,
            credito.CreditoId,
            calc.CapitalPendienteResultante.Centavos,
            capitalVencidoCentavos: 0L,
            interesDevengadoCentavos: 0L,
            diasMora: 0,
            estadoCarteraResultante,
            estadoCreditoResultante,
            calc.NuevaFechaVencimiento,
            ct).ConfigureAwait(false);

        await _cobranza.InsertarCancelacionAnticipada(tx, cancelacion, ct).ConfigureAwait(false);
        await _pagos.InsertarPagoYDetalles(tx, pagoRes.Valor, ct).ConfigureAwait(false);

        if (turno is not null && usaEfectivo)
        {
            await _pagos.IncrementarSaldoSistemaTurno(tx, turno.TurnoId, totalAPagar, ct).ConfigureAwait(false);
        }

        int garantiasRealesLiberadas = 0;
        int bloqueosAhorroLiberados = 0;
        long montoBloqueosLiberadosCentavos = 0L;

        if (calc.EsTotal)
        {
            var vinculos = await _garantias.ListarVinculosPorCredito(tx, credito.CreditoId, ct).ConfigureAwait(false);
            foreach (var vinculo in vinculos)
            {
                if (vinculo.Hasta.HasValue)
                {
                    continue;
                }

                var libVinculo = vinculo.Liberar(fecha);
                if (libVinculo.EsFallo)
                {
                    return libVinculo.Error;
                }

                await _garantias.ActualizarVinculoCreditoGarantia(tx, vinculo, ct).ConfigureAwait(false);
                garantiasRealesLiberadas++;
            }

            var bloqueosCredito = await _cobranza.ListarBloqueosCreditoVigentes(tx, credito.CreditoId, ct).ConfigureAwait(false);
            var cuentasPorId = new Dictionary<Guid, CuentaAhorro>();
            foreach (var cuentaId in bloqueosCredito
                .Where(static b => b.CuentaAhorroId.HasValue)
                .Select(static b => b.CuentaAhorroId!.Value)
                .Distinct())
            {
                var cuenta = await _cuentas.ObtenerPorId(tx, cuentaId, ct).ConfigureAwait(false);
                if (cuenta is not null)
                {
                    cuentasPorId[cuentaId] = cuenta;
                }
            }

            var cuentasModificadas = new HashSet<Guid>();
            foreach (var bloqueo in bloqueosCredito)
            {
                var libBloqueo = bloqueo.Liberar(levantamientoNumero: null, fecha);
                if (libBloqueo.EsFallo)
                {
                    return libBloqueo.Error;
                }

                await _bloqueos.Actualizar(tx, bloqueo, ct).ConfigureAwait(false);
                bloqueosAhorroLiberados++;
                montoBloqueosLiberadosCentavos = checked(montoBloqueosLiberadosCentavos + bloqueo.Valor.Centavos);

                if (bloqueo.CuentaAhorroId is { } ctaId && cuentasPorId.TryGetValue(ctaId, out var cuenta))
                {
                    var libCuenta = cuenta.Liberar(bloqueo.Valor);
                    if (libCuenta.EsFallo)
                    {
                        return libCuenta.Error;
                    }

                    cuentasModificadas.Add(ctaId);
                }
            }

            foreach (var ctaId in cuentasModificadas)
            {
                await _bloqueos.ActualizarEstadoYSaldoBloqueadoCuenta(tx, cuentasPorId[ctaId], ct).ConfigureAwait(false);
            }
        }

        var dto = new PrecancelacionCreditoDto(
            PendienteDobleFirma: false,
            SolicitudAprobacionId: comando.SolicitudAprobacionId,
            IntencionFinancieraId: null,
            PrecancelacionId: cancelacion.PrecancelacionId,
            PagoId: pagoRes.Valor.PagoId,
            TransaccionId: contab.TransaccionId,
            Comprobante: contab.Comprobante,
            AsientoId: contab.AsientoId,
            NumeroAsiento: contab.NumeroAsiento,
            CreditoId: credito.CreditoId,
            NumeroOperacion: credito.NumeroOperacion,
            SocioId: socio.SocioId,
            Total: calc.EsTotal,
            Recalculo: cancelacion.RecalculoComoTexto(),
            TurnoId: turno?.TurnoId,
            FechaContable: contab.FechaContable,
            CapitalAbonadoCentavos: calc.CapitalAbonado.Centavos,
            InteresDevengadoPagadoCentavos: calc.InteresDevengadoAlCorte.Centavos,
            MoraPagadaCentavos: calc.MoraPendiente.Centavos,
            PenalidadCentavos: 0L,
            TotalPagadoCentavos: totalAPagar.Centavos,
            SaldoCapitalAnteriorCentavos: calc.CapitalPendienteAnterior.Centavos,
            SaldoCapitalResultanteCentavos: calc.CapitalPendienteResultante.Centavos,
            EstadoCreditoResultante: estadoCreditoResultante,
            GarantiasRealesLiberadas: garantiasRealesLiberadas,
            BloqueosAhorroLiberados: bloqueosAhorroLiberados,
            MontoBloqueosLiberadosCentavos: montoBloqueosLiberadosCentavos,
            FormularioLicitudId: formularioLicitudId,
            ComprobantePdf: null,
            HuellaSolicitud: huellaSolicitud);

        return new SalidaComando<PrecancelacionCreditoDto>(
            cancelacion.PrecancelacionId.ToString("D", CultureInfo.InvariantCulture),
            dto);
    }

    private Task<Dominio.Credito.Credito?> ResolverCreditoAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid? creditoId,
        string? numeroOperacion,
        CancellationToken ct) =>
        creditoId is { } id && id != Guid.Empty
            ? _creditos.ObtenerPorId(tx, id, ct)
            : _creditos.ObtenerPorNumeroOperacion(tx, numeroOperacion!.Trim(), ct);

    private async Task<Resultado<(TramosRecargoMora Tramos, int BaseDiasAnio)>> LeerParametrosMoraAsync(
        DateOnly fecha,
        CancellationToken ct)
    {
        var baseDiasRes = await _parametrosVigentes.BaseDiasAnio(fecha, ct).ConfigureAwait(false);
        if (baseDiasRes.EsFallo)
        {
            return baseDiasRes.Error;
        }

        if (baseDiasRes.Valor is not { } baseDias || baseDias <= 0)
        {
            return Error.Tecnico(
                "E-REG-PARAMETRO-BASE-DIAS",
                "No existe el parámetro vigente BASE_DIAS_ANIO para liquidar mora.");
        }

        var t1Res = await LeerTasaParametroAsync("RECARGO_MORA_1_15", fecha, ct).ConfigureAwait(false);
        if (t1Res.EsFallo)
        {
            return t1Res.Error;
        }

        var t2Res = await LeerTasaParametroAsync("RECARGO_MORA_16_30", fecha, ct).ConfigureAwait(false);
        if (t2Res.EsFallo)
        {
            return t2Res.Error;
        }

        var t3Res = await LeerTasaParametroAsync("RECARGO_MORA_31_60", fecha, ct).ConfigureAwait(false);
        if (t3Res.EsFallo)
        {
            return t3Res.Error;
        }

        var t4Res = await LeerTasaParametroAsync("RECARGO_MORA_MAS_60", fecha, ct).ConfigureAwait(false);
        if (t4Res.EsFallo)
        {
            return t4Res.Error;
        }

        return (new TramosRecargoMora(t1Res.Valor, t2Res.Valor, t3Res.Valor, t4Res.Valor), baseDias);
    }

    private async Task<Resultado<Tasa>> LeerTasaParametroAsync(
        string codigo,
        DateOnly fecha,
        CancellationToken ct)
    {
        var parametro = await _parametrosVigentes.ObtenerVigente(codigo, fecha, ct).ConfigureAwait(false);
        if (parametro is null)
        {
            return Error.Tecnico(
                "E-REG-PARAMETRO-MORA",
                $"No existe el parámetro normativo vigente «{codigo}» para liquidar interés de mora.");
        }

        return parametro.Unidad switch
        {
            "PORCENTAJE_CENTESIMAS" => Tasa.DeCentesimasDePorcentaje(parametro.Valor),
            "MILLONESIMAS" => Tasa.DeMillonesimas(parametro.Valor),
            _ => Error.Tecnico(
                "E-REG-UNIDAD-PARAMETRO",
                $"El parámetro normativo «{codigo}» tiene unidad «{parametro.Unidad}» incompatible."),
        };
    }

    private async Task<Resultado<EvaluacionControlEfectivoEnTransaccion>> EvaluarControlEfectivoAsync(
        ITransaccionUnidadDeTrabajo tx,
        PrecancelarCreditoComando comando,
        Socio socio,
        Guid tipoTransaccionId,
        string numeroOperacion,
        Dinero monto,
        Action<RechazoPlaPendiente> registrarRechazoPla,
        CancellationToken ct)
    {
        var evalPlaRes = await _controlLavado
            .EvaluarEnTransaccion(
                tx,
                new EvaluarControlEfectivoComando(
                    ComandoId: null,
                    SocioId: socio.SocioId,
                    PersonaId: socio.PersonaId,
                    TipoTransaccionId: tipoTransaccionId,
                    CodigoTipoTransaccion: null,
                    MontoCentavos: monto.Centavos,
                    DescripcionOperacion: $"Precancelación crédito {numeroOperacion} al socio {socio.NumeroSocio}",
                    CuentaAhorroId: null,
                    EvaluarTopeResu: false),
                ct)
            .ConfigureAwait(false);
        if (evalPlaRes.EsFallo)
        {
            return evalPlaRes.Error;
        }

        var evalPla = evalPlaRes.Valor;
        if (!evalPla.Permitida)
        {
            registrarRechazoPla(new RechazoPlaPendiente(
                socio.SocioId,
                evalPla.PersonaId,
                evalPla.FechaOperativa,
                monto,
                evalPla.CodigoSenalPla ?? MotorPla.CodigoSenalRechazoEfectivoMaximo,
                $"Precancelación crédito {numeroOperacion} al socio {socio.NumeroSocio}: {evalPla.Mensaje}"));

            return Error.Funcional(
                evalPla.CodigoRechazo ?? MotorPla.CodigoErrorEfectivoMaximo,
                evalPla.Mensaje);
        }

        if (evalPla.RequiereFormularioLicitud)
        {
            if (comando.FormularioLicitud is null)
            {
                return Error.Funcional(
                    CodigoErrorLicitudRequerida,
                    $"El efectivo acumulado del mes alcanza el umbral de licitud vigente (USD {Dinero.DeCentavos(evalPla.UmbralLicitudVigenteCentavos)}). Registre el formulario de licitud de fondos antes de finalizar la precancelación.");
            }

            var validacionLicitud = FormularioLicitud.ValidarDatos(new DatosFormularioLicitud(
                comando.FormularioLicitud.BeneficiarioFinal,
                comando.FormularioLicitud.OrigenFondos,
                comando.FormularioLicitud.DestinoFondos,
                comando.FormularioLicitud.Forma,
                comando.FormularioLicitud.ArchivoId));
            if (validacionLicitud.EsFallo)
            {
                return validacionLicitud.Error;
            }
        }

        return evalPla;
    }

    private async Task<Resultado<Guid>> ValidarSolicitudAprobacionAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid solicitudAprobacionId,
        Guid actorId,
        Guid? aprobadoPorExplicito,
        Guid creditoId,
        Guid canalId,
        long montoCentavos,
        Guid turnoId,
        DateOnly fechaOperativa,
        string huellaIntencion,
        CancellationToken ct)
    {
        var solicitud = await _pagos
            .ObtenerSolicitudAprobacion(tx, solicitudAprobacionId, ct)
            .ConfigureAwait(false);
        if (solicitud is null)
        {
            return Error.Funcional(CodigosError.Tes013, "La solicitud de aprobación indicada no existe.");
        }

        if (!string.Equals(solicitud.Operacion, OperacionPrecancelarCredito, StringComparison.Ordinal))
        {
            return Error.Funcional(
                CodigoErrorIntencionDistinta,
                "La solicitud de aprobación corresponde a una operación distinta a la precancelación de crédito.");
        }

        if (string.Equals(solicitud.Estado, "RECHAZADA", StringComparison.Ordinal))
        {
            return Error.Funcional(
                CodigosError.Tes013,
                "La solicitud de aprobación fue rechazada por el supervisor; no se puede ejecutar la precancelación.");
        }

        if (!string.Equals(solicitud.Estado, "APROBADA", StringComparison.Ordinal))
        {
            return Error.Funcional(
                CodigosError.Tes013,
                "La solicitud de aprobación aún se encuentra pendiente de resolución del supervisor.");
        }

        if (solicitud.Consumida)
        {
            return Error.Funcional(
                CodigosError.Tes013,
                "La solicitud de aprobación ya fue utilizada en otra transacción.");
        }

        if (solicitud.SolicitanteId != actorId)
        {
            return Error.Funcional(
                CodigoErrorIntencionDistinta,
                "La solicitud de aprobación fue registrada por un usuario distinto al de la sesión actual.");
        }

        if (solicitud.AprobadorId is not { } aprobadorId || aprobadorId == Guid.Empty || aprobadorId == actorId)
        {
            return Error.Funcional(
                CodigosError.Tes013,
                "La solicitud de aprobación requiere un supervisor distinto del usuario solicitante.");
        }

        if (aprobadoPorExplicito is { } explicito && explicito != aprobadorId)
        {
            return Error.Funcional(
                CodigosError.Tes013,
                "El aprobador indicado no coincide con el supervisor que aprobó la solicitud.");
        }

        if (solicitud.IntencionFinancieraId is null
            || !string.Equals(solicitud.TipoOperacionIntencion, OperacionPrecancelarCredito, StringComparison.Ordinal)
            || solicitud.CreditoIdIntencion != creditoId
            || solicitud.CanalIdIntencion != canalId
            || solicitud.MontoCentavosIntencion != montoCentavos
            || solicitud.TurnoIdIntencion != turnoId
            || solicitud.FechaOperativaIntencion != fechaOperativa
            || solicitud.SolicitanteIdIntencion != actorId
            || !string.Equals(solicitud.HuellaIntencion, huellaIntencion, StringComparison.Ordinal))
        {
            return Error.Funcional(
                CodigoErrorIntencionDistinta,
                "Los parámetros de la precancelación no coinciden con la intención aprobada; genere una nueva solicitud de doble firma.");
        }

        return aprobadorId;
    }

    private async Task<Resultado<TurnoCaja>> ResolverTurnoAbiertoAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid? turnoIdSolicitado,
        Guid actorId,
        DateOnly fechaOperativa,
        CancellationToken ct)
    {
        var turno = turnoIdSolicitado is { } turnoId
            ? await _turnos.ObtenerPorId(tx, turnoId, ct).ConfigureAwait(false)
            : await _turnos.ObtenerTurnoAbiertoPorCajero(tx, actorId, ct).ConfigureAwait(false);

        if (turno is null || turno.Estado != EstadoTurno.Abierto)
        {
            return Error.Funcional(
                "E-TES-TURNO-NO-ABIERTO",
                "Debe mantener un turno de caja ABIERTO para recibir pagos de precancelación en efectivo (R-01).");
        }

        if (turno.CajeroId != actorId)
        {
            return Error.Funcional(
                "E-TES-TURNO-CAJERO-DISTINTO",
                "El turno de caja indicado pertenece a otro cajero.");
        }

        if (turno.Fecha != fechaOperativa)
        {
            return Error.Funcional(
                "E-TES-TURNO-FECHA",
                "El turno de caja abierto no corresponde a la fecha operativa vigente.");
        }

        return turno;
    }

    private async Task RegistrarAlertaSecuencialTrasRechazoAsync(RechazoPlaPendiente rechazo, CancellationToken ct)
    {
        var txSecuencial = await _unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
        await _controlLavado
            .RegistrarAlertaRechazoEnSecuencial(
                txSecuencial,
                new RegistrarAlertaRechazoEfectivoComando(
                    rechazo.PersonaId,
                    rechazo.SocioId,
                    rechazo.FechaOperativa,
                    rechazo.Monto.Centavos,
                    rechazo.CodigoSenalPla,
                    rechazo.Motivo,
                    ComandoId: null),
                ct)
            .ConfigureAwait(false);
    }

    private async Task<ComprobantePrecancelacionDto?> EmitirComprobantePostCommitAsync(
        PrecancelacionCreditoDto datos,
        CancellationToken ct)
    {
        if (_exportadorReporte is null)
        {
            return null;
        }

        var tabla = new TablaReporte(
            Titulo: $"Comprobante de precancelación {datos.Comprobante}",
            FechaCorte: datos.FechaContable,
            EsPreliminar: false,
            Columnas:
            [
                new ColumnaReporte("Concepto", "Concepto"),
                new ColumnaReporte("Valor", "Valor"),
            ],
            Filas:
            [
                new Dictionary<string, object?> { ["Concepto"] = "Comprobante", ["Valor"] = datos.Comprobante },
                new Dictionary<string, object?> { ["Concepto"] = "Asiento contable", ["Valor"] = datos.NumeroAsiento },
                new Dictionary<string, object?> { ["Concepto"] = "Operación de crédito", ["Valor"] = datos.NumeroOperacion },
                new Dictionary<string, object?> { ["Concepto"] = "Modalidad", ["Valor"] = datos.Total ? "TOTAL" : $"PARCIAL ({datos.Recalculo})" },
                new Dictionary<string, object?> { ["Concepto"] = "Capital abonado (USD)", ["Valor"] = Dinero.DeCentavos(datos.CapitalAbonadoCentavos) },
                new Dictionary<string, object?> { ["Concepto"] = "Interés al corte (USD)", ["Valor"] = Dinero.DeCentavos(datos.InteresDevengadoPagadoCentavos) },
                new Dictionary<string, object?> { ["Concepto"] = "Mora pagada (USD)", ["Valor"] = Dinero.DeCentavos(datos.MoraPagadaCentavos) },
                new Dictionary<string, object?> { ["Concepto"] = "Penalidad (USD)", ["Valor"] = Dinero.Cero },
                new Dictionary<string, object?> { ["Concepto"] = "Total pagado (USD)", ["Valor"] = Dinero.DeCentavos(datos.TotalPagadoCentavos) },
                new Dictionary<string, object?> { ["Concepto"] = "Estado del crédito", ["Valor"] = datos.EstadoCreditoResultante },
            ]);

        var archivoRes = await _exportadorReporte.GenerarArchivo(tabla, FormatoSalida.Pdf, ct).ConfigureAwait(false);
        if (archivoRes.EsFallo)
        {
            return null;
        }

        var archivo = archivoRes.Valor;
        return new ComprobantePrecancelacionDto(
            archivo.NombreArchivo,
            archivo.TipoContenido,
            archivo.Contenido,
            archivo.HuellaSha256);
    }

    private static (string PayloadJson, string HuellaSha256) ConstruirIntencionFinancieraCanon(
        Guid creditoId,
        Guid canalId,
        long montoCentavos,
        Guid turnoId,
        DateOnly fechaOperativa,
        Guid actorId)
    {
        var payload = new
        {
            version = 1,
            tipoOperacion = OperacionPrecancelarCredito,
            creditoId = creditoId.ToString("D"),
            canalId = canalId.ToString("D"),
            montoCentavos,
            turnoId = turnoId.ToString("D"),
            fechaOperativa = fechaOperativa.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            solicitanteId = actorId.ToString("D"),
        };

        var json = JsonSerializer.Serialize(payload, OpcionesJsonCanonico);
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json))).ToLowerInvariant();
        return (json, hash);
    }

    private static string CalcularHuellaSolicitud(PrecancelarCreditoComando comando)
    {
        var payload = new
        {
            comando.CreditoId,
            NumeroOperacion = string.IsNullOrWhiteSpace(comando.NumeroOperacion) ? null : comando.NumeroOperacion.Trim(),
            comando.Total,
            comando.MontoAbonoCapitalCentavos,
            Recalculo = string.IsNullOrWhiteSpace(comando.Recalculo) ? "REDUCE_PLAZO" : comando.Recalculo.Trim().ToUpperInvariant(),
            comando.TurnoId,
            CanalCodigo = string.IsNullOrWhiteSpace(comando.CanalCodigo) ? CodigoCanalPorDefecto : comando.CanalCodigo.Trim().ToUpperInvariant(),
            DocumentoSoporte = string.IsNullOrWhiteSpace(comando.DocumentoSoporte) ? null : comando.DocumentoSoporte.Trim(),
            comando.SolicitudAprobacionId,
            comando.AprobadoPor,
            CodigoTipoTransaccion = string.IsNullOrWhiteSpace(comando.CodigoTipoTransaccion)
                ? CodigoTipoTransaccionPorDefecto
                : comando.CodigoTipoTransaccion.Trim().ToUpperInvariant(),
            TieneFormularioLicitud = comando.FormularioLicitud is not null,
        };

        return Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(payload, OpcionesJsonCanonico))).ToLowerInvariant();
    }

    private sealed record RechazoPlaPendiente(
        Guid SocioId,
        Guid PersonaId,
        DateOnly FechaOperativa,
        Dinero Monto,
        string CodigoSenalPla,
        string Motivo);

    private sealed class EstrategiaPrecancelarCredito(
        ServicioPrecancelarCredito servicio,
        PrecancelarCreditoComando comando,
        TipoRecalculoPrecancelacion recalculo,
        Guid actorId,
        string huellaSolicitud) : IEstrategiaComandoIdempotente<PrecancelacionCreditoDto>
    {
        public Guid ComandoId => comando.ComandoId;
        public string Operacion => OperacionPrecancelarCredito;
        public string EntidadTabla => TablaCancelacionAnticipada;
        public RechazoPlaPendiente? RechazoPlaPendiente { get; private set; }

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarActorAsync(tx, actorId, permitirAuditor: false, ct);

        public Resultado<PrecancelacionCreditoDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            var dto = existente.Como<PrecancelacionCreditoDto>();
            if (!string.Equals(dto.HuellaSolicitud, huellaSolicitud, StringComparison.Ordinal))
            {
                return Error.Funcional(
                    "E-COM-IDEMPOTENCIA-CONFLICTO",
                    "El identificador del comando ya fue ejecutado con parámetros distintos.");
            }

            return dto;
        }

        public Task<Resultado<SalidaComando<PrecancelacionCreditoDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo tx,
            CancellationToken ct = default) =>
            servicio.EjecutarPrecancelacionEnTransaccionAsync(
                tx,
                comando,
                recalculo,
                actorId,
                huellaSolicitud,
                rechazo => RechazoPlaPendiente = rechazo,
                ct);
    }
}
