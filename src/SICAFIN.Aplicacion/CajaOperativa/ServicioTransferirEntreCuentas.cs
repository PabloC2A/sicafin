using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Ahorro;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Aplicacion.Puertos.Socios;
using SICAFIN.Dominio.Ahorro;

using SICAFIN.Dominio.Comun;

using SICAFIN.Dominio.Contabilidad;

using SICAFIN.Dominio.ControlAcceso;

using SICAFIN.Dominio.Regulacion;

using SICAFIN.Dominio.Socios;


namespace SICAFIN.Aplicacion.CajaOperativa;

/// <summary>Consulta de titular y saldos disponibles de una cuenta para confirmar transferencia (<c>CU-D1.9</c> pasos 1-2).</summary>
public sealed record ConsultarCuentaTransferenciaConsulta(
    Guid? CuentaAhorroId = null,
    string? NumeroCuenta = null);

/// <summary>Comando idempotente para transferir fondos entre cuentas de ahorro sin efectivo (<c>CU-D1.9</c>, <c>SCRUM-148</c>).</summary>
public sealed record TransferirEntreCuentasComando(
    Guid ComandoId,
    Guid? CuentaOrigenId,
    string? NumeroCuentaOrigen,
    Guid? CuentaDestinoId,
    string? NumeroCuentaDestino,
    long MontoCentavos,
    string? DocumentoSoporte = null,
    Guid? SolicitudAprobacionId = null,
    Guid? AprobadoPor = null);

/// <summary>Resultado confirmado de una transferencia entre cuentas o solicitud pendiente de doble firma (<c>CU-D1.9</c>).</summary>
public sealed record TransferenciaEntreCuentasDto(
    bool PendienteDobleFirma,
    Guid? SolicitudAprobacionId,
    Guid? IntencionFinancieraId,
    Guid? MovimientoDebitoId,
    Guid? MovimientoCreditoId,
    Guid? TransaccionId,
    string? Comprobante,
    Guid? AsientoId,
    string? NumeroAsiento,
    Guid CuentaOrigenId,
    string NumeroCuentaOrigen,
    Guid CuentaDestinoId,
    string NumeroCuentaDestino,
    DateOnly FechaContable,
    long MontoCentavos,
    long SaldoOrigenResultanteCentavos,
    long SaldoDestinoResultanteCentavos,
    bool AlertaRegimenArranque,
    IReadOnlyList<AlertaDepositoDto> Alertas);

/// <summary>
/// Caso de uso <c>CU-D1.9 Transferir entre cuentas</c> (<c>SD-D1.9</c>, <c>SCRUM-148</c>):
/// no mueve efectivo ni exige turno de caja, valida saldo disponible de origen (<c>R-02</c>),
/// controla <c>PCT_AHO_SOCIO</c> con régimen de arranque <c>LIM5_*</c> (<c>DEC-72</c>) y
/// <c>UMBRAL_RESU</c> (<c>SD-C3</c>) en destino con alerta secuencial al oficial de cumplimiento en caso de rechazo,
/// aplica doble firma si el tipo <c>TRANSF_AHO</c> lo exige (<c>R-03</c>), contabiliza atómicamente (<c>SD-C1</c>),
/// y debita origen + acredita destino en la misma unidad de trabajo.
/// </summary>
public sealed class ServicioTransferirEntreCuentas
{
    /// <summary>Permiso funcional requerido en <c>aud_rol_permiso</c> para transferir entre cuentas (<c>SCRUM-148</c>).</summary>
    public const string PermisoTransferirEntreCuentas = "d1.transferir_entre_cuentas";

    /// <summary>Nombre estable de la operación idempotente en <c>aud_comando_procesado</c>.</summary>
    public const string OperacionTransferirEntreCuentas = "D1.TransferirEntreCuentas";

    private const string RolCajero = "CAJERO";
    private const string CodigoTipoTransaccion = "TRANSF_AHO";
    private const string TablaTransaccion = "tes_transaccion";
    private const string ComponenteContableCapital = "CAPITAL";
    private const string CodigoAlertaRegimenArranque = "ALERTA-LIM5-ARRANQUE";

