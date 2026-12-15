using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Aplicacion.PrevencionLavado;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Ahorro;
using SICAFIN.Aplicacion.Puertos.CajaOperativa;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Contabilidad;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.PrevencionLavado;


namespace SICAFIN.Aplicacion.Tesoreria;

/// <summary>Comando idempotente para registrar una orden de pago propia en efectivo.</summary>
public sealed record RegistrarOrdenDePagoComando(
    Guid ComandoId,
    Guid? TurnoId,
    Guid PersonaBeneficiarioId,
    Guid? ProveedorId,
    string BeneficiarioNombre,
    string Concepto,
    long MontoCentavos,
    string DocumentoSoporte,
    string? CodigoCuentaContable = null,
    Guid? SolicitudAprobacionId = null,
    Guid? AprobadoPor = null);

/// <summary>Resultado confirmado de una orden de pago o solicitud pendiente de doble firma.</summary>
public sealed record OrdenDePagoDto(
    bool PendienteDobleFirma,
    Guid? SolicitudAprobacionId,
    Guid? IntencionFinancieraId,
    Guid? TransaccionId,
    string? Comprobante,
    Guid? AsientoId,
    string? NumeroAsiento,
    Guid TurnoId,
    DateOnly FechaContable,
    long MontoCentavos,
    long SaldoSistemaTurnoResultanteCentavos,
    string BeneficiarioNombre,
    string Concepto,
    string DocumentoSoporte);

/// <summary>
/// Caso de uso Registrar orden de pago:
/// exige turno <c>ABIERTO</c> del cajero (<c>R-01</c>) y efectivo suficiente en el turno,
/// prohíbe cuentas de terceros <c>2302</c> a <c>2304</c>,
/// controla <c>EFECTIVO_MAXIMO</c> vía con alerta secuencial PLA,
/// aplica doble firma configurable sobre <c>ORDEN_PAGO</c> (<c>R-03</c>),
/// contabiliza atómicamente y descuenta el efectivo del turno.
/// </summary>
public sealed class ServicioRegistrarOrdenDePago
{
    /// <summary>Permiso funcional requerido en <c>aud_rol_permiso</c>.</summary>
    public const string PermisoRegistrarOrdenDePago = "d9.registrar_orden_de_pago";

    /// <summary>Nombre estable de la operación idempotente en <c>aud_comando_procesado</c>.</summary>
    public const string OperacionRegistrarOrdenDePago = "D9.RegistrarOrdenDePago";

    private const string RolCajero = "CAJERO";
    private const string CodigoTipoOrdenPago = "ORDEN_PAGO";
    private const string TablaTransaccion = "tes_transaccion";

    private readonly EjecutorComandoIdempotente _ejecutor;
    private readonly IUnidadDeTrabajo _unidadDeTrabajo;
    private readonly ISesion _sesion;
    private readonly ISesionUsuarioRepositorio _sesiones;
    private readonly IUsuarioAccesoRepositorio _usuarios;
    private readonly ITurnoCajaRepositorio _turnos;
    private readonly ICuentaAhorroRepositorio _cuentas;
    private readonly Contabilizar _contabilizar;
    private readonly ServicioControlLavadoEnEfectivo _controlLavado;
    private readonly TimeProvider _reloj;

    /// <summary>Inicializa el servicio transaccional de órdenes de pago.</summary>
    public ServicioRegistrarOrdenDePago(
        EjecutorComandoIdempotente ejecutor,
        IUnidadDeTrabajo unidadDeTrabajo,
        ISesion sesion,
        ISesionUsuarioRepositorio sesiones,
        IUsuarioAccesoRepositorio usuarios,
        ITurnoCajaRepositorio turnos,
        ICuentaAhorroRepositorio cuentas,
        Contabilizar contabilizar,
        ServicioControlLavadoEnEfectivo controlLavado,
        TimeProvider reloj)
    {
        ArgumentNullException.ThrowIfNull(ejecutor);
        ArgumentNullException.ThrowIfNull(unidadDeTrabajo);
        ArgumentNullException.ThrowIfNull(sesion);
        ArgumentNullException.ThrowIfNull(sesiones);
        ArgumentNullException.ThrowIfNull(usuarios);
        ArgumentNullException.ThrowIfNull(turnos);
        ArgumentNullException.ThrowIfNull(cuentas);
        ArgumentNullException.ThrowIfNull(contabilizar);
        ArgumentNullException.ThrowIfNull(controlLavado);
        ArgumentNullException.ThrowIfNull(reloj);

        _ejecutor = ejecutor;
        _unidadDeTrabajo = unidadDeTrabajo;
        _sesion = sesion;
        _sesiones = sesiones;
        _usuarios = usuarios;
        _turnos = turnos;
        _cuentas = cuentas;
        _contabilizar = contabilizar;
        _controlLavado = controlLavado;
        _reloj = reloj;
    }

