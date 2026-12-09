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
using SICAFIN.Aplicacion.Puertos.Credito;
using SICAFIN.Aplicacion.Puertos.NormasYParametros;
using SICAFIN.Aplicacion.Puertos.PrevencionDeLavado;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Dominio.Ahorro;
using SICAFIN.Dominio.AuditoriaInterna;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Contabilidad;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.Credito;
using SICAFIN.Dominio.PrevencionLavado;
using SICAFIN.Dominio.Regulacion;


namespace SICAFIN.Aplicacion.D5;

/// <summary>Comando idempotente para desembolsar un crédito concedido (<c>SCRUM-73 / CU-D5.6</c>).</summary>
public sealed record DesembolsarCreditoComando(
    Guid ComandoId,
    Guid CreditoId,
    string CanalDesembolso = "CUENTA_AHORRO",
    Guid? CuentaAhorroId = null,
    Guid? TurnoId = null,
    Guid? CuentaInstitucionalId = null,
    string? EvidenciaOrdenPago = null,
    long OtrosDescuentosCentavos = 0,
    long MontoAdicionalNovacionCentavos = 0,
    Guid? SolicitudAprobacionId = null,
    Guid? AprobadoPor = null,
    string? DocumentoSoporte = null,
    DatosFormularioLicitudEntrada? FormularioLicitud = null);

/// <summary>Proyección del desembolso registrado o de la solicitud pendiente de doble firma (<c>SCRUM-73 / CU-D5.6</c>).</summary>
public sealed record DesembolsoCreditoDto(
    bool PendienteDobleFirma,
    Guid? SolicitudAprobacionId,
    Guid? IntencionFinancieraId,
    Guid CreditoId,
    Guid? DesembolsoId,
    Guid? TransaccionId,
    string? Comprobante,
    Guid? AsientoId,
    string? NumeroAsiento,
    Guid CuentaAhorroId,
    string NumeroCuenta,
    Guid? MovimientoAhorroId,
    Guid? MovimientoBancarioId,
    Guid? CuentaInstitucionalId,
    string? EvidenciaOrdenPago,
    Guid? AlertaLavadoId,
    Guid? FormularioLicitudId,
    string CanalDesembolso,
    string EstadoCredito,
    DateOnly? FechaDesembolso,
    long? TasaMaximaAplicadaMillonesimas,
    long ValorBrutoCentavos,
    long PctRetencionReservaMillonesimas,
    long ValorRetenidoReservaCentavos,
    long OtrosDescuentosCentavos,
    long ValorNetoCentavos,
    long SaldoCapitalCentavos,
    long SaldoCuentaResultanteCentavos,
    string HuellaSolicitud);

/// <summary>Comando idempotente para anular un crédito concedido antes del desembolso (<c>SCRUM-73 / CU-D5.6 CA-3</c>).</summary>
public sealed record AnularCreditoConcedidoComando(
    Guid ComandoId,
    Guid CreditoId,
    string Motivo);

/// <summary>Resultado de anulación de un crédito concedido y liberación de bloqueos de garantes (<c>SCRUM-73 / CU-D5.6 CA-3</c>).</summary>
public sealed record CreditoAnuladoDto(
    Guid CreditoId,
    string NumeroOperacion,
    string EstadoCredito,
    DateOnly FechaAnulacion,
    string Motivo,
    int BloqueosLiberados,
    long MontoBloqueosLiberadosCentavos,
    IReadOnlyList<Guid> BloqueosLiberadosIds,
    string HuellaSolicitud);

