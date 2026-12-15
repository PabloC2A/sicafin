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

/// <summary>Comando idempotente para registrar una orden de ingreso propia en efectivo.</summary>
public sealed record RegistrarOrdenDeIngresoComando(
    Guid ComandoId,
    Guid? TurnoId,
    Guid PersonaEntregaId,
    Guid? SocioId,
    string QuienEntregaNombre,
    string Concepto,
    long MontoCentavos,
    string? DocumentoSoporte = null,
    string? CodigoCuentaContable = null,
    Guid? SolicitudAprobacionId = null,
    Guid? AprobadoPor = null,
    DatosFormularioLicitudEntrada? FormularioLicitud = null);

/// <summary>Resultado confirmado de una orden de ingreso o solicitud pendiente de doble firma.</summary>
public sealed record OrdenDeIngresoDto(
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
    Guid? FormularioLicitudId,
    string QuienEntregaNombre,
    string Concepto);

/// <summary>
/// Caso de uso Registrar orden de ingreso:
/// exige turno <c>ABIERTO</c> del cajero (<c>R-01</c>), prohíbe cuentas <c>2302</c> a <c>2304</c>
/// de recaudación a terceros, controla <c>UMBRAL_LICITUD</c>
/// y <c>EFECTIVO_MAXIMO</c> vía,
/// aplica doble firma si <c>ORDEN_INGRESO</c> la configura (<c>R-03</c>),
/// contabiliza atómicamente e incrementa el efectivo del turno.
/// </summary>
public sealed class ServicioRegistrarOrdenDeIngreso
{
    /// <summary>Permiso funcional requerido en <c>aud_rol_permiso</c>.</summary>
    public const string PermisoRegistrarOrdenDeIngreso = "d9.registrar_orden_de_ingreso";

    /// <summary>Nombre estable de la operación idempotente en <c>aud_comando_procesado</c>.</summary>
    public const string OperacionRegistrarOrdenDeIngreso = "D9.RegistrarOrdenDeIngreso";

    private const string RolCajero = "CAJERO";
    private const string CodigoTipoOrdenIngreso = "ORDEN_INGRESO";
    private const string TablaTransaccion = "tes_transaccion";
    private const string CodigoErrorLicitudRequerida = "E-PLA-LICITUD-REQUERIDA";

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