    /// <summary>Valida si un código contable corresponde a cuentas prohibidas de giros o recaudación a terceros (<c>2302</c> a <c>2304</c>).</summary>
    public static bool EsCuentaTercerosProhibida(string? codigoCuenta)
    {
        if (string.IsNullOrWhiteSpace(codigoCuenta))
        {
            return false;
        }

        var limpio = codigoCuenta.Trim();
        return limpio.StartsWith("2302", StringComparison.Ordinal)
            || limpio.StartsWith("2303", StringComparison.Ordinal)
            || limpio.StartsWith("2304", StringComparison.Ordinal);
    }

    /// <summary>Registra la orden de pago en efectivo en una sola unidad de trabajo.</summary>
    public async Task<RespuestaAplicacion<OrdenDePagoDto>> RegistrarOrdenPago(
        RegistrarOrdenDePagoComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionBasica();
        if (actor.EsFallo)
        {
            return RespuestaAplicacion.Fallo<OrdenDePagoDto>(actor.Error.Codigo, actor.Error.Mensaje);
        }

        if (comando.ComandoId == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<OrdenDePagoDto>("E-COM-COMANDO-ID", "El identificador del comando es obligatorio.");
        }

        if (comando.PersonaBeneficiarioId == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<OrdenDePagoDto>("E-PER-PERSONA-ID", "Debe indicar la persona beneficiaria de la orden de pago.");
        }

        if (string.IsNullOrWhiteSpace(comando.BeneficiarioNombre) || string.IsNullOrWhiteSpace(comando.Concepto))
        {
            return RespuestaAplicacion.Fallo<OrdenDePagoDto>("E-TES-ORDEN-DATOS", "El beneficiario y el concepto de la orden de pago son obligatorios.");
        }

        if (string.IsNullOrWhiteSpace(comando.DocumentoSoporte))
        {
            return RespuestaAplicacion.Fallo<OrdenDePagoDto>("E-TES-ORDEN-SOPORTE", "El documento que respalda la orden de pago es obligatorio.");
        }

        if (comando.MontoCentavos <= 0 || comando.MontoCentavos > Caja.MontoMaximoCentavos)
        {
            return RespuestaAplicacion.Fallo<OrdenDePagoDto>("E-TES-MONTO-INVALIDO", "El monto de la orden de pago debe ser mayor que cero.");
        }

        if (EsCuentaTercerosProhibida(comando.CodigoCuentaContable))
        {
            return RespuestaAplicacion.Fallo<OrdenDePagoDto>(
                "E-TES-CUENTA-TERCEROS-PROHIBIDA",
                "La caja solo registra pagos propios; no se admiten cuentas 2302 a 2304 de giros ni recaudación a terceros (COMYF Arts. 163.4 y 473 a 477).");
        }

        var estrategia = new EstrategiaRegistrarOrdenDePago(this, comando, actor.Valor);
        var respuesta = await _ejecutor.EjecutarParaServicio(estrategia, ct).ConfigureAwait(false);
        if (respuesta.EsFallo && estrategia.RechazoPlaPendiente is { } rechazo)
        {
            await using var txSecuencial = await _unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            await _controlLavado.RegistrarAlertaRechazoEnSecuencial(
                txSecuencial,
                new RegistrarAlertaRechazoEfectivoComando(
                    rechazo.PersonaId,
                    SocioId: null,
                    rechazo.FechaOperativa,
                    rechazo.Monto.Centavos,
                    rechazo.CodigoSenal,
                    rechazo.Motivo,
                    ComandoId: null),
                ct).ConfigureAwait(false);
        }

        return respuesta;
    }