    private readonly EjecutorComandoIdempotente _ejecutor;
    private readonly IUnidadDeTrabajo _unidadDeTrabajo;
    private readonly ISesion _sesion;
    private readonly ISesionUsuarioRepositorio _sesiones;
    private readonly IUsuarioAccesoRepositorio _usuarios;
    private readonly ISocioRepositorio _socios;
    private readonly ICuentaAhorroRepositorio _cuentas;
    private readonly Contabilizar _contabilizar;
    private readonly VerificarLimites _verificarLimites;
    private readonly ITraductorErrores _traductorErrores;
    private readonly TimeProvider _reloj;

    /// <summary>Inicializa el servicio transaccional de transferencias entre cuentas de ahorro (<c>CU-D1.9</c>).</summary>
    public ServicioTransferirEntreCuentas(
        EjecutorComandoIdempotente ejecutor,
        IUnidadDeTrabajo unidadDeTrabajo,
        ISesion sesion,
        ISesionUsuarioRepositorio sesiones,
        IUsuarioAccesoRepositorio usuarios,
        ISocioRepositorio socios,
        ICuentaAhorroRepositorio cuentas,
        Contabilizar contabilizar,
        VerificarLimites verificarLimites,
        ITraductorErrores traductorErrores,
        TimeProvider reloj)
    {
        ArgumentNullException.ThrowIfNull(ejecutor);
        ArgumentNullException.ThrowIfNull(unidadDeTrabajo);
        ArgumentNullException.ThrowIfNull(sesion);
        ArgumentNullException.ThrowIfNull(sesiones);
        ArgumentNullException.ThrowIfNull(usuarios);
        ArgumentNullException.ThrowIfNull(socios);
        ArgumentNullException.ThrowIfNull(cuentas);
        ArgumentNullException.ThrowIfNull(contabilizar);
        ArgumentNullException.ThrowIfNull(verificarLimites);
        ArgumentNullException.ThrowIfNull(traductorErrores);
        ArgumentNullException.ThrowIfNull(reloj);

        _ejecutor = ejecutor;
        _unidadDeTrabajo = unidadDeTrabajo;
        _sesion = sesion;
        _sesiones = sesiones;
        _usuarios = usuarios;
        _socios = socios;
        _cuentas = cuentas;
        _contabilizar = contabilizar;
        _verificarLimites = verificarLimites;
        _traductorErrores = traductorErrores;
        _reloj = reloj;
    }