    /// <summary>Inicializa el servicio transaccional de órdenes de ingreso.</summary>
    public ServicioRegistrarOrdenDeIngreso(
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

    /// <summary>Registra la orden de ingreso en efectivo en una sola unidad de trabajo.</summary>
    public async Task<RespuestaAplicacion<OrdenDeIngresoDto>> RegistrarOrdenIngreso(
        RegistrarOrdenDeIngresoComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionBasica();
        if (actor.EsFallo)
        {
            return RespuestaAplicacion.Fallo<OrdenDeIngresoDto>(actor.Error.Codigo, actor.Error.Mensaje);
        }

        if (comando.ComandoId == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<OrdenDeIngresoDto>("E-COM-COMANDO-ID", "El identificador del comando es obligatorio.");
        }

        if (comando.PersonaEntregaId == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<OrdenDeIngresoDto>("E-PER-PERSONA-ID", "Debe indicar la persona que entrega el dinero.");
        }

        if (string.IsNullOrWhiteSpace(comando.QuienEntregaNombre) || string.IsNullOrWhiteSpace(comando.Concepto))
        {
            return RespuestaAplicacion.Fallo<OrdenDeIngresoDto>("E-TES-ORDEN-DATOS", "Quien entrega el dinero y el concepto son obligatorios.");
        }

        if (comando.MontoCentavos <= 0 || comando.MontoCentavos > Caja.MontoMaximoCentavos)
        {
            return RespuestaAplicacion.Fallo<OrdenDeIngresoDto>("E-TES-MONTO-INVALIDO", "El monto de la orden de ingreso debe ser mayor que cero.");
        }

        if (ServicioRegistrarOrdenDePago.EsCuentaTercerosProhibida(comando.CodigoCuentaContable))
        {
            return RespuestaAplicacion.Fallo<OrdenDeIngresoDto>(
                "E-TES-CUENTA-TERCEROS-PROHIBIDA",
                "La caja solo registra cobros propios; no se admiten cuentas 2302 a 2304 para recaudación a terceros (COMYF Arts. 163.4 y 473 a 477).");
        }

        var estrategia = new EstrategiaRegistrarOrdenDeIngreso(this, comando, actor.Valor);
        var respuesta = await _ejecutor.EjecutarParaServicio(estrategia, ct).ConfigureAwait(false);
        if (respuesta.EsFallo && estrategia.RechazoPlaPendiente is { } rechazo)
        {
            await using var txSecuencial = await _unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            await _controlLavado.RegistrarAlertaRechazoEnSecuencial(
                txSecuencial,
                new RegistrarAlertaRechazoEfectivoComando(
                    rechazo.PersonaId,
                    comando.SocioId,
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
            ? Error.Funcional("E-SEG-SESION", "Se requiere una sesión de cajero autenticada para registrar órdenes de ingreso.")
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
            || !rolesYPermisos.Permisos.Contains(PermisoRegistrarOrdenDeIngreso, StringComparer.Ordinal))
        {
            return Error.Funcional("E-SEG-PERMISO-DENEGADO", "Solo un cajero activo con el permiso d9.registrar_orden_de_ingreso puede registrar órdenes de ingreso.");
        }

        return Resultado.Exito();
    }

    private async Task<Resultado<SalidaComando<OrdenDeIngresoDto>>> EjecutarEnTransaccionAsync(
        ITransaccionUnidadDeTrabajo tx,
        RegistrarOrdenDeIngresoComando comando,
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
            return Error.Funcional(CodigosError.Tes001, "Se requiere un turno ABIERTO del cajero para recibir efectivo.");
        }

        var tipoId = await _cuentas.ObtenerTipoTransaccionPorCodigo(tx, CodigoTipoOrdenIngreso, ct).ConfigureAwait(false);
        if (tipoId is null)
        {
            return Error.Tecnico("E-TES-TIPO-NO-CONFIGURADO", "No existe el tipo de transacción ORDEN_INGRESO.");
        }

        var monto = Dinero.DeCentavos(comando.MontoCentavos);
        var evalPlaRes = await _controlLavado.EvaluarEnTransaccion(
            tx,
            new EvaluarControlEfectivoComando(
                ComandoId: null,
                SocioId: comando.SocioId,
                PersonaId: comando.PersonaEntregaId,
                TipoTransaccionId: tipoId.Value,
                CodigoTipoTransaccion: CodigoTipoOrdenIngreso,
                MontoCentavos: monto.Centavos,
                DescripcionOperacion: $"Orden de ingreso de {comando.QuienEntregaNombre.Trim()}: {comando.Concepto.Trim()}",
                CuentaAhorroId: null,
                EvaluarTopeResu: false),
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
                $"Orden de ingreso de {comando.QuienEntregaNombre.Trim()}: {evalPla.Mensaje}"));
            return Error.Funcional(evalPla.CodigoRechazo ?? MotorPla.CodigoErrorEfectivoMaximo, evalPla.Mensaje);
        }

        if (evalPla.RequiereFormularioLicitud)
        {
            if (comando.FormularioLicitud is null)
            {
                return Error.Funcional(
                    CodigoErrorLicitudRequerida,
                    $"El efectivo acumulado del mes alcanza el umbral de licitud vigente (USD {Dinero.DeCentavos(evalPla.UmbralLicitudVigenteCentavos)}). Registre el formulario de licitud antes de continuar.");
            }

            var valLic = FormularioLicitud.ValidarDatos(new DatosFormularioLicitud(
                comando.FormularioLicitud.BeneficiarioFinal,
                comando.FormularioLicitud.OrigenFondos,
                comando.FormularioLicitud.DestinoFondos,
                comando.FormularioLicitud.Forma,
                comando.FormularioLicitud.ArchivoId));
            if (valLic.EsFallo)
            {
                return valLic.Error;
            }
        }

        Guid? cuentaHaberExplicitaId = null;
        if (!string.IsNullOrWhiteSpace(comando.CodigoCuentaContable))
        {
            var ctaRes = await _contabilizar
                .ResolverCuentaContableParaOrdenAsync(tx, comando.CodigoCuentaContable, fecha, ct)
                .ConfigureAwait(false);
            if (ctaRes.EsFallo)
            {
                return ctaRes.Error;
            }

            cuentaHaberExplicitaId = ctaRes.Valor;
        }

        var reglaDf = await _cuentas.ObtenerReglaDobleFirmaTipoTransaccion(tx, tipoId.Value, ct).ConfigureAwait(false);
        var requiereDf = reglaDf is { RequiereDobleFirma: true } regla
            && (regla.MontoDobleFirma.Centavos == 0 || monto.Centavos >= regla.MontoDobleFirma.Centavos);

        var docSoporte = string.IsNullOrWhiteSpace(comando.DocumentoSoporte) ? null : comando.DocumentoSoporte.Trim();
        Guid? aprobadorEfectivo = comando.AprobadoPor;
        if (requiereDf && comando.SolicitudAprobacionId is null)
        {
            var intencionId = Guid.CreateVersion7();
            var solicitudId = Guid.CreateVersion7();
            var ahoraUtc = _reloj.GetUtcNow();
            var payload = JsonSerializer.Serialize(new
            {
                op = OperacionRegistrarOrdenDeIngreso,
                turno = turno.TurnoId.ToString("D"),
                persona = comando.PersonaEntregaId.ToString("D"),
                monto = monto.Centavos,
                fecha = fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            });
            var huella = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(payload)));