    private Resultado<Guid> ValidarSesionBasica() =>
        !_sesion.Autenticada || _sesion.EsSistema || _sesion.UsuarioId is not { Version: 7 } actorId || _sesion.SesionId is not { Version: 7 }
            ? Error.Funcional("E-SEG-SESION", "Se requiere una sesión de cajero autenticada para registrar órdenes de pago.")
            : actorId;

    private async Task<Resultado> AutorizarCajeroAsync(ITransaccionUnidadDeTrabajo tx, Guid actorId, CancellationToken ct)
    {
        var usuario = await _usuarios.ObtenerPorId(tx, actorId, ct).ConfigureAwait(false);
        if (usuario is null || usuario.Estado != EstadoUsuario.Activo)
        {
            return Error.Funcional("E-SEG-SESION", "El usuario de la sesión no está activo.");
        }

        var rolesYPermisos = await _sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        if (!rolesYPermisos.Roles.Contains(RolCajero, StringComparer.Ordinal)
            || !rolesYPermisos.Permisos.Contains(PermisoRegistrarOrdenDePago, StringComparer.Ordinal))
        {
            return Error.Funcional("E-SEG-PERMISO-DENEGADO", "Solo un cajero activo con el permiso d9.registrar_orden_de_pago puede registrar órdenes de pago.");
        }

        return Resultado.Exito();
    }