/// <summary>
/// Caso de uso <c>CU-D5.6 Desembolsar crédito</c> (<c>SCRUM-73</c>):
/// verifica la tasa máxima vigente del segmento a la fecha de desembolso (<c>CA-5</c>), controla tope RESU
/// desviando a orden de pago no en efectivo con alerta PLA (<c>CA-4</c>), exige turno de caja abierto solo
/// cuando entrega efectivo (<c>R-01 / CA-7</c>), exige doble firma cuando el tipo de transacción lo ordena
/// (<c>R-03 / CA-8</c>), contabiliza atómicamente (<c>CA-2, CA-9</c>) y soporta anulación previa liberando
/// los ahorros bloqueados de garantes (<c>CA-3</c>).
/// </summary>
public sealed class ServicioDesembolsarCredito(
    EjecutorComandoIdempotente ejecutor,
    IUnidadDeTrabajo unidadDeTrabajo,
    ICreditoRepositorio creditos,
    IDesembolsoCreditoRepositorio desembolsos,
    IProductoCreditoRepositorio productos,
    ISegmentoCreditoRepositorio segmentos,
    ICuentaAhorroRepositorio cuentas,
    IBloqueoAhorroRepositorio bloqueos,
    ITurnoCajaRepositorio turnos,
    Contabilizar contabilizar,
    ServicioControlLavadoEnEfectivo controlLavado,
    VerificarLimites verificarLimites,
    IAlertaLavadoRepositorio alertas,
    IUsuarioAccesoRepositorio usuarios,
    ISesionUsuarioRepositorio sesionesUsuario,
    ISesion sesion,
    TimeProvider reloj)
{
    /// <summary>Permiso RBAC requerido en <c>aud_rol_permiso</c> para ejecutar <c>CU-D5.6</c>.</summary>
    public const string PermisoDesembolsarCredito = "d5.desembolsar_credito";

    private const string OperacionDesembolsar = "D5.DesembolsarCredito";
    private const string OperacionAnular = "D5.AnularCreditoConcedido";
    private const string TablaCredito = "cre_credito";
    private const string CodigoTipoDesembolso = "DESEMB";
    private const string CodigoTipoRetiroEfectivo = "RET_AHO";
    private const string ComponenteContableCapital = "CAPITAL";
    private const string RolOficialCredito = "OFICIAL_CREDITO";
    private const string RolAuditor = "AUDITOR";

    private static readonly JsonSerializerOptions OpcionesJsonCanonico = new() { WriteIndented = false };

    private readonly EjecutorComandoIdempotente _ejecutor =
        ejecutor ?? throw new ArgumentNullException(nameof(ejecutor));
    private readonly IUnidadDeTrabajo _unidadDeTrabajo =
        unidadDeTrabajo ?? throw new ArgumentNullException(nameof(unidadDeTrabajo));
    private readonly ICreditoRepositorio _creditos =
        creditos ?? throw new ArgumentNullException(nameof(creditos));
    private readonly IDesembolsoCreditoRepositorio _desembolsos =
        desembolsos ?? throw new ArgumentNullException(nameof(desembolsos));
    private readonly IProductoCreditoRepositorio _productos =
        productos ?? throw new ArgumentNullException(nameof(productos));
    private readonly ISegmentoCreditoRepositorio _segmentos =
        segmentos ?? throw new ArgumentNullException(nameof(segmentos));
    private readonly ICuentaAhorroRepositorio _cuentas =
        cuentas ?? throw new ArgumentNullException(nameof(cuentas));
    private readonly IBloqueoAhorroRepositorio _bloqueos =
        bloqueos ?? throw new ArgumentNullException(nameof(bloqueos));
    private readonly ITurnoCajaRepositorio _turnos =
        turnos ?? throw new ArgumentNullException(nameof(turnos));
    private readonly Contabilizar _contabilizar =
        contabilizar ?? throw new ArgumentNullException(nameof(contabilizar));
    private readonly ServicioControlLavadoEnEfectivo _controlLavado =
        controlLavado ?? throw new ArgumentNullException(nameof(controlLavado));
    private readonly VerificarLimites _verificarLimites =
        verificarLimites ?? throw new ArgumentNullException(nameof(verificarLimites));
    private readonly IAlertaLavadoRepositorio _alertas =
        alertas ?? throw new ArgumentNullException(nameof(alertas));
    private readonly IUsuarioAccesoRepositorio _usuarios =
        usuarios ?? throw new ArgumentNullException(nameof(usuarios));
    private readonly ISesionUsuarioRepositorio _sesionesUsuario =
        sesionesUsuario ?? throw new ArgumentNullException(nameof(sesionesUsuario));
    private readonly ISesion _sesion =
        sesion ?? throw new ArgumentNullException(nameof(sesion));
    private readonly TimeProvider _reloj =
        reloj ?? throw new ArgumentNullException(nameof(reloj));

    /// <summary>Desembolsa un crédito concedido devolviendo <see cref="RespuestaAplicacion{T}"/> para gRPC.</summary>
    public async Task<RespuestaAplicacion<DesembolsoCreditoDto>> DesembolsarParaServicio(
        DesembolsarCreditoComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionActiva();
        if (actor.EsFallo)
        {
            return RespuestaAplicacion.Fallo<DesembolsoCreditoDto>(
                actor.Error.Codigo,
                actor.Error.Mensaje,
                actor.Error.Tipo == TipoError.Tecnico);
        }

        if (comando.ComandoId == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<DesembolsoCreditoDto>(
                "E-COM-COMANDO-ID",
                "El identificador del comando es obligatorio.");
        }

        if (comando.SolicitudAprobacionId == Guid.Empty || comando.AprobadoPor == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<DesembolsoCreditoDto>(
                CodigosError.Tes013,
                "Los identificadores de doble firma no pueden ser vacíos.");
        }

        var canalRes = Dominio.Credito.Credito.ParsearCanalDesembolso(comando.CanalDesembolso);
        if (canalRes.EsFallo)
        {
            return RespuestaAplicacion.Fallo<DesembolsoCreditoDto>(
                canalRes.Error.Codigo,
                canalRes.Error.Mensaje);
        }

        var huellaSolicitud = CalcularHuellaSolicitudDesembolso(comando);
        var estrategia = new EstrategiaDesembolsarCredito(this, comando, canalRes.Valor, actor.Valor, huellaSolicitud);
        var respuesta = await _ejecutor.EjecutarParaServicio(estrategia, ct).ConfigureAwait(false);

        if (respuesta.EsFallo)
        {
            if (estrategia.RechazoResuPendiente is { } resu)
            {
                await _verificarLimites.RegistrarAlertaRechazoTopeResu(
                    resu.SocioId,
                    resu.FechaOperativa,
                    resu.Monto,
                    resu.Motivo,
                    comandoId: null,
                    ct).ConfigureAwait(false);
            }
            else if (estrategia.RechazoPlaPendiente is { } pla)
            {
                var txSec = await _unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
                await _controlLavado.RegistrarAlertaRechazoEnSecuencial(
                    txSec,
                    new RegistrarAlertaRechazoEfectivoComando(
                        pla.PersonaId,
                        pla.SocioId,
                        pla.FechaOperativa,
                        pla.Monto.Centavos,
                        pla.CodigoSenalPla,
                        pla.Motivo,
                        ComandoId: null),
                    ct).ConfigureAwait(false);
            }
        }

        return respuesta;
    }

    /// <summary>Desembolsa un crédito concedido devolviendo <see cref="Resultado{T}"/>.</summary>
    public async Task<Resultado<DesembolsoCreditoDto>> Desembolsar(
        DesembolsarCreditoComando comando,
        CancellationToken ct = default) =>
        ConvertirAResultado(await DesembolsarParaServicio(comando, ct).ConfigureAwait(false));

    /// <summary>Anula un crédito concedido y libera ahorros bloqueados de garantes devolviendo <see cref="RespuestaAplicacion{T}"/>.</summary>
    public async Task<RespuestaAplicacion<CreditoAnuladoDto>> AnularCreditoParaServicio(
        AnularCreditoConcedidoComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionActiva();
        if (actor.EsFallo)
        {
            return RespuestaAplicacion.Fallo<CreditoAnuladoDto>(
                actor.Error.Codigo,
                actor.Error.Mensaje,
                actor.Error.Tipo == TipoError.Tecnico);
        }

        if (comando.ComandoId == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<CreditoAnuladoDto>(
                "E-COM-COMANDO-ID",
                "El identificador del comando es obligatorio.");
        }

        var huellaSolicitud = CalcularHuellaSolicitudAnulacion(comando);
        var estrategia = new EstrategiaAnularCredito(this, comando, actor.Valor, huellaSolicitud);
        return await _ejecutor.EjecutarParaServicio(estrategia, ct).ConfigureAwait(false);
    }

    /// <summary>Anula un crédito concedido y libera ahorros bloqueados de garantes devolviendo <see cref="Resultado{T}"/>.</summary>
    public async Task<Resultado<CreditoAnuladoDto>> AnularCredito(
        AnularCreditoConcedidoComando comando,
        CancellationToken ct = default) =>
        ConvertirAResultado(await AnularCreditoParaServicio(comando, ct).ConfigureAwait(false));

    private Resultado<Guid> ValidarSesionActiva() =>
        _sesion.Autenticada
        && !_sesion.EsSistema
        && _sesion.UsuarioId is { } actorId
        && actorId != Guid.Empty
        && _sesion.SesionId is { } sesionId
        && sesionId != Guid.Empty
            ? actorId
            : Error.Funcional(
                "E-SEG-SESION",
                "Debe iniciar sesión con un usuario válido para desembolsar o anular créditos.");

    private async Task<Resultado> AutorizarActorEnTransaccionAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        CancellationToken ct)
    {
        var usuario = await _usuarios.ObtenerPorId(tx, actorId, ct).ConfigureAwait(false);
        if (usuario is null || usuario.Estado != EstadoUsuario.Activo)
        {
            return Error.Funcional(
                "E-SEG-SESION",
                "El usuario de la sesión no se encuentra activo para operar desembolsos.");
        }

        var rolesYPermisos = await _sesionesUsuario.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        if (rolesYPermisos.Roles.Contains(RolAuditor, StringComparer.Ordinal)
            && !rolesYPermisos.Roles.Contains(RolOficialCredito, StringComparer.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-AUDITOR-SOLO-LECTURA",
                "El rol Auditor tiene acceso de solo lectura y no puede desembolsar ni anular créditos.");
        }

        if (!rolesYPermisos.Roles.Contains(RolOficialCredito, StringComparer.Ordinal)
            || !rolesYPermisos.Permisos.Contains(PermisoDesembolsarCredito, StringComparer.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-PERMISO-DENEGADO",
                "Solo un Oficial de crédito vigente con el permiso d5.desembolsar_credito puede ejecutar esta acción.");
        }

        return Resultado.Exito();
    }

    private async Task<Resultado<SalidaComando<DesembolsoCreditoDto>>> PersistirDesembolsoAsync(
        ITransaccionUnidadDeTrabajo tx,
        DesembolsarCreditoComando comando,
        CanalDesembolsoCredito canalInicial,
        Guid actorId,
        string huellaSolicitud,
        Action<RechazoResuPendiente> registrarRechazoResu,
        Action<RechazoPlaPendiente> registrarRechazoPla,
        CancellationToken ct)
    {
        if (comando.CreditoId == Guid.Empty)
        {
            return Error.Funcional("E-CRE-CREDITO-ID", "El identificador del crédito es obligatorio.");
        }

        if (comando.OtrosDescuentosCentavos < 0 || comando.MontoAdicionalNovacionCentavos < 0)
        {
            return Error.Funcional("E-CRE-DESCUENTOS-INVALIDOS", "Los descuentos y montos adicionales no pueden ser negativos.");
        }

        var fechaOperativa = await _usuarios.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
        if (!fechaOperativa.HasValue)
        {
            return Error.Funcional(
                CodigosError.Reg013,
                "No existe una fecha operativa abierta para desembolsar el crédito.");
        }

        var fecha = fechaOperativa.Value;
        var credito = await _creditos.ObtenerPorId(tx, comando.CreditoId, ct).ConfigureAwait(false);
        if (credito is null)
        {
            return Error.Funcional("E-CRE-NO-ENCONTRADO", "El crédito indicado no existe.");
        }

        if (credito.Estado == EstadoCredito.Vigente || credito.FechaDesembolso.HasValue)
        {
            return Error.Funcional("E-CRE-YA-DESEMBOLSADO", "El crédito ya fue desembolsado y se encuentra VIGENTE.");
        }

        if (credito.Estado != EstadoCredito.Concedido)
        {
            return Error.Funcional("E-CRE-ESTADO-DESEMBOLSO", "Solo se puede desembolsar un crédito en estado CONCEDIDO.");
        }

        var producto = await _productos.ObtenerPorId(tx, credito.ProductoId, ct).ConfigureAwait(false);
        if (producto is null)
        {
            return Error.Funcional("E-CRE-PRODUCTO-NO-ENCONTRADO", "El producto de crédito asociado no existe.");
        }

        var segmento = await _segmentos.ObtenerPorId(tx, producto.SegmentoId, ct).ConfigureAwait(false);
        if (segmento is null)
        {
            return Error.Funcional("E-CRE-SEGMENTO-NO-ENCONTRADO", "El segmento regulatorio del producto de crédito no existe.");
        }

        // CA-5 / Flujo 2b: verificar tasa máxima vigente del segmento a la fecha de desembolso.
        var validacionTasa = segmento.VerificarTasaPermitida(credito.TasaEfectivaAnual, fecha);
        if (validacionTasa.EsFallo)
        {
            return Error.Funcional(
                validacionTasa.Error.Codigo,
                $"La tasa efectiva anual ({credito.TasaEfectivaAnual}) supera o incumple la tasa máxima vigente del segmento '{segmento.Codigo}' a la fecha {fecha:yyyy-MM-dd}.");
        }

        var cuentaAhorro = comando.CuentaAhorroId is { } cuentaIdSolicitada && cuentaIdSolicitada != Guid.Empty
            ? await _cuentas.ObtenerPorId(tx, cuentaIdSolicitada, ct).ConfigureAwait(false)
            : await _cuentas.ObtenerPorSocioId(tx, credito.SocioId, ct).ConfigureAwait(false);

        if (cuentaAhorro is null)
        {
            return Error.Funcional(
                "E-AHO-CUENTA-NO-ENCONTRADA",
                "El socio debe contar con una cuenta de ahorro registrada para procesar el desembolso.");
        }

        if (cuentaAhorro.SocioId != credito.SocioId)
        {
            return Error.Funcional(
                "E-CRE-CUENTA-SOCIO-INCONSISTENTE",
                "La cuenta de ahorro indicada no pertenece al socio titular del crédito.");
        }

        var encaje = credito.Monto.AplicarTasa(producto.PctEncaje);
        var otrosDescuentos = Dinero.DeCentavos(comando.OtrosDescuentosCentavos);
        var adicionalNovacion = Dinero.DeCentavos(comando.MontoAdicionalNovacionCentavos);
        var netoCentavos = credito.Monto.Centavos - encaje.Centavos - otrosDescuentos.Centavos + adicionalNovacion.Centavos;
        if (netoCentavos <= 0)
        {
            return Error.Funcional(
                "E-CRE-NETO-INVALIDO",
                "El valor neto a desembolsar debe ser mayor que cero después de retenciones y descuentos.");
        }

        var neto = Dinero.DeCentavos(netoCentavos);

        var tipoDesembolsoId = await _desembolsos
            .ObtenerTipoTransaccionIdPorCodigo(tx, CodigoTipoDesembolso, ct)
            .ConfigureAwait(false);
        if (tipoDesembolsoId is null)
        {
            return Error.Tecnico(
                "E-TES-TIPO-NO-ENCONTRADO",
                "No se encuentra configurado el tipo de transacción DESEMB.");
        }

        // CA-7 / R-01: solo la entrega en efectivo exige turno de caja abierto.
        TurnoCaja? turno = null;
        if (canalInicial == CanalDesembolsoCredito.Efectivo)
        {
            var turnoRes = await ResolverTurnoAbiertoCajeroAsync(tx, comando.TurnoId, actorId, fecha, ct).ConfigureAwait(false);
            if (turnoRes.EsFallo)
            {
                return turnoRes.Error;
            }

            turno = turnoRes.Valor;
            var pruebaTurno = turno.Registrar(neto, esIngreso: false);
            if (pruebaTurno.EsFallo)
            {
                return pruebaTurno.Error;
            }
        }

        var canalEfectivo = canalInicial;
        var desvioPorResu = false;
        var motivoAlertaResu = string.Empty;
        EvaluacionControlEfectivoEnTransaccion? evalPlaEfectivo = null;

        if (canalEfectivo == CanalDesembolsoCredito.CuentaAhorro)
        {
            if (cuentaAhorro.Estado == EstadoCuentaAhorro.Cancelada)
            {
                return Error.Funcional(
                    CodigosError.Aho007,
                    "La cuenta de ahorro del socio está cancelada y no admite acreditaciones.");
            }

            var evalResu = await _controlLavado.EvaluarEnTransaccion(
                tx,
                new EvaluarControlEfectivoComando(
                    ComandoId: null,
                    SocioId: credito.SocioId,
                    PersonaId: null,
                    TipoTransaccionId: tipoDesembolsoId.Value,
                    CodigoTipoTransaccion: null,
                    MontoCentavos: neto.Centavos,
                    DescripcionOperacion: $"Desembolso crédito {credito.NumeroOperacion}",
                    CuentaAhorroId: cuentaAhorro.CuentaAhorroId,
                    EvaluarTopeResu: true),
                ct).ConfigureAwait(false);

            if (evalResu.EsFallo)
            {
                return evalResu.Error;
            }

            if (evalResu.Valor.RechazoPorResu)
            {
                desvioPorResu = true;
                motivoAlertaResu = $"Desembolso crédito {credito.NumeroOperacion} desviado por tope RESU: {evalResu.Valor.Mensaje}";

                if (comando.CuentaInstitucionalId is { } instId && instId != Guid.Empty
                    && !string.IsNullOrWhiteSpace(comando.EvidenciaOrdenPago))
                {
                    canalEfectivo = CanalDesembolsoCredito.OrdenPagoNoEfectivo;
                }
                else
                {
                    registrarRechazoResu(new RechazoResuPendiente(
                        credito.SocioId,
                        fecha,
                        neto,
                        $"Desembolso crédito {credito.NumeroOperacion}: {evalResu.Valor.Mensaje}"));

                    return Error.Funcional(
                        evalResu.Valor.CodigoRechazo ?? ValidadorLimites.CodigoErrorTopeResu,
                        $"{evalResu.Valor.Mensaje} Para completar el desembolso sin acreditar la cuenta de ahorro, registre una orden de pago no en efectivo con su cuenta institucional y evidencia.");
                }
            }
        }
        else if (canalEfectivo == CanalDesembolsoCredito.Efectivo)
        {
            var evalEfectivoRes = await _controlLavado.EvaluarEnTransaccion(
                tx,
                new EvaluarControlEfectivoComando(
                    ComandoId: null,
                    SocioId: credito.SocioId,
                    PersonaId: null,
                    TipoTransaccionId: null,
                    CodigoTipoTransaccion: CodigoTipoRetiroEfectivo,
                    MontoCentavos: neto.Centavos,
                    DescripcionOperacion: $"Desembolso en efectivo crédito {credito.NumeroOperacion}",
                    CuentaAhorroId: null,
                    EvaluarTopeResu: false),
                ct).ConfigureAwait(false);

            if (evalEfectivoRes.EsFallo)
            {
                return evalEfectivoRes.Error;
            }

            evalPlaEfectivo = evalEfectivoRes.Valor;
            if (!evalPlaEfectivo.Permitida)
            {
                registrarRechazoPla(new RechazoPlaPendiente(
                    credito.SocioId,
                    evalPlaEfectivo.PersonaId,
                    evalPlaEfectivo.FechaOperativa,
                    neto,
                    evalPlaEfectivo.CodigoSenalPla ?? MotorPla.CodigoSenalRechazoEfectivoMaximo,
                    $"Desembolso en efectivo crédito {credito.NumeroOperacion}: {evalPlaEfectivo.Mensaje}"));

                return Error.Funcional(
                    evalPlaEfectivo.CodigoRechazo ?? MotorPla.CodigoErrorEfectivoMaximo,
                    evalPlaEfectivo.Mensaje);
            }

            if (evalPlaEfectivo.RequiereFormularioLicitud)
            {
                if (comando.FormularioLicitud is null)
                {
                    return Error.Funcional(
                        "E-PLA-LICITUD-REQUERIDA",
                        $"El efectivo acumulado alcanza el umbral de licitud vigente (USD {Dinero.DeCentavos(evalPlaEfectivo.UmbralLicitudVigenteCentavos)}). Registre el formulario de licitud de fondos.");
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
        }

        string? evidenciaOrdenPago = null;
        if (canalEfectivo == CanalDesembolsoCredito.OrdenPagoNoEfectivo)
        {
            if (comando.CuentaInstitucionalId is not { } cuentaInstId || cuentaInstId == Guid.Empty
                || !await _desembolsos.ExisteCuentaInstitucional(tx, cuentaInstId, ct).ConfigureAwait(false))
            {
                return Error.Funcional(
                    "E-TES-CUENTA-INST-NO-ENCONTRADA",
                    "La cuenta institucional de la caja para emitir la orden de pago no en efectivo no existe.");
            }

            if (string.IsNullOrWhiteSpace(comando.EvidenciaOrdenPago))
            {
                return Error.Funcional(
                    "E-CRE-EVIDENCIA-ORDEN-PAGO",
                    "La orden de pago no en efectivo exige registrar su evidencia (referencia de transferencia o cheque).");
            }

            evidenciaOrdenPago = comando.EvidenciaOrdenPago.Trim();
        }

        // CA-8 / R-03: doble firma obligatoria desde monto_doble_firma del tipo de transacción.
        var (payloadIntencionJson, huellaIntencion) = ConstruirIntencionFinancieraCanon(
            credito.CreditoId,
            cuentaAhorro.CuentaAhorroId,
            neto.Centavos,
            Dominio.Credito.Credito.CanalDesembolsoComoTexto(canalEfectivo),
            turno?.TurnoId,
            comando.CuentaInstitucionalId,
            fecha,
            actorId);

        var reglaDobleFirma = await _desembolsos
            .ObtenerReglaDobleFirmaTipoTransaccion(tx, tipoDesembolsoId.Value, ct)
            .ConfigureAwait(false);
        var requiereDobleFirma = reglaDobleFirma is { RequiereDobleFirma: true } regla
            && (regla.MontoDobleFirma.Centavos == 0 || neto.Centavos >= regla.MontoDobleFirma.Centavos);

        Guid? aprobadorEfectivo = comando.AprobadoPor;
        if (requiereDobleFirma && comando.SolicitudAprobacionId is null)
        {
            var intencionId = Guid.CreateVersion7();
            var solicitudId = Guid.CreateVersion7();
            var ahoraUtc = _reloj.GetUtcNow();

            await _desembolsos.RegistrarIntencionYSolicitudAprobacion(
                tx,
                new IntencionFinancieraDesembolsoEntrada(
                    intencionId,
                    Version: 1,
                    OperacionDesembolsar,
                    credito.CreditoId,
                    cuentaAhorro.CuentaAhorroId,
                    neto.Centavos,
                    turno?.TurnoId,
                    fecha,
                    actorId,
                    payloadIntencionJson,
                    huellaIntencion,
                    ahoraUtc),
                new SolicitudAprobacionDesembolsoEntrada(
                    solicitudId,
                    OperacionDesembolsar,
                    TablaCredito,
                    credito.CreditoId.ToString("D"),
                    actorId,
                    ahoraUtc,
                    intencionId),
                ct).ConfigureAwait(false);

            var pendienteDto = new DesembolsoCreditoDto(
                PendienteDobleFirma: true,
                SolicitudAprobacionId: solicitudId,
                IntencionFinancieraId: intencionId,
                CreditoId: credito.CreditoId,
                DesembolsoId: null,
                TransaccionId: null,
                Comprobante: null,
                AsientoId: null,
                NumeroAsiento: null,
                CuentaAhorroId: cuentaAhorro.CuentaAhorroId,
                NumeroCuenta: cuentaAhorro.NumeroCuenta,
                MovimientoAhorroId: null,
                MovimientoBancarioId: null,
                CuentaInstitucionalId: comando.CuentaInstitucionalId,
                EvidenciaOrdenPago: evidenciaOrdenPago,
                AlertaLavadoId: null,
                FormularioLicitudId: null,
                CanalDesembolso: Dominio.Credito.Credito.CanalDesembolsoComoTexto(canalEfectivo),
                EstadoCredito: credito.EstadoComoTexto(),
                FechaDesembolso: null,
                TasaMaximaAplicadaMillonesimas: validacionTasa.Valor.Millonesimas,
                ValorBrutoCentavos: credito.Monto.Centavos,
                PctRetencionReservaMillonesimas: producto.PctEncaje.Millonesimas,
                ValorRetenidoReservaCentavos: encaje.Centavos,
                OtrosDescuentosCentavos: otrosDescuentos.Centavos,
                ValorNetoCentavos: neto.Centavos,
                SaldoCapitalCentavos: credito.SaldoCapital.Centavos,
                SaldoCuentaResultanteCentavos: cuentaAhorro.SaldoContable.Centavos,
                HuellaSolicitud: huellaSolicitud);

            return new SalidaComando<DesembolsoCreditoDto>(solicitudId.ToString("D", CultureInfo.InvariantCulture), pendienteDto);
        }

        if (comando.SolicitudAprobacionId is { } solicitudAprobacionId)
        {
            var validacionSolicitud = await ValidarSolicitudAprobacionAsync(
                tx,
                solicitudAprobacionId,
                actorId,
                comando.AprobadoPor,
                cuentaAhorro.CuentaAhorroId,
                neto.Centavos,
                turno?.TurnoId,
                fecha,
                huellaIntencion,
                ct).ConfigureAwait(false);

            if (validacionSolicitud.EsFallo)
            {
                return validacionSolicitud.Error;
            }

            aprobadorEfectivo = validacionSolicitud.Valor;
        }

        // Contabilización atómica SD-C1 (CA-2, CA-9).
        var documentoSoporte = string.IsNullOrWhiteSpace(comando.DocumentoSoporte)
            ? evidenciaOrdenPago ?? credito.NumeroOperacion
            : comando.DocumentoSoporte.Trim();
        if (documentoSoporte.Length > 200)
        {
            documentoSoporte = documentoSoporte[..200];
        }

        var montoContable = canalEfectivo == CanalDesembolsoCredito.CuentaAhorro
            ? credito.Monto
            : neto;

        var solicitudContab = new SolicitudContabilizacion(
            tipoDesembolsoId.Value,
            montoContable,
            $"Desembolso de crédito {credito.NumeroOperacion}",
            TurnoId: turno?.TurnoId,
            SocioId: credito.SocioId,
            DocumentoSoporte: documentoSoporte,
            FechaContable: fecha,
            AprobadoPor: aprobadorEfectivo,
            SolicitudAprobacionId: comando.SolicitudAprobacionId,
            Partidas:
            [
                new PartidaAContabilizar(
                    montoContable,
                    Componente: ComponenteContableCapital,
                    ProductoId: credito.ProductoId,
                    SegmentoId: segmento.SegmentoId,
                    EstadoCartera: credito.EstadoCarteraComoTexto(),
                    SocioId: credito.SocioId,
                    Referencia: documentoSoporte),
            ]);

        var contabRes = await _contabilizar.EjecutarEnTransaccion(tx, solicitudContab, ct).ConfigureAwait(false);
        if (contabRes.EsFallo)
        {
            return contabRes.Error;
        }

        var contab = contabRes.Valor;
        var desembolsoId = Guid.CreateVersion7();
        var desembolsoRes = credito.Desembolsar(
            desembolsoId,
            contab.TransaccionId,
            cuentaAhorro.CuentaAhorroId,
            fecha,
            segmento,
            producto.PctEncaje,
            otrosDescuentos,
            adicionalNovacion);
        if (desembolsoRes.EsFallo)
        {
            return desembolsoRes.Error;
        }

        var desembolso = desembolsoRes.Valor;
        await _creditos.ActualizarEstadoDesembolso(tx, credito, ct).ConfigureAwait(false);
        await _desembolsos.Insertar(tx, desembolso, ct).ConfigureAwait(false);

        var resultadoCanal = canalEfectivo switch
        {
            CanalDesembolsoCredito.CuentaAhorro => await AplicarCanalCuentaAhorroAsync(
                tx,
                cuentaAhorro,
                credito,
                desembolso,
                contab.TransaccionId,
                fecha,
                ct).ConfigureAwait(false),
            CanalDesembolsoCredito.OrdenPagoNoEfectivo => await AplicarCanalOrdenPagoAsync(
                tx,
                comando,
                credito,
                desembolso,
                contab.TransaccionId,
                fecha,
                evidenciaOrdenPago!,
                desvioPorResu,
                motivoAlertaResu,
                ct).ConfigureAwait(false),
            CanalDesembolsoCredito.Efectivo when turno is not null => await AplicarCanalEfectivoAsync(
                tx,
                comando,
                turno,
                desembolso,
                contab.TransaccionId,
                fecha,
                evalPlaEfectivo,
                ct).ConfigureAwait(false),
            _ => new ResultadoCanalDesembolso(null, null, null, null),
        };
        if (resultadoCanal.EsFallo)
        {
            return resultadoCanal.Error;
        }

        var dto = ConstruirDesembolsoDto(
            comando,
            credito,
            desembolso,
            contab,
            cuentaAhorro,
            canalEfectivo,
            evidenciaOrdenPago,
            resultadoCanal.Valor,
            huellaSolicitud);

        return new SalidaComando<DesembolsoCreditoDto>(credito.CreditoId.ToString("D", CultureInfo.InvariantCulture), dto);
    }

    private sealed record ResultadoCanalDesembolso(
        Guid? MovimientoAhorroId,
        Guid? MovimientoBancarioId,
        Guid? AlertaLavadoId,
        Guid? FormularioLicitudId);

    private async Task<Resultado<ResultadoCanalDesembolso>> AplicarCanalCuentaAhorroAsync(
        ITransaccionUnidadDeTrabajo tx,
        CuentaAhorro cuentaAhorro,
        Dominio.Credito.Credito credito,
        DesembolsoCredito desembolso,
        Guid transaccionId,
        DateOnly fecha,
        CancellationToken ct)
    {
        var productoAhorro = await _cuentas.ObtenerProductoAhorroVigente(tx, fecha, ct).ConfigureAwait(false);
        var componenteAhorroId = cuentaAhorro.SaldosComponentes.Count > 0
            ? cuentaAhorro.SaldosComponentes[0].ComponenteId
            : productoAhorro?.Componente.ComponenteId ?? Guid.Empty;

        if (componenteAhorroId == Guid.Empty)
        {
            return Error.Funcional(
                "E-AHO-COMPONENTE-NO-VIGENTE",
                "La cuenta de ahorro del socio no tiene un componente disponible configurado para acreditar el desembolso.");
        }

        var movRes = cuentaAhorro.Depositar(
            Guid.CreateVersion7(),
            transaccionId,
            componenteAhorroId,
            credito.Monto,
            fecha);
        if (movRes.EsFallo)
        {
            return movRes.Error;
        }

        await _cuentas.RegistrarDeposito(tx, cuentaAhorro, movRes.Valor, ct).ConfigureAwait(false);

        if (desembolso.ValorRetenidoReserva.Centavos > 0)
        {
            var bloqueoEncajeRes = BloqueoAhorro.CrearBloqueoCredito(
                Guid.CreateVersion7(),
                cuentaAhorro.CuentaAhorroId,
                TipoBloqueoAhorro.EncajeCredito,
                credito.CreditoId,
                desembolso.ValorRetenidoReserva,
                fecha);
            if (bloqueoEncajeRes.EsFallo)
            {
                return bloqueoEncajeRes.Error;
            }

            var ajusteBloqueoRes = cuentaAhorro.AjustarSaldoBloqueado(Dinero.Cero, desembolso.ValorRetenidoReserva);
            if (ajusteBloqueoRes.EsFallo)
            {
                return ajusteBloqueoRes.Error;
            }

            await _desembolsos.RegistrarBloqueoEncaje(tx, bloqueoEncajeRes.Valor, cuentaAhorro, ct).ConfigureAwait(false);
        }

        return new ResultadoCanalDesembolso(movRes.Valor.MovimientoId, null, null, null);
    }

    private async Task<Resultado<ResultadoCanalDesembolso>> AplicarCanalOrdenPagoAsync(
        ITransaccionUnidadDeTrabajo tx,
        DesembolsarCreditoComando comando,
        Dominio.Credito.Credito credito,
        DesembolsoCredito desembolso,
        Guid transaccionId,
        DateOnly fecha,
        string evidenciaOrdenPago,
        bool desvioPorResu,
        string motivoAlertaResu,
        CancellationToken ct)
    {
        var movBancoId = Guid.CreateVersion7();
        await _desembolsos.InsertarMovimientoBancario(
            tx,
            movBancoId,
            "TRANSFERENCIA_SALIENTE",
            comando.CuentaInstitucionalId!.Value,
            transaccionId,
            fecha,
            desembolso.ValorNeto,
            evidenciaOrdenPago,
            ct).ConfigureAwait(false);

        Guid? alertaLavadoId = null;
        if (desvioPorResu)
        {
            var oficialId = await _alertas.ObtenerOficialCumplimientoVigente(tx, fecha, ct).ConfigureAwait(false);
            if (oficialId is null)
            {
                return Error.Tecnico(
                    "E-PLA-OFICIAL-NO-VIGENTE",
                    "No existe un oficial de cumplimiento vigente para registrar la alerta por tope RESU.");
            }

            var senalId = await _alertas.ObtenerSenalAlertaPorCodigo(
                tx,
                ValidadorLimites.CodigoSenalRechazoTopeResu,
                ct).ConfigureAwait(false);
            if (senalId is null)
            {
                return Error.Tecnico(
                    "E-PLA-SENAL-NO-CONFIGURADA",
                    "No se encuentra configurada la señal de alerta RECHAZO_TOPE_RESU.");
            }

            var contraparteId = await _alertas.ObtenerContrapartePorSocio(tx, credito.SocioId, fecha, ct).ConfigureAwait(false);
            var alertaRes = AlertaLavado.CrearPendiente(
                Guid.CreateVersion7(),
                contraparteId,
                senalId.Value,
                transaccionId,
                fecha,
                desembolso.ValorNeto,
                motivoAlertaResu,
                oficialId.Value);
            if (alertaRes.EsFallo)
            {
                return alertaRes.Error;
            }

            await _alertas.Insertar(tx, alertaRes.Valor, ct).ConfigureAwait(false);
            alertaLavadoId = alertaRes.Valor.AlertaLavadoId;
        }

        return new ResultadoCanalDesembolso(null, movBancoId, alertaLavadoId, null);
    }

    private async Task<Resultado<ResultadoCanalDesembolso>> AplicarCanalEfectivoAsync(
        ITransaccionUnidadDeTrabajo tx,
        DesembolsarCreditoComando comando,
        TurnoCaja turno,
        DesembolsoCredito desembolso,
        Guid transaccionId,
        DateOnly fecha,
        EvaluacionControlEfectivoEnTransaccion? evalPlaEfectivo,
        CancellationToken ct)
    {
        await _cuentas.DecrementarSaldoSistemaTurno(tx, turno.TurnoId, desembolso.ValorNeto, ct).ConfigureAwait(false);

        Guid? formularioLicitudId = null;
        if (evalPlaEfectivo is { RequiereFormularioLicitud: true })
        {
            var licitudRes = await _controlLavado.RegistrarFormularioLicitudEnTransaccion(
                tx,
                new RegistrarFormularioLicitudEnTransaccionComando(
                    transaccionId,
                    evalPlaEfectivo.ContraparteId,
                    fecha,
                    evalPlaEfectivo.EfectivoAcumuladoMesCentavos,
                    comando.FormularioLicitud!),
                ct).ConfigureAwait(false);
            if (licitudRes.EsFallo)
            {
                return licitudRes.Error;
            }

            formularioLicitudId = licitudRes.Valor.LicitudId;
        }

        return new ResultadoCanalDesembolso(null, null, null, formularioLicitudId);
    }

    private static DesembolsoCreditoDto ConstruirDesembolsoDto(
        DesembolsarCreditoComando comando,
        Dominio.Credito.Credito credito,
        DesembolsoCredito desembolso,
        ResultadoContabilizacion contab,
        CuentaAhorro cuentaAhorro,
        CanalDesembolsoCredito canalEfectivo,
        string? evidenciaOrdenPago,
        ResultadoCanalDesembolso resultadoCanal,
        string huellaSolicitud) =>
        new(
            PendienteDobleFirma: false,
            SolicitudAprobacionId: comando.SolicitudAprobacionId,
            IntencionFinancieraId: null,
            CreditoId: credito.CreditoId,
            DesembolsoId: desembolso.DesembolsoId,
            TransaccionId: contab.TransaccionId,
            Comprobante: contab.Comprobante,
            AsientoId: contab.AsientoId,
            NumeroAsiento: contab.NumeroAsiento,
            CuentaAhorroId: cuentaAhorro.CuentaAhorroId,
            NumeroCuenta: cuentaAhorro.NumeroCuenta,
            MovimientoAhorroId: resultadoCanal.MovimientoAhorroId,
            MovimientoBancarioId: resultadoCanal.MovimientoBancarioId,
            CuentaInstitucionalId: canalEfectivo == CanalDesembolsoCredito.OrdenPagoNoEfectivo ? comando.CuentaInstitucionalId : null,
            EvidenciaOrdenPago: evidenciaOrdenPago,
            AlertaLavadoId: resultadoCanal.AlertaLavadoId,
            FormularioLicitudId: resultadoCanal.FormularioLicitudId,
            CanalDesembolso: Dominio.Credito.Credito.CanalDesembolsoComoTexto(canalEfectivo),
            EstadoCredito: credito.EstadoComoTexto(),
            FechaDesembolso: credito.FechaDesembolso,
            TasaMaximaAplicadaMillonesimas: credito.TasaMaximaAplicada?.Millonesimas,
            ValorBrutoCentavos: desembolso.ValorBruto.Centavos,
            PctRetencionReservaMillonesimas: desembolso.PctRetencionReserva.Millonesimas,
            ValorRetenidoReservaCentavos: desembolso.ValorRetenidoReserva.Centavos,
            OtrosDescuentosCentavos: desembolso.OtrosDescuentos.Centavos,
            ValorNetoCentavos: desembolso.ValorNeto.Centavos,
            SaldoCapitalCentavos: credito.SaldoCapital.Centavos,
            SaldoCuentaResultanteCentavos: cuentaAhorro.SaldoContable.Centavos,
            HuellaSolicitud: huellaSolicitud);

    private async Task<Resultado<SalidaComando<CreditoAnuladoDto>>> PersistirAnulacionAsync(
        ITransaccionUnidadDeTrabajo tx,
        AnularCreditoConcedidoComando comando,
        string huellaSolicitud,
        CancellationToken ct)
    {
        if (comando.CreditoId == Guid.Empty)
        {
            return Error.Funcional("E-CRE-CREDITO-ID", "El identificador del crédito es obligatorio.");
        }

        if (string.IsNullOrWhiteSpace(comando.Motivo))
        {
            return Error.Funcional("E-CRE-MOTIVO-ANULACION", "El motivo de anulación del crédito concedido es obligatorio.");
        }

        var fechaOperativa = await _usuarios.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
        if (!fechaOperativa.HasValue)
        {
            return Error.Funcional(
                CodigosError.Reg013,
                "No existe una fecha operativa abierta para anular el crédito.");
        }

        var fecha = fechaOperativa.Value;
        var credito = await _creditos.ObtenerPorId(tx, comando.CreditoId, ct).ConfigureAwait(false);
        if (credito is null)
        {
            return Error.Funcional("E-CRE-NO-ENCONTRADO", "El crédito indicado no existe.");
        }

        var anulacionRes = credito.Anular(comando.Motivo);
        if (anulacionRes.EsFallo)
        {
            return anulacionRes.Error;
        }

        await _creditos.ActualizarEstadoAnulado(tx, credito, ct).ConfigureAwait(false);

        // CA-3: liberar ahorros bloqueados asociados al crédito (garantes / encaje).
        var bloqueosCredito = await _desembolsos.ListarBloqueosVigentesPorCredito(tx, credito.CreditoId, ct).ConfigureAwait(false);
        var bloqueosIds = new List<Guid>(bloqueosCredito.Count);
        var montoLiberadoTotal = 0L;

        foreach (var bloqueo in bloqueosCredito)
        {
            var liberarBloqueoRes = bloqueo.Liberar(levantamientoNumero: null, fecha);
            if (liberarBloqueoRes.EsFallo)
            {
                return liberarBloqueoRes.Error;
            }

            await _bloqueos.Actualizar(tx, bloqueo, ct).ConfigureAwait(false);

            if (bloqueo.CuentaAhorroId is { } cuentaBloqueadaId)
            {
                var cuentaBloqueada = await _cuentas.ObtenerPorId(tx, cuentaBloqueadaId, ct).ConfigureAwait(false);
                if (cuentaBloqueada is not null)
                {
                    var liberarCuentaRes = cuentaBloqueada.Liberar(bloqueo.Valor);
                    if (liberarCuentaRes.EsFallo)
                    {
                        return liberarCuentaRes.Error;
                    }

                    await _bloqueos.ActualizarEstadoYSaldoBloqueadoCuenta(tx, cuentaBloqueada, ct).ConfigureAwait(false);
                }
            }

            bloqueosIds.Add(bloqueo.BloqueoId);
            montoLiberadoTotal += bloqueo.Valor.Centavos;
        }

        var dto = new CreditoAnuladoDto(
            credito.CreditoId,
            credito.NumeroOperacion,
            credito.EstadoComoTexto(),
            fecha,
            comando.Motivo.Trim(),
            bloqueosIds.Count,
            montoLiberadoTotal,
            bloqueosIds,
            huellaSolicitud);

        return new SalidaComando<CreditoAnuladoDto>(credito.CreditoId.ToString("D", CultureInfo.InvariantCulture), dto);
    }

    private async Task<Resultado<TurnoCaja>> ResolverTurnoAbiertoCajeroAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid? turnoIdSolicitado,
        Guid cajeroId,
        DateOnly fechaOperativa,
        CancellationToken ct)
    {
        var turno = turnoIdSolicitado is { } turnoId && turnoId != Guid.Empty
            ? await _turnos.ObtenerPorId(tx, turnoId, ct).ConfigureAwait(false)
            : await _turnos.ObtenerTurnoAbiertoPorCajero(tx, cajeroId, ct).ConfigureAwait(false);

        if (turno is null || turno.Estado != EstadoTurno.Abierto)
        {
            return Error.Funcional(
                "E-TES-TURNO-NO-ABIERTO",
                "Debe mantener un turno de caja ABIERTO para desembolsar créditos en efectivo (R-01).");
        }

        if (turno.CajeroId != cajeroId)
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

    private async Task<Resultado<Guid>> ValidarSolicitudAprobacionAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid solicitudAprobacionId,
        Guid actorId,
        Guid? aprobadoPorExplicito,
        Guid cuentaAhorroId,
        long montoCentavos,
        Guid? turnoId,
        DateOnly fechaOperativa,
        string huellaIntencion,
        CancellationToken ct)
    {
        var solicitud = await _desembolsos.ObtenerSolicitudAprobacion(tx, solicitudAprobacionId, ct).ConfigureAwait(false);
        if (solicitud is null)
        {
            return Error.Funcional(CodigosError.Tes013, "La solicitud de aprobación indicada no existe.");
        }

        if (!string.Equals(solicitud.Operacion, OperacionDesembolsar, StringComparison.Ordinal))
        {
            return Error.Funcional(
                "E-AUD-INTENCION-DISTINTA",
                "La solicitud de aprobación corresponde a una operación distinta al desembolso de crédito.");
        }

        if (string.Equals(solicitud.Estado, "RECHAZADA", StringComparison.Ordinal))
        {
            return Error.Funcional(
                CodigosError.Tes013,
                "La solicitud de aprobación fue rechazada por el supervisor; no se puede desembolsar el crédito.");
        }

        if (!string.Equals(solicitud.Estado, "APROBADA", StringComparison.Ordinal))
        {
            return Error.Funcional(
                CodigosError.Tes013,
                "La solicitud de aprobación aún se encuentra pendiente de resolución del supervisor.");
        }

        if (solicitud.SolicitanteId != actorId)
        {
            return Error.Funcional(CodigosError.Tes013, "La solicitud de aprobación pertenece a otro usuario solicitante.");
        }

        if (solicitud.AprobadorId is not { } aprobadorId || aprobadorId == actorId)
        {
            return Error.Funcional(
                CodigosError.Tes013,
                "La solicitud de aprobación requiere un supervisor aprobador distinto del solicitante.");
        }

        if (aprobadoPorExplicito is { } explicito && explicito != aprobadorId)
        {
            return Error.Funcional(
                CodigosError.Tes013,
                "El aprobador indicado no coincide con el supervisor que aprobó la solicitud.");
        }

        if (solicitud.Consumida)
        {
            return Error.Funcional(
                CodigosError.Tes013,
                "La solicitud de aprobación ya fue consumida por una transacción previa.");
        }

        if (solicitud.IntencionFinancieraId is null
            || !string.Equals(solicitud.TipoOperacionIntencion, OperacionDesembolsar, StringComparison.Ordinal)
            || solicitud.CuentaIdIntencion != cuentaAhorroId
            || solicitud.MontoCentavosIntencion != montoCentavos
            || solicitud.TurnoIdIntencion != turnoId
            || solicitud.FechaOperativaIntencion != fechaOperativa
            || solicitud.SolicitanteIdIntencion != actorId
            || !string.Equals(solicitud.HuellaIntencion, huellaIntencion, StringComparison.Ordinal))
        {
            return Error.Funcional(
                "E-AUD-INTENCION-DISTINTA",
                "Los parámetros del desembolso no coinciden con la intención aprobada por el supervisor; genere una nueva solicitud de doble firma.");
        }

        return aprobadorId;
    }

    private static (string PayloadJson, string HuellaSha256) ConstruirIntencionFinancieraCanon(
        Guid creditoId,
        Guid cuentaAhorroId,
        long montoCentavos,
        string canalEfectivo,
        Guid? turnoId,
        Guid? cuentaInstitucionalId,
        DateOnly fechaOperativa,
        Guid solicitanteId)
    {
        var payload = new
        {
            Operacion = OperacionDesembolsar,
            CreditoId = creditoId.ToString("D", CultureInfo.InvariantCulture),
            CuentaAhorroId = cuentaAhorroId.ToString("D", CultureInfo.InvariantCulture),
            MontoCentavos = montoCentavos,
            Canal = canalEfectivo,
            TurnoId = turnoId?.ToString("D", CultureInfo.InvariantCulture),
            CuentaInstitucionalId = cuentaInstitucionalId?.ToString("D", CultureInfo.InvariantCulture),
            FechaOperativa = fechaOperativa.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            SolicitanteId = solicitanteId.ToString("D", CultureInfo.InvariantCulture),
        };

        var json = JsonSerializer.Serialize(payload, OpcionesJsonCanonico);
        var huella = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(json)));
        return (json, huella);
    }

    private static string CalcularHuellaSolicitudDesembolso(DesembolsarCreditoComando comando)
    {
        var canonico = new
        {
            CreditoId = comando.CreditoId.ToString("D", CultureInfo.InvariantCulture),
            Canal = (comando.CanalDesembolso ?? "CUENTA_AHORRO").Trim().ToUpperInvariant(),
            CuentaAhorroId = comando.CuentaAhorroId?.ToString("D", CultureInfo.InvariantCulture),
            TurnoId = comando.TurnoId?.ToString("D", CultureInfo.InvariantCulture),
            CuentaInstitucionalId = comando.CuentaInstitucionalId?.ToString("D", CultureInfo.InvariantCulture),
            EvidenciaOrdenPago = comando.EvidenciaOrdenPago?.Trim(),
            comando.OtrosDescuentosCentavos,
            comando.MontoAdicionalNovacionCentavos,
            SolicitudAprobacionId = comando.SolicitudAprobacionId?.ToString("D", CultureInfo.InvariantCulture),
        };

        return Convert.ToHexStringLower(
            SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(canonico, OpcionesJsonCanonico))));
    }

    private static string CalcularHuellaSolicitudAnulacion(AnularCreditoConcedidoComando comando)
    {
        var canonico = new
        {
            CreditoId = comando.CreditoId.ToString("D", CultureInfo.InvariantCulture),
            Motivo = (comando.Motivo ?? string.Empty).Trim(),
        };

        return Convert.ToHexStringLower(
            SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(canonico, OpcionesJsonCanonico))));
    }

    private static Resultado<T> ConvertirAResultado<T>(RespuestaAplicacion<T> respuesta) =>
        respuesta.Exito
            ? respuesta.Datos!
            : respuesta.Error!.EsTecnico
                ? Error.Tecnico(respuesta.Error.Codigo, respuesta.Error.Mensaje)
                : Error.Funcional(respuesta.Error.Codigo, respuesta.Error.Mensaje);

    private sealed record RechazoResuPendiente(
        Guid SocioId,
        DateOnly FechaOperativa,
        Dinero Monto,
        string Motivo);

    private sealed record RechazoPlaPendiente(
        Guid SocioId,
        Guid PersonaId,
        DateOnly FechaOperativa,
        Dinero Monto,
        string CodigoSenalPla,
        string Motivo);

    private sealed class EstrategiaDesembolsarCredito(
        ServicioDesembolsarCredito servicio,
        DesembolsarCreditoComando comando,
        CanalDesembolsoCredito canal,
        Guid actorId,
        string huellaSolicitud) : IEstrategiaComandoIdempotente<DesembolsoCreditoDto>
    {
        public RechazoResuPendiente? RechazoResuPendiente { get; private set; }
        public RechazoPlaPendiente? RechazoPlaPendiente { get; private set; }

        public Guid ComandoId => comando.ComandoId;
        public string Operacion => OperacionDesembolsar;
        public string EntidadTabla => TablaCredito;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarActorEnTransaccionAsync(tx, actorId, ct);

        public Task<Resultado<SalidaComando<DesembolsoCreditoDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.PersistirDesembolsoAsync(
                transaccion,
                comando,
                canal,
                actorId,
                huellaSolicitud,
                resu => RechazoResuPendiente = resu,
                pla => RechazoPlaPendiente = pla,
                ct);

        public Resultado<DesembolsoCreditoDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            var previo = existente.Como<DesembolsoCreditoDto>();
            return string.Equals(previo.HuellaSolicitud, huellaSolicitud, StringComparison.Ordinal)
                ? previo
                : Error.Funcional(
                    "E-COM-IDEMPOTENCIA-CONFLICTO",
                    "El identificador del comando ya fue utilizado con parámetros de desembolso distintos.");
        }
    }

    private sealed class EstrategiaAnularCredito(
        ServicioDesembolsarCredito servicio,
        AnularCreditoConcedidoComando comando,
        Guid actorId,
        string huellaSolicitud) : IEstrategiaComandoIdempotente<CreditoAnuladoDto>
    {
        public Guid ComandoId => comando.ComandoId;
        public string Operacion => OperacionAnular;
        public string EntidadTabla => TablaCredito;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarActorEnTransaccionAsync(tx, actorId, ct);

        public Task<Resultado<SalidaComando<CreditoAnuladoDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.PersistirAnulacionAsync(transaccion, comando, huellaSolicitud, ct);

        public Resultado<CreditoAnuladoDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            var previo = existente.Como<CreditoAnuladoDto>();
            return string.Equals(previo.HuellaSolicitud, huellaSolicitud, StringComparison.Ordinal)
                ? previo
                : Error.Funcional(
                    "E-COM-IDEMPOTENCIA-CONFLICTO",
                    "El identificador del comando ya fue utilizado con parámetros de anulación distintos.");
        }
    }
}