    /// <summary>Consulta titular y saldos disponibles de la cuenta para confirmación del cajero (<c>CU-D1.9</c> pasos 1-2).</summary>
    public async Task<RespuestaAplicacion<CuentaRetiroConsultaDto>> ConsultarCuenta(
        ConsultarCuentaTransferenciaConsulta consulta,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(consulta);

        var actor = ValidarSesionBasica();
        if (actor.EsFallo)
        {
            return RespuestaAplicacion.Fallo<CuentaRetiroConsultaDto>(actor.Error.Codigo, actor.Error.Mensaje);
        }

        if ((consulta.CuentaAhorroId is null || consulta.CuentaAhorroId == Guid.Empty)
            && string.IsNullOrWhiteSpace(consulta.NumeroCuenta))
        {
            return RespuestaAplicacion.Fallo<CuentaRetiroConsultaDto>(
                "E-AHO-CUENTA-REQUERIDA",
                "Ingrese el identificador o el número de cuenta de ahorro.");
        }

        try
        {
            await using var tx = await _unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            var autorizado = await AutorizarCajeroAsync(tx, actor.Valor, ct).ConfigureAwait(false);
            if (autorizado.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return RespuestaAplicacion.Fallo<CuentaRetiroConsultaDto>(autorizado.Error.Codigo, autorizado.Error.Mensaje);
            }

            var fecha = await _usuarios.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
            if (fecha is null)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return RespuestaAplicacion.Fallo<CuentaRetiroConsultaDto>(
                    CodigosError.Reg013,
                    "No existe una fecha operativa abierta.");
            }

            var resumen = await _cuentas
                .ObtenerResumenParaRetiro(tx, consulta.CuentaAhorroId, consulta.NumeroCuenta, fecha.Value, ct)
                .ConfigureAwait(false);
            await tx.Deshacer(ct).ConfigureAwait(false);

            if (resumen is null)
            {
                return RespuestaAplicacion.Fallo<CuentaRetiroConsultaDto>(
                    "E-AHO-CUENTA-NO-ENCONTRADA",
                    "La cuenta de ahorro indicada no existe.");
            }

            return RespuestaAplicacion.Exito(new CuentaRetiroConsultaDto(
                resumen.CuentaAhorroId,
                resumen.NumeroCuenta,
                resumen.SocioId,
                resumen.PersonaId,
                resumen.EstadoSocio,
                resumen.IdentificacionTitular,
                resumen.NombreTitular,
                resumen.EstadoCuenta,
                resumen.SaldoContable.Centavos,
                resumen.SaldoBloqueadoVigente.Centavos,
                resumen.SaldoDisponibleVista.Centavos,
                resumen.SaldoMinimoComponente.Centavos,
                resumen.MontoMaximoRetirable.Centavos));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            var error = _traductorErrores.Traducir(ex);
            return RespuestaAplicacion.Fallo<CuentaRetiroConsultaDto>(
                error.Codigo,
                error.Mensaje,
                error.Tipo == TipoError.Tecnico);
        }
    }

    /// <summary>Ejecuta la transferencia entre cuentas en una sola unidad de trabajo sin movimiento de efectivo (<c>CU-D1.9</c>).</summary>
    public async Task<RespuestaAplicacion<TransferenciaEntreCuentasDto>> Transferir(
        TransferirEntreCuentasComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionBasica();
        if (actor.EsFallo)
        {
            return RespuestaAplicacion.Fallo<TransferenciaEntreCuentasDto>(actor.Error.Codigo, actor.Error.Mensaje);
        }

        if (comando.ComandoId == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<TransferenciaEntreCuentasDto>(
                "E-COM-COMANDO-ID",
                "El identificador del comando es obligatorio.");
        }

        if (comando.MontoCentavos <= 0 || comando.MontoCentavos > CuentaAhorro.MontoMaximoCentavos)
        {
            return RespuestaAplicacion.Fallo<TransferenciaEntreCuentasDto>(
                "E-AHO-MONTO-INVALIDO",
                "El monto de la transferencia debe ser mayor que cero y no superar el máximo permitido.");
        }

        if (((comando.CuentaOrigenId is null || comando.CuentaOrigenId == Guid.Empty) && string.IsNullOrWhiteSpace(comando.NumeroCuentaOrigen))
            || ((comando.CuentaDestinoId is null || comando.CuentaDestinoId == Guid.Empty) && string.IsNullOrWhiteSpace(comando.NumeroCuentaDestino)))
        {
            return RespuestaAplicacion.Fallo<TransferenciaEntreCuentasDto>(
                "E-AHO-CUENTA-REQUERIDA",
                "Debe indicar las cuentas de ahorro de origen y destino.");
        }

        var estrategia = new EstrategiaTransferirEntreCuentas(this, comando, actor.Valor);
        var respuesta = await _ejecutor.EjecutarParaServicio(estrategia, ct).ConfigureAwait(false);
        if (respuesta.EsFallo && estrategia.RechazoResuPendiente is { } rechazo)
        {
            await _verificarLimites.RegistrarAlertaRechazoTopeResu(
                rechazo.SocioId,
                rechazo.FechaOperativa,
                rechazo.Monto,
                rechazo.Motivo,
                comandoId: null,
                ct).ConfigureAwait(false);
        }

        return respuesta;
    }

    private Resultado<Guid> ValidarSesionBasica() =>
        !_sesion.Autenticada || _sesion.EsSistema || _sesion.UsuarioId is not { Version: 7 } actorId || _sesion.SesionId is not { Version: 7 }
            ? Error.Funcional("E-SEG-SESION", "Se requiere una sesión de cajero autenticada para transferir entre cuentas.")
            : actorId;

    private async Task<Resultado> AutorizarCajeroAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        CancellationToken ct)
    {
        var usuario = await _usuarios.ObtenerPorId(tx, actorId, ct).ConfigureAwait(false);
        if (usuario is null || usuario.Estado != EstadoUsuario.Activo)
        {
            return Error.Funcional("E-SEG-SESION", "El usuario de la sesión no está activo.");
        }

        var rolesYPermisos = await _sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        if (!rolesYPermisos.Roles.Contains(RolCajero, StringComparer.Ordinal)
            || !rolesYPermisos.Permisos.Contains(PermisoTransferirEntreCuentas, StringComparer.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-PERMISO-DENEGADO",
                "Solo un cajero activo con el permiso d1.transferir_entre_cuentas puede transferir entre cuentas.");
        }

        return Resultado.Exito();
    }

    private async Task<Resultado<SalidaComando<TransferenciaEntreCuentasDto>>> EjecutarTransferenciaEnTransaccionAsync(
        ITransaccionUnidadDeTrabajo tx,
        TransferirEntreCuentasComando comando,
        Guid cajeroId,
        Action<RechazoResuPendiente> registrarRechazoResu,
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

        var cuentaOrigen = comando.CuentaOrigenId is { } origId && origId != Guid.Empty
            ? await _cuentas.ObtenerPorId(tx, origId, ct).ConfigureAwait(false)
            : await _cuentas.ObtenerPorNumeroCuenta(tx, comando.NumeroCuentaOrigen!.Trim(), ct).ConfigureAwait(false);
        if (cuentaOrigen is null)
        {
            return Error.Funcional("E-AHO-CUENTA-ORIGEN-NO-ENCONTRADA", "La cuenta de origen indicada no existe.");
        }

        var cuentaDestino = comando.CuentaDestinoId is { } destId && destId != Guid.Empty
            ? await _cuentas.ObtenerPorId(tx, destId, ct).ConfigureAwait(false)
            : await _cuentas.ObtenerPorNumeroCuenta(tx, comando.NumeroCuentaDestino!.Trim(), ct).ConfigureAwait(false);
        if (cuentaDestino is null)
        {
            return Error.Funcional("E-AHO-CUENTA-DESTINO-NO-ENCONTRADA", "La cuenta de destino indicada no existe.");
        }

        if (cuentaOrigen.CuentaAhorroId == cuentaDestino.CuentaAhorroId)
        {
            return Error.Funcional("E-AHO-MISMA-CUENTA", "La cuenta de origen y la cuenta de destino deben ser distintas.");
        }

        if (cuentaOrigen.Estado == EstadoCuentaAhorro.Cancelada || cuentaDestino.Estado == EstadoCuentaAhorro.Cancelada)
        {
            return Error.Funcional(CodigosError.Aho007, "Una cuenta cancelada no admite transferencias.");
        }

        if (cuentaOrigen.Estado == EstadoCuentaAhorro.Bloqueada)
        {
            return Error.Funcional("E-AHO-CUENTA-BLOQUEADA", "La cuenta de origen está bloqueada y no admite débitos.");
        }

        var socioOrigen = await _socios.ObtenerPorId(tx, cuentaOrigen.SocioId, ct).ConfigureAwait(false);
        var socioDestino = await _socios.ObtenerPorId(tx, cuentaDestino.SocioId, ct).ConfigureAwait(false);
        if (socioOrigen is null || socioOrigen.Estado != EstadoSocio.Activo
            || socioDestino is null || socioDestino.Estado != EstadoSocio.Activo)
        {
            return Error.Funcional("E-PER-SOCIO-NO-ACTIVO", "Tanto el socio titular de origen como el de destino deben estar ACTIVOS.");
        }

        var productoCtx = await _cuentas.ObtenerProductoAhorroVigente(tx, fecha, ct).ConfigureAwait(false);
        if (productoCtx is null)
        {
            return Error.Funcional("E-AHO-PRODUCTO-NO-VIGENTE", "No existe un producto de ahorro a la vista activo vigente.");
        }

        var tipoId = await _cuentas.ObtenerTipoTransaccionPorCodigo(tx, CodigoTipoTransaccion, ct).ConfigureAwait(false);
        if (tipoId is null)
        {
            return Error.Tecnico("E-TES-TIPO-NO-CONFIGURADO", "No existe el tipo de transacción TRANSF_AHO en tes_tipo_transaccion.");
        }

        var monto = Dinero.DeCentavos(comando.MontoCentavos);
        var (_, saldoDisponibleOrigen) = await _cuentas
            .ObtenerDisponibilidadRetiro(tx, cuentaOrigen.CuentaAhorroId, ct)
            .ConfigureAwait(false);
        var maximoRetirable = CuentaAhorro.CalcularMontoMaximoRetirable(saldoDisponibleOrigen, productoCtx.Componente.SaldoMinimo);
        if (monto.Centavos > maximoRetirable.Centavos)
        {
            return Error.Funcional(
                "E-AHO-SALDO-INSUFICIENTE",
                $"El monto solicitado (USD {monto}) supera el disponible de la cuenta de origen (USD {maximoRetirable}).");
        }

        var captaciones = await _cuentas.ObtenerContextoCaptaciones(tx, ct).ConfigureAwait(false);
        var evalPctRes = await _verificarLimites
            .VerificarDepositoEnTransaccion(
                tx,
                cuentaDestino.SaldoContable,
                monto,
                captaciones.TotalDepositos,
                captaciones.SociosConSaldo,
                ct)
            .ConfigureAwait(false);
        if (evalPctRes.EsFallo)
        {
            return evalPctRes.Error;
        }

        var evalPct = evalPctRes.Valor;
        if (evalPct.Evaluacion.Nivel == NivelEvaluacionLimite.Bloqueado)
        {
            return Error.Funcional(evalPct.Evaluacion.CodigoError!, evalPct.Evaluacion.Mensaje);
        }

        var evalResuRes = await _verificarLimites
            .EvaluarTopeResuEnTransaccion(
                tx,
                new VerificarTopeResuComando(
                    cuentaDestino.CuentaAhorroId,
                    monto,
                    $"Transferencia hacia cuenta {cuentaDestino.NumeroCuenta}"),
                ct)
            .ConfigureAwait(false);
        if (evalResuRes.EsFallo)
        {
            return evalResuRes.Error;
        }

        var evalResu = evalResuRes.Valor;
        if (evalResu.Evaluacion.Nivel == NivelEvaluacionLimite.Bloqueado)
        {
            registrarRechazoResu(new RechazoResuPendiente(
                evalResu.SocioId,
                evalResu.FechaOperativa,
                monto,
                $"Transferencia hacia cuenta {cuentaDestino.NumeroCuenta}: {evalResu.Evaluacion.Mensaje}"));
            return Error.Funcional(
                evalResu.Evaluacion.CodigoError ?? ValidadorLimites.CodigoErrorTopeResu,
                evalResu.Evaluacion.Mensaje);
        }

        var reglaDobleFirma = await _cuentas
            .ObtenerReglaDobleFirmaTipoTransaccion(tx, tipoId.Value, ct)
            .ConfigureAwait(false);
        var requiereDobleFirma = reglaDobleFirma is { RequiereDobleFirma: true } regla
            && (regla.MontoDobleFirma.Centavos == 0 || monto.Centavos >= regla.MontoDobleFirma.Centavos);

        var componenteOrigenId = cuentaOrigen.SaldosComponentes.Any(s => s.ComponenteId == productoCtx.Componente.ComponenteId)
            ? productoCtx.Componente.ComponenteId
            : cuentaOrigen.SaldosComponentes[0].ComponenteId;

        Guid? aprobadorEfectivo = comando.AprobadoPor;
        if (requiereDobleFirma && comando.SolicitudAprobacionId is null)
        {
            var intencionId = Guid.CreateVersion7();
            var solicitudId = Guid.CreateVersion7();
            var ahoraUtc = _reloj.GetUtcNow();
            var (payload, huella) = ConstruirPayloadYHuellaIntencion(
                cuentaOrigen.CuentaAhorroId,
                cuentaDestino.CuentaAhorroId,
                monto.Centavos,
                fecha);

            await _cuentas.RegistrarIntencionYSolicitudAprobacion(
                tx,
                new IntencionFinancieraRetiroEntrada(
                    intencionId,
                    Version: 1,
                    OperacionTransferirEntreCuentas,
                    cuentaOrigen.CuentaAhorroId,
                    componenteOrigenId,
                    monto.Centavos,
                    TurnoId: null,
                    fecha,
                    cajeroId,
                    payload,
                    huella,
                    ahoraUtc),
                new SolicitudAprobacionRetiroEntrada(
                    solicitudId,
                    OperacionTransferirEntreCuentas,
                    TablaTransaccion,
                    cuentaOrigen.CuentaAhorroId.ToString("D"),
                    cajeroId,
                    ahoraUtc,
                    intencionId),
                ct).ConfigureAwait(false);

            var pendiente = new TransferenciaEntreCuentasDto(
                PendienteDobleFirma: true,
                SolicitudAprobacionId: solicitudId,
                IntencionFinancieraId: intencionId,
                MovimientoDebitoId: null,
                MovimientoCreditoId: null,
                TransaccionId: null,
                Comprobante: null,
                AsientoId: null,
                NumeroAsiento: null,
                CuentaOrigenId: cuentaOrigen.CuentaAhorroId,
                NumeroCuentaOrigen: cuentaOrigen.NumeroCuenta,
                CuentaDestinoId: cuentaDestino.CuentaAhorroId,
                NumeroCuentaDestino: cuentaDestino.NumeroCuenta,
                FechaContable: fecha,
                MontoCentavos: monto.Centavos,
                SaldoOrigenResultanteCentavos: cuentaOrigen.SaldoContable.Centavos,
                SaldoDestinoResultanteCentavos: cuentaDestino.SaldoContable.Centavos,
                AlertaRegimenArranque: false,
                Alertas: []);
            return new SalidaComando<TransferenciaEntreCuentasDto>(solicitudId.ToString("D"), pendiente);
        }

        if (comando.SolicitudAprobacionId is { } solId)
        {
            var ctxSol = await _cuentas.ObtenerSolicitudAprobacionRetiro(tx, solId, ct).ConfigureAwait(false);
            if (ctxSol is null || !string.Equals(ctxSol.Estado, "APROBADA", StringComparison.Ordinal) || ctxSol.Consumida)
            {
                return Error.Funcional(CodigosError.Tes013, "La solicitud de doble firma no existe, no está aprobada o ya fue consumida.");
            }

            var (_, huellaEsperada) = ConstruirPayloadYHuellaIntencion(
                cuentaOrigen.CuentaAhorroId,
                cuentaDestino.CuentaAhorroId,
                monto.Centavos,
                fecha);

            if (ctxSol.MontoCentavosIntencion != monto.Centavos
                || ctxSol.CuentaIdIntencion != cuentaOrigen.CuentaAhorroId
                || (!string.IsNullOrWhiteSpace(ctxSol.HuellaIntencion)
                    && !string.Equals(ctxSol.HuellaIntencion, huellaEsperada, StringComparison.Ordinal)))
            {
                return Error.Funcional("E-AUD-INTENCION-DISTINTA", "Los datos de la transferencia no coinciden con la intención aprobada.");
            }

            aprobadorEfectivo = ctxSol.AprobadorId;
        }

        var docLimpio = string.IsNullOrWhiteSpace(comando.DocumentoSoporte) ? null : comando.DocumentoSoporte.Trim();
        var solicitudContab = new SolicitudContabilizacion(
            tipoId.Value,
            monto,
            $"Transferencia de cuenta {cuentaOrigen.NumeroCuenta} a {cuentaDestino.NumeroCuenta}",
            TurnoId: null,
            SocioId: socioOrigen.SocioId,
            DocumentoSoporte: docLimpio,
            FechaContable: fecha,
            AprobadoPor: aprobadorEfectivo,
            SolicitudAprobacionId: comando.SolicitudAprobacionId,
            Partidas:
            [
                new PartidaAContabilizar(
                    monto,
                    Componente: ComponenteContableCapital,
                    ProductoId: productoCtx.Producto.ProductoId,
                    SocioId: socioOrigen.SocioId,
                    Referencia: docLimpio),
            ]);

        var contabRes = await _contabilizar.EjecutarEnTransaccion(tx, solicitudContab, ct).ConfigureAwait(false);
        if (contabRes.EsFallo)
        {
            return contabRes.Error;
        }

        var contab = contabRes.Valor;

        var movDebitoRes = cuentaOrigen.Retirar(
            Guid.CreateVersion7(),
            contab.TransaccionId,
            componenteOrigenId,
            monto,
            fecha,
            saldoDisponibleOrigen,
            productoCtx.Componente.SaldoMinimo,
            productoCtx.Componente.Retirable);
        if (movDebitoRes.EsFallo)
        {
            return movDebitoRes.Error;
        }

        var componenteDestinoId = cuentaDestino.SaldosComponentes
            .FirstOrDefault(s => s.ComponenteId == productoCtx.Componente.ComponenteId)?.ComponenteId
            ?? (cuentaDestino.SaldosComponentes.Count > 0
                ? cuentaDestino.SaldosComponentes[0].ComponenteId
                : productoCtx.Componente.ComponenteId);
        var movCreditoRes = cuentaDestino.Depositar(
            Guid.CreateVersion7(),
            contab.TransaccionId,
            componenteDestinoId,
            monto,
            fecha);
        if (movCreditoRes.EsFallo)
        {
            return movCreditoRes.Error;
        }

        await _cuentas.RegistrarRetiro(tx, cuentaOrigen, movDebitoRes.Valor, ct).ConfigureAwait(false);
        await _cuentas.RegistrarDeposito(tx, cuentaDestino, movCreditoRes.Valor, ct).ConfigureAwait(false);

        var alertas = evalPct.Evaluacion.ExcepcionArranqueAplicada
            ? new[]
            {
                new AlertaDepositoDto("REPRESENTANTE_LEGAL", CodigoAlertaRegimenArranque, evalPct.Evaluacion.Mensaje),
                new AlertaDepositoDto("ORGANO_CONTROL", CodigoAlertaRegimenArranque, evalPct.Evaluacion.Mensaje),
            }
            : Array.Empty<AlertaDepositoDto>();

        var dto = new TransferenciaEntreCuentasDto(
            PendienteDobleFirma: false,
            SolicitudAprobacionId: comando.SolicitudAprobacionId,
            IntencionFinancieraId: null,
            MovimientoDebitoId: movDebitoRes.Valor.MovimientoId,
            MovimientoCreditoId: movCreditoRes.Valor.MovimientoId,
            TransaccionId: contab.TransaccionId,
            Comprobante: contab.Comprobante,
            AsientoId: contab.AsientoId,
            NumeroAsiento: contab.NumeroAsiento,
            CuentaOrigenId: cuentaOrigen.CuentaAhorroId,
            NumeroCuentaOrigen: cuentaOrigen.NumeroCuenta,
            CuentaDestinoId: cuentaDestino.CuentaAhorroId,
            NumeroCuentaDestino: cuentaDestino.NumeroCuenta,
            FechaContable: fecha,
            MontoCentavos: monto.Centavos,
            SaldoOrigenResultanteCentavos: cuentaOrigen.SaldoContable.Centavos,
            SaldoDestinoResultanteCentavos: cuentaDestino.SaldoContable.Centavos,
            AlertaRegimenArranque: evalPct.Evaluacion.ExcepcionArranqueAplicada,
            Alertas: alertas);

        return new SalidaComando<TransferenciaEntreCuentasDto>(contab.TransaccionId.ToString("D"), dto);
    }

    private static (string Payload, string Huella) ConstruirPayloadYHuellaIntencion(
        Guid cuentaOrigenId,
        Guid cuentaDestinoId,
        long montoCentavos,
        DateOnly fecha)
    {
        var payload = JsonSerializer.Serialize(new
        {
            op = OperacionTransferirEntreCuentas,
            origen = cuentaOrigenId.ToString("D"),
            destino = cuentaDestinoId.ToString("D"),
            monto = montoCentavos,
            fecha = fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        });
        var huella = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(payload)));
        return (payload, huella);
    }

    private sealed record RechazoResuPendiente(Guid SocioId, DateOnly FechaOperativa, Dinero Monto, string Motivo);

    private sealed class EstrategiaTransferirEntreCuentas(
        ServicioTransferirEntreCuentas servicio,
        TransferirEntreCuentasComando comando,
        Guid cajeroId)
        : IEstrategiaComandoIdempotente<TransferenciaEntreCuentasDto>
    {
        public Guid ComandoId => comando.ComandoId;
        public string Operacion => OperacionTransferirEntreCuentas;
        public string EntidadTabla => TablaTransaccion;
        public RechazoResuPendiente? RechazoResuPendiente { get; private set; }

        public Task<Resultado<SalidaComando<TransferenciaEntreCuentasDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct) =>
            servicio.EjecutarTransferenciaEnTransaccionAsync(
                transaccion,
                comando,
                cajeroId,
                r => RechazoResuPendiente = r,
                ct);
    }
}