    private async Task<Resultado<SalidaComando<OrdenDePagoDto>>> EjecutarEnTransaccionAsync(
        ITransaccionUnidadDeTrabajo tx,
        RegistrarOrdenDePagoComando comando,
        Guid cajeroId,
        Action<RechazoPlaPendiente> registrarRechazoPla,
        CancellationToken ct)
    {
        var autorizado = await AutorizarCajeroAsync(tx, cajeroId, ct).ConfigureAwait(false);
        if (autorizado.EsFallo)
        {
            return autorizado.Error;
        }

        var fechaOperativa = await _usuarios.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
        if (fechaOperativa is not { } fecha)
        {
            return Error.Funcional(CodigosError.Reg013, "No existe una fecha operativa abierta.");
        }

        TurnoCaja? turno = comando.TurnoId is { } tid && tid != Guid.Empty
            ? await _turnos.ObtenerPorId(tx, tid, ct).ConfigureAwait(false)
            : await _turnos.ObtenerTurnoAbiertoPorCajero(tx, cajeroId, ct).ConfigureAwait(false);
        if (turno is null || turno.Estado != EstadoTurno.Abierto || turno.CajeroId != cajeroId)
        {
            return Error.Funcional(CodigosError.Tes001, "Se requiere un turno ABIERTO del cajero para entregar efectivo.");
        }

        var monto = Dinero.DeCentavos(comando.MontoCentavos);
        if (turno.SaldoSistema.Centavos < monto.Centavos)
        {
            return Error.Funcional(
                "E-TES-EFECTIVO-INSUFICIENTE",
                $"El efectivo disponible en el turno (USD {turno.SaldoSistema}) no alcanza para la orden de pago (USD {monto}).");
        }

        var tipoId = await _cuentas.ObtenerTipoTransaccionPorCodigo(tx, CodigoTipoOrdenPago, ct).ConfigureAwait(false);
        if (tipoId is null)
        {
            return Error.Tecnico("E-TES-TIPO-NO-CONFIGURADO", "No existe el tipo de transacción ORDEN_PAGO.");
        }

        var evalPlaRes = await _controlLavado.EvaluarEnTransaccion(
            tx,
            new EvaluarControlEfectivoComando(
                ComandoId: null,
                SocioId: null,
                PersonaId: comando.PersonaBeneficiarioId,
                TipoTransaccionId: tipoId.Value,
                CodigoTipoTransaccion: CodigoTipoOrdenPago,
                MontoCentavos: monto.Centavos,
                DescripcionOperacion: $"Orden de pago a {comando.BeneficiarioNombre.Trim()}: {comando.Concepto.Trim()}",
                CuentaAhorroId: null,
                EvaluarTopeResu: false,
                ForzarAfectaEfectivo: true),
            ct).ConfigureAwait(false);
        if (evalPlaRes.EsFallo)
        {
            return evalPlaRes.Error;
        }

        var evalPla = evalPlaRes.Valor;
        if (!evalPla.Permitida)
        {
            registrarRechazoPla(new RechazoPlaPendiente(
                evalPla.PersonaId,
                evalPla.FechaOperativa,
                monto,
                evalPla.CodigoSenalPla ?? MotorPla.CodigoSenalRechazoEfectivoMaximo,
                $"Orden de pago a {comando.BeneficiarioNombre.Trim()}: {evalPla.Mensaje}"));
            return Error.Funcional(evalPla.CodigoRechazo ?? MotorPla.CodigoErrorEfectivoMaximo, evalPla.Mensaje);
        }

        var docSoporte = comando.DocumentoSoporte.Trim();
        Guid? cuentaDebeExplicitaId = null;
        if (!string.IsNullOrWhiteSpace(comando.CodigoCuentaContable))
        {
            var ctaRes = await _contabilizar
                .ResolverCuentaContableParaOrdenAsync(tx, comando.CodigoCuentaContable, fecha, ct)
                .ConfigureAwait(false);
            if (ctaRes.EsFallo)
            {
                return ctaRes.Error;
            }

            cuentaDebeExplicitaId = ctaRes.Valor;
        }

        var reglaDf = await _cuentas.ObtenerReglaDobleFirmaTipoTransaccion(tx, tipoId.Value, ct).ConfigureAwait(false);
        var requiereDf = reglaDf is { RequiereDobleFirma: true } regla
            && (regla.MontoDobleFirma.Centavos == 0 || monto.Centavos >= regla.MontoDobleFirma.Centavos);

        Guid? aprobadorEfectivo = comando.AprobadoPor;
        if (requiereDf && comando.SolicitudAprobacionId is null)
        {
            var intencionId = Guid.CreateVersion7();
            var solicitudId = Guid.CreateVersion7();
            var ahoraUtc = _reloj.GetUtcNow();
            var payload = JsonSerializer.Serialize(new
            {
                op = OperacionRegistrarOrdenDePago,
                turno = turno.TurnoId.ToString("D"),
                beneficiario = comando.PersonaBeneficiarioId.ToString("D"),
                monto = monto.Centavos,
                soporte = docSoporte,
                fecha = fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            });
            var huella = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(payload)));

            await _cuentas.RegistrarIntencionYSolicitudAprobacion(
                tx,
                new IntencionFinancieraRetiroEntrada(
                    intencionId,
                    Version: 1,
                    OperacionRegistrarOrdenDePago,
                    CuentaId: null,
                    VersionProductoId: null,
                    monto.Centavos,
                    turno.TurnoId,
                    fecha,
                    cajeroId,
                    payload,
                    huella,
                    ahoraUtc),
                new SolicitudAprobacionRetiroEntrada(
                    solicitudId,
                    OperacionRegistrarOrdenDePago,
                    TablaTransaccion,
                    turno.TurnoId.ToString("D"),
                    cajeroId,
                    ahoraUtc,
                    intencionId),
                ct).ConfigureAwait(false);