            await _cuentas.RegistrarIntencionYSolicitudAprobacion(
                tx,
                new IntencionFinancieraRetiroEntrada(
                    intencionId,
                    Version: 1,
                    OperacionRegistrarOrdenDeIngreso,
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
                    OperacionRegistrarOrdenDeIngreso,
                    TablaTransaccion,
                    turno.TurnoId.ToString("D"),
                    cajeroId,
                    ahoraUtc,
                    intencionId),
                ct).ConfigureAwait(false);

            var pendiente = new OrdenDeIngresoDto(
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
                FormularioLicitudId: null,
                QuienEntregaNombre: comando.QuienEntregaNombre.Trim(),
                Concepto: comando.Concepto.Trim());
            return new SalidaComando<OrdenDeIngresoDto>(solicitudId.ToString("D"), pendiente);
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
                return Error.Funcional("E-AUD-INTENCION-DISTINTA", "El monto de la orden de ingreso no coincide con la intención aprobada.");
            }

            aprobadorEfectivo = ctxSol.AprobadorId;
        }

        var contabRes = await _contabilizar.EjecutarEnTransaccion(
            tx,
            new SolicitudContabilizacion(
                tipoId.Value,
                monto,
                $"Orden de ingreso de {comando.QuienEntregaNombre.Trim()}: {comando.Concepto.Trim()}",
                TurnoId: turno.TurnoId,
                SocioId: comando.SocioId,
                DocumentoSoporte: docSoporte,
                FechaContable: fecha,
                AprobadoPor: aprobadorEfectivo,
                SolicitudAprobacionId: comando.SolicitudAprobacionId,
                Partidas: cuentaHaberExplicitaId is { } cuentaHaberId
                    ? [new PartidaAContabilizar(monto, SocioId: comando.SocioId, Referencia: docSoporte, CuentaHaberId: cuentaHaberId)]
                    : null),
            ct).ConfigureAwait(false);
        if (contabRes.EsFallo)
        {
            return contabRes.Error;
        }

        var contab = contabRes.Valor;

        Guid? formularioLicitudId = null;
        if (evalPla.RequiereFormularioLicitud)
        {
            var licRes = await _controlLavado.RegistrarFormularioLicitudEnTransaccion(
                tx,
                new RegistrarFormularioLicitudEnTransaccionComando(
                    contab.TransaccionId,
                    evalPla.ContraparteId,
                    fecha,
                    evalPla.EfectivoAcumuladoMesCentavos,
                    comando.FormularioLicitud!),
                ct).ConfigureAwait(false);
            if (licRes.EsFallo)
            {
                return licRes.Error;
            }

            formularioLicitudId = licRes.Valor.LicitudId;
        }

        await _cuentas.IncrementarSaldoSistemaTurno(tx, turno.TurnoId, monto, ct).ConfigureAwait(false);

        var dto = new OrdenDeIngresoDto(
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
            SaldoSistemaTurnoResultanteCentavos: turno.SaldoSistema.Centavos + monto.Centavos,
            FormularioLicitudId: formularioLicitudId,
            QuienEntregaNombre: comando.QuienEntregaNombre.Trim(),
            Concepto: comando.Concepto.Trim());

        return new SalidaComando<OrdenDeIngresoDto>(contab.TransaccionId.ToString("D"), dto);
    }

    private sealed record RechazoPlaPendiente(Guid PersonaId, DateOnly FechaOperativa, Dinero Monto, string CodigoSenal, string Motivo);

    private sealed class EstrategiaRegistrarOrdenDeIngreso(
        ServicioRegistrarOrdenDeIngreso servicio,
        RegistrarOrdenDeIngresoComando comando,
        Guid cajeroId)
        : IEstrategiaComandoIdempotente<OrdenDeIngresoDto>
    {
        public Guid ComandoId => comando.ComandoId;
        public string Operacion => OperacionRegistrarOrdenDeIngreso;
        public string EntidadTabla => TablaTransaccion;
        public RechazoPlaPendiente? RechazoPlaPendiente { get; private set; }

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarCajeroAsync(tx, cajeroId, ct);

        public Task<Resultado<SalidaComando<OrdenDeIngresoDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct) =>
            servicio.EjecutarEnTransaccionAsync(transaccion, comando, cajeroId, r => RechazoPlaPendiente = r, ct);
    }
}