            var pendiente = new OrdenDePagoDto(
                PendienteDobleFirma: true,
                SolicitudAprobacionId: solicitudId,
                IntencionFinancieraId: intencionId,
                TransaccionId: null,
                Comprobante: null,
                AsientoId: null,
                NumeroAsiento: null,
                TurnoId: turno.TurnoId,
                FechaContable: fecha,
                MontoCentavos: monto.Centavos,
                SaldoSistemaTurnoResultanteCentavos: turno.SaldoSistema.Centavos,
                BeneficiarioNombre: comando.BeneficiarioNombre.Trim(),
                Concepto: comando.Concepto.Trim(),
                DocumentoSoporte: docSoporte);
            return new SalidaComando<OrdenDePagoDto>(solicitudId.ToString("D"), pendiente);
        }

        if (comando.SolicitudAprobacionId is { } solId)
        {
            var ctxSol = await _cuentas.ObtenerSolicitudAprobacionRetiro(tx, solId, ct).ConfigureAwait(false);
            if (ctxSol is null || !string.Equals(ctxSol.Estado, "APROBADA", StringComparison.Ordinal) || ctxSol.Consumida)
            {
                return Error.Funcional(CodigosError.Tes013, "La solicitud de doble firma no existe, no está aprobada o ya fue consumida.");
            }

            if (ctxSol.MontoCentavosIntencion != monto.Centavos)
            {
                return Error.Funcional("E-AUD-INTENCION-DISTINTA", "El monto de la orden de pago no coincide con la intención aprobada.");
            }

            aprobadorEfectivo = ctxSol.AprobadorId;
        }

        var contabRes = await _contabilizar.EjecutarEnTransaccion(
            tx,
            new SolicitudContabilizacion(
                tipoId.Value,
                monto,
                $"Orden de pago a {comando.BeneficiarioNombre.Trim()}: {comando.Concepto.Trim()}",
                TurnoId: turno.TurnoId,
                ProveedorId: comando.ProveedorId,
                DocumentoSoporte: docSoporte,
                FechaContable: fecha,
                AprobadoPor: aprobadorEfectivo,
                SolicitudAprobacionId: comando.SolicitudAprobacionId,
                Partidas: cuentaDebeExplicitaId is { } cuentaDebeId
                    ? [new PartidaAContabilizar(monto, Referencia: docSoporte, CuentaDebeId: cuentaDebeId)]
                    : null),
            ct).ConfigureAwait(false);
        if (contabRes.EsFallo)
        {
            return contabRes.Error;
        }

        var contab = contabRes.Valor;
        await _cuentas.DecrementarSaldoSistemaTurno(tx, turno.TurnoId, monto, ct).ConfigureAwait(false);

        var dto = new OrdenDePagoDto(
            PendienteDobleFirma: false,
            SolicitudAprobacionId: comando.SolicitudAprobacionId,
            IntencionFinancieraId: null,
            TransaccionId: contab.TransaccionId,
            Comprobante: contab.Comprobante,
            AsientoId: contab.AsientoId,
            NumeroAsiento: contab.NumeroAsiento,
            TurnoId: turno.TurnoId,
            FechaContable: fecha,
            MontoCentavos: monto.Centavos,
            SaldoSistemaTurnoResultanteCentavos: turno.SaldoSistema.Centavos - monto.Centavos,
            BeneficiarioNombre: comando.BeneficiarioNombre.Trim(),
            Concepto: comando.Concepto.Trim(),
            DocumentoSoporte: docSoporte);

        return new SalidaComando<OrdenDePagoDto>(contab.TransaccionId.ToString("D"), dto);
    }

    private sealed record RechazoPlaPendiente(Guid PersonaId, DateOnly FechaOperativa, Dinero Monto, string CodigoSenal, string Motivo);

    private sealed class EstrategiaRegistrarOrdenDePago(
        ServicioRegistrarOrdenDePago servicio,
        RegistrarOrdenDePagoComando comando,
        Guid cajeroId)
        : IEstrategiaComandoIdempotente<OrdenDePagoDto>
    {
        public Guid ComandoId => comando.ComandoId;
        public string Operacion => OperacionRegistrarOrdenDePago;
        public string EntidadTabla => TablaTransaccion;
        public RechazoPlaPendiente? RechazoPlaPendiente { get; private set; }

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarCajeroAsync(tx, cajeroId, ct);

        public Task<Resultado<SalidaComando<OrdenDePagoDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct) =>
            servicio.EjecutarEnTransaccionAsync(transaccion, comando, cajeroId, r => RechazoPlaPendiente = r, ct);
    }
}
