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
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Aplicacion.Puertos.Socios;
using SICAFIN.Dominio.Ahorro;
using SICAFIN.Dominio.CajaYTesoreria;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ContabilidadYNomina;
using SICAFIN.Dominio.PersonasSociosYOrganos;
using SICAFIN.Dominio.PrevencionDeLavadoDeActivos;
using SICAFIN.Dominio.SeguridadAuditoriaYDatosPersonales;

namespace SICAFIN.Aplicacion.D1;

/// <summary>Consulta de titular, saldos, bloqueos y disponible retirable antes de confirmar un retiro (<c>CU-D1.3</c> pasos 1-2).</summary>
public sealed record ConsultarCuentaRetiroConsulta(
    Guid? CuentaAhorroId = null,
    string? NumeroCuenta = null);

/// <summary>Proyección de titular y disponibilidad real de retiro para confirmación del cajero (<c>CU-D1.3</c>).</summary>
public sealed record CuentaRetiroConsultaDto(
    Guid CuentaAhorroId,
    string NumeroCuenta,
    Guid SocioId,
    Guid PersonaId,
    string EstadoSocio,
    string IdentificacionTitular,
    string NombreTitular,
    string EstadoCuenta,
    long SaldoContableCentavos,
    long SaldoBloqueadoCentavos,
    long SaldoDisponibleVistaCentavos,
    long SaldoMinimoCentavos,
    long MontoMaximoRetirableCentavos);

/// <summary>Comando idempotente para registrar un retiro de ahorro en efectivo (<c>CU-D1.3</c>, <c>SCRUM-47</c>).</summary>
public sealed record RetirarAhorroComando(
    Guid ComandoId,
    Guid? CuentaAhorroId,
    string? NumeroCuenta,
    long MontoCentavos,
    Guid? TurnoId = null,
    string Naturaleza = "D",
    string? DocumentoSoporte = null,
    Guid? SolicitudAprobacionId = null,
    Guid? AprobadoPor = null,
    DatosFormularioLicitudEntrada? FormularioLicitud = null);

/// <summary>Comprobante PDF emitido tras el <c>COMMIT</c> mediante <c>SD-C4</c> (<c>SCRUM-147</c>).</summary>
public sealed record ComprobanteRetiroDto(
    string NombreArchivo,
    string TipoContenido,
    byte[] Contenido,
    string HuellaSha256);

/// <summary>Resultado confirmado de un retiro de ahorro o de una solicitud pendiente de doble firma (<c>CU-D1.3</c>, <c>SCRUM-47</c>).</summary>
public sealed record RetiroAhorroDto(
    bool PendienteDobleFirma,
    Guid? SolicitudAprobacionId,
    Guid? IntencionFinancieraId,
    Guid? MovimientoId,
    Guid? TransaccionId,
    string? Comprobante,
    Guid? AsientoId,
    string? NumeroAsiento,
    Guid CuentaAhorroId,
    string NumeroCuenta,
    Guid SocioId,
    Guid TurnoId,
    DateOnly FechaContable,
    long MontoCentavos,
    long SaldoAnteriorCentavos,
    long SaldoResultanteCentavos,
    long SaldoDisponibleResultanteCentavos,
    long MontoMaximoRetirableResultanteCentavos,
    string EstadoCuentaResultante,
    Guid? FormularioLicitudId,
    ComprobanteRetiroDto? ComprobantePdf,
    string HuellaSolicitud);

/// <summary>
/// Caso de uso <c>CU-D1.3 Retirar ahorro</c> (<c>SD-D1.3</c>, <c>SCRUM-47</c>):
/// consulta titular y monto máximo retirable (<c>v_aho_saldo_disponible − aho_componente_ahorro.saldo_minimo</c>),
/// exige turno <c>ABIERTO</c> del cajero (<c>R-01</c>), valida bloqueos vigentes (<c>R-02</c>),
/// ejecuta control PLA en egresos de efectivo (<c>SD-C2</c>, sin sumar al tope RESU),
/// gestiona doble firma con intención inmutable (<c>R-03</c>, <c>aud_intencion_financiera</c> + <c>aud_solicitud_aprobacion</c>),
/// contabiliza atómicamente con <c>Contabilizar</c> (<c>SD-C1</c>, <c>Componente = "CAPITAL"</c>),
/// debita <c>aho_movimiento_ahorro</c> (<c>'D'</c>), <c>aho_saldo_componente</c> y <c>aho_cuenta_ahorro</c>,
/// actualiza <c>tes_turno_caja</c> y emite el comprobante PDF tras el <c>COMMIT</c>.
/// </summary>
public sealed class ServicioRetirarAhorro
{
    /// <summary>Permiso funcional requerido en <c>aud_rol_permiso</c> para retirar ahorro (<c>SCRUM-47</c>).</summary>
    public const string PermisoRetirarAhorro = "d1.retirar_ahorro";

    /// <summary>Nombre estable de la operación idempotente en <c>aud_comando_procesado</c> y <c>aud_solicitud_aprobacion</c>.</summary>
    public const string OperacionRetirarAhorro = "D1.RetirarAhorro";

    private const string RolCajero = "CAJERO";
    private const string TablaTransaccion = "tes_transaccion";
    private const string ComponenteContableCapital = "CAPITAL";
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
    private readonly ICuentaAhorroRepositorio _cuentas;
    private readonly Contabilizar _contabilizar;
    private readonly ServicioControlLavadoEnEfectivo _controlLavado;
    private readonly ITraductorErrores _traductorErrores;
    private readonly TimeProvider _reloj;
    private readonly IExportadorReporte? _exportadorReporte;

    /// <summary>Inicializa el servicio transaccional de retiros de ahorro en ventanilla (<c>CU-D1.3</c>).</summary>
    public ServicioRetirarAhorro(
        EjecutorComandoIdempotente ejecutor,
        IUnidadDeTrabajo unidadDeTrabajo,
        ISesion sesion,
        ISesionUsuarioRepositorio sesiones,
        IUsuarioAccesoRepositorio usuarios,
        ITurnoCajaRepositorio turnos,
        ISocioRepositorio socios,
        ICuentaAhorroRepositorio cuentas,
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
        ArgumentNullException.ThrowIfNull(cuentas);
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
        _cuentas = cuentas;
        _contabilizar = contabilizar;
        _controlLavado = controlLavado;
        _traductorErrores = traductorErrores;
        _reloj = reloj ?? TimeProvider.System;
        _exportadorReporte = exportadorReporte;
    }

    /// <summary>Consulta titular, saldos, bloqueos vigentes y monto máximo retirable (<c>CU-D1.3</c> pasos 1-2).</summary>
    public async Task<RespuestaAplicacion<CuentaRetiroConsultaDto>> ConsultarCuenta(
        ConsultarCuentaRetiroConsulta consulta,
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
                "Ingrese el identificador o el número de cuenta de ahorro para consultar.");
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

            var fechaOperativa = await _usuarios.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false)
                ?? DateOnly.FromDateTime(_reloj.GetUtcNow().UtcDateTime);

            var resumen = await _cuentas
                .ObtenerResumenParaRetiro(tx, consulta.CuentaAhorroId, consulta.NumeroCuenta, fechaOperativa, ct)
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

    /// <summary>
    /// Ejecuta el retiro de ahorro en una sola unidad de trabajo (<c>BEGIN IMMEDIATE … COMMIT</c>).
    /// Si la operación requiere doble firma y no incluye <c>SolicitudAprobacionId</c>, confirma una
    /// solicitud pendiente con intención financiera inmutable y libera el escritor (<c>CA-4</c>).
    /// </summary>
    public async Task<RespuestaAplicacion<RetiroAhorroDto>> Retirar(
        RetirarAhorroComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionBasica();
        if (actor.EsFallo)
        {
            return RespuestaAplicacion.Fallo<RetiroAhorroDto>(actor.Error.Codigo, actor.Error.Mensaje);
        }

        if (comando.ComandoId == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<RetiroAhorroDto>(
                "E-COM-COMANDO-ID",
                "El identificador del comando es obligatorio.");
        }

        var validacionEntrada = ValidarEntradaRetiro(comando);
        if (validacionEntrada.EsFallo)
        {
            return RespuestaAplicacion.Fallo<RetiroAhorroDto>(
                validacionEntrada.Error.Codigo,
                validacionEntrada.Error.Mensaje);
        }

        var huellaSolicitud = CalcularHuellaSolicitud(comando);
        var estrategia = new EstrategiaRetirarAhorro(this, comando, actor.Valor, huellaSolicitud);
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

    private static Resultado ValidarEntradaRetiro(RetirarAhorroComando comando)
    {
        var naturalezaValida = CuentaAhorro.ValidarNaturalezaRetiro(comando.Naturaleza);
        if (naturalezaValida.EsFallo)
        {
            return naturalezaValida.Error;
        }

        if (comando.MontoCentavos <= 0 || comando.MontoCentavos > CuentaAhorro.MontoMaximoCentavos)
        {
            return Error.Funcional(
                "E-AHO-MONTO-INVALIDO",
                "El monto del retiro debe ser mayor que cero y no superar el máximo permitido.");
        }

        if ((comando.CuentaAhorroId is null || comando.CuentaAhorroId == Guid.Empty)
            && string.IsNullOrWhiteSpace(comando.NumeroCuenta))
        {
            return Error.Funcional(
                "E-AHO-CUENTA-REQUERIDA",
                "Debe indicar el identificador o el número de la cuenta de ahorro.");
        }

        if (comando.TurnoId == Guid.Empty)
        {
            return Error.Funcional(
                "E-TES-TURNO-ID-INVALIDO",
                "El identificador del turno de caja no es válido.");
        }

        if (comando.SolicitudAprobacionId == Guid.Empty)
        {
            return Error.Funcional(
                CodigosError.Tes013,
                "El identificador de la solicitud de aprobación no es válido.");
        }

        if (comando.AprobadoPor == Guid.Empty)
        {
            return Error.Funcional(
                CodigosError.Tes013,
                "El identificador del aprobador no es válido.");
        }

        return Resultado.Exito();
    }

    private Resultado<Guid> ValidarSesionBasica() =>
        !_sesion.Autenticada || _sesion.EsSistema || _sesion.UsuarioId is not { Version: 7 } actorId || _sesion.SesionId is not { Version: 7 }
            ? Error.Funcional(
                "E-SEG-SESION",
                "Se requiere una sesión de usuario autenticada para operar retiros de ahorro.")
            : actorId;

    private async Task<Resultado> AutorizarCajeroAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        CancellationToken ct)
    {
        var usuario = await _usuarios.ObtenerPorId(tx, actorId, ct).ConfigureAwait(false);
        if (usuario is null || usuario.Estado != EstadoUsuario.Activo)
        {
            return Error.Funcional(
                "E-SEG-SESION",
                "El usuario de la sesión no se encuentra activo para operar en ventanilla.");
        }

        var rolesYPermisos = await _sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        if (!rolesYPermisos.Roles.Contains(RolCajero, StringComparer.Ordinal)
            || !rolesYPermisos.Permisos.Contains(PermisoRetirarAhorro, StringComparer.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-PERMISO-DENEGADO",
                "Solo un cajero activo con el permiso d1.retirar_ahorro puede registrar retiros de ahorro.");
        }

        return Resultado.Exito();
    }

    private async Task<Resultado<SalidaComando<RetiroAhorroDto>>> EjecutarRetiroEnTransaccionAsync(
        ITransaccionUnidadDeTrabajo tx,
        RetirarAhorroComando comando,
        Guid cajeroId,
        string huellaSolicitud,
        Action<RechazoPlaPendiente> registrarRechazoPla,
        CancellationToken ct)
    {
        var fechaOperativa = await _usuarios.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
        if (fechaOperativa is not { } fecha)
        {
            return Error.Funcional(
                CodigosError.Reg013,
                "No existe una fecha operativa abierta para registrar el retiro de ahorro.");
        }

        var turnoRes = await ResolverTurnoAbiertoCajeroAsync(tx, comando.TurnoId, cajeroId, fecha, ct).ConfigureAwait(false);
        if (turnoRes.EsFallo)
        {
            return turnoRes.Error;
        }

        var turno = turnoRes.Valor;

        var cuenta = comando.CuentaAhorroId is { } cuentaId && cuentaId != Guid.Empty
            ? await _cuentas.ObtenerPorId(tx, cuentaId, ct).ConfigureAwait(false)
            : await _cuentas.ObtenerPorNumeroCuenta(tx, comando.NumeroCuenta!.Trim(), ct).ConfigureAwait(false);
        if (cuenta is null)
        {
            return Error.Funcional("E-AHO-CUENTA-NO-ENCONTRADA", "La cuenta de ahorro indicada no existe.");
        }

        if (cuenta.Estado == EstadoCuentaAhorro.Cancelada)
        {
            return Error.Funcional(
                CodigosError.Aho007,
                "La cuenta está cancelada y no admite movimientos. Seleccione una cuenta activa.");
        }

        if (cuenta.Estado == EstadoCuentaAhorro.Bloqueada)
        {
            return Error.Funcional(
                "E-AHO-CUENTA-BLOQUEADA",
                "La cuenta está inmovilizada o bloqueada y no admite retiros.");
        }

        var socio = await _socios.ObtenerPorId(tx, cuenta.SocioId, ct).ConfigureAwait(false);
        if (socio is null)
        {
            return Error.Funcional("E-PER-SOCIO-NO-ENCONTRADO", "El socio titular de la cuenta no existe.");
        }

        if (socio.Estado != EstadoSocio.Activo)
        {
            return Error.Funcional(
                "E-PER-SOCIO-NO-ACTIVO",
                "Solo un socio en estado ACTIVO puede registrar retiros en su cuenta de ahorro.");
        }

        var productoCtx = await _cuentas.ObtenerProductoAhorroVigente(tx, fecha, ct).ConfigureAwait(false);
        if (productoCtx is null)
        {
            return Error.Funcional(
                "E-AHO-PRODUCTO-NO-VIGENTE",
                "No existe un producto de ahorro a la vista activo vigente para registrar el retiro.");
        }

        if (!productoCtx.Componente.Retirable)
        {
            return Error.Funcional(
                "E-AHO-COMPONENTE-NO-RETIRABLE",
                "El componente de ahorro configurado no admite retiros a la vista.");
        }

        var tipoRetiroId = await _cuentas.ObtenerTipoTransaccionRetiroAhorroId(tx, ct).ConfigureAwait(false);
        if (tipoRetiroId is null)
        {
            return Error.Tecnico(
                "E-TES-TIPO-NO-CONFIGURADO",
                "No existe el tipo de transacción RET_AHO configurado en tes_tipo_transaccion.");
        }

        var monto = Dinero.DeCentavos(comando.MontoCentavos);
        var (_, saldoDisponibleVista) = await _cuentas
            .ObtenerDisponibilidadRetiro(tx, cuenta.CuentaAhorroId, ct)
            .ConfigureAwait(false);

        var saldoMinimoComponente = productoCtx.Componente.SaldoMinimo;
        var montoMaximoRetirable = CuentaAhorro.CalcularMontoMaximoRetirable(saldoDisponibleVista, saldoMinimoComponente);
        if (monto.Centavos > montoMaximoRetirable.Centavos)
        {
            return Error.Funcional(
                "E-AHO-SALDO-INSUFICIENTE",
                $"El monto solicitado (USD {monto}) supera el monto máximo retirable de la cuenta (USD {montoMaximoRetirable}).");
        }

        var evalPlaRes = await _controlLavado
            .EvaluarEnTransaccion(
                tx,
                new EvaluarControlEfectivoComando(
                    ComandoId: null,
                    SocioId: socio.SocioId,
                    PersonaId: socio.PersonaId,
                    TipoTransaccionId: tipoRetiroId.Value,
                    CodigoTipoTransaccion: null,
                    MontoCentavos: monto.Centavos,
                    DescripcionOperacion: $"Retiro de ahorro en cuenta {cuenta.NumeroCuenta}",
                    CuentaAhorroId: cuenta.CuentaAhorroId,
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
                $"Retiro de ahorro cuenta {cuenta.NumeroCuenta}: {evalPla.Mensaje}"));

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
                    $"El efectivo acumulado del mes alcanza el umbral de licitud vigente (USD {Dinero.DeCentavos(evalPla.UmbralLicitudVigenteCentavos)}). Registre el formulario de licitud de fondos antes de finalizar el retiro.");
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

        var componenteId = cuenta.SaldosComponentes.Any(s => s.ComponenteId == productoCtx.Componente.ComponenteId)
            ? productoCtx.Componente.ComponenteId
            : cuenta.SaldosComponentes.Count > 0
                ? cuenta.SaldosComponentes[0].ComponenteId
                : productoCtx.Componente.ComponenteId;

        var (payloadIntencionJson, huellaIntencion) = ConstruirIntencionFinancieraCanon(
            cuenta.CuentaAhorroId,
            componenteId,
            monto.Centavos,
            turno.TurnoId,
            fecha,
            cajeroId);

        var reglaDobleFirma = await _cuentas
            .ObtenerReglaDobleFirmaTipoTransaccion(tx, tipoRetiroId.Value, ct)
            .ConfigureAwait(false);
        var requiereDobleFirma = reglaDobleFirma is { RequiereDobleFirma: true } regla
            && (regla.MontoDobleFirma.Centavos == 0 || monto.Centavos >= regla.MontoDobleFirma.Centavos);

        Guid? aprobadorEfectivo = comando.AprobadoPor;
        if (requiereDobleFirma && comando.SolicitudAprobacionId is null)
        {
            var intencionId = Guid.CreateVersion7();
            var solicitudId = Guid.CreateVersion7();
            var ahoraUtc = _reloj.GetUtcNow();

            await _cuentas
                .RegistrarIntencionYSolicitudAprobacion(
                    tx,
                    new IntencionFinancieraRetiroEntrada(
                        intencionId,
                        Version: 1,
                        OperacionRetirarAhorro,
                        cuenta.CuentaAhorroId,
                        componenteId,
                        monto.Centavos,
                        turno.TurnoId,
                        fecha,
                        cajeroId,
                        payloadIntencionJson,
                        huellaIntencion,
                        ahoraUtc),
                    new SolicitudAprobacionRetiroEntrada(
                        solicitudId,
                        OperacionRetirarAhorro,
                        TablaTransaccion,
                        cuenta.CuentaAhorroId.ToString("D"),
                        cajeroId,
                        ahoraUtc,
                        intencionId),
                    ct)
                .ConfigureAwait(false);

            var pendienteDto = new RetiroAhorroDto(
                PendienteDobleFirma: true,
                SolicitudAprobacionId: solicitudId,
                IntencionFinancieraId: intencionId,
                MovimientoId: null,
                TransaccionId: null,
                Comprobante: null,
                AsientoId: null,
                NumeroAsiento: null,
                CuentaAhorroId: cuenta.CuentaAhorroId,
                NumeroCuenta: cuenta.NumeroCuenta,
                SocioId: socio.SocioId,
                TurnoId: turno.TurnoId,
                FechaContable: fecha,
                MontoCentavos: monto.Centavos,
                SaldoAnteriorCentavos: cuenta.SaldoContable.Centavos,
                SaldoResultanteCentavos: cuenta.SaldoContable.Centavos,
                SaldoDisponibleResultanteCentavos: saldoDisponibleVista.Centavos,
                MontoMaximoRetirableResultanteCentavos: montoMaximoRetirable.Centavos,
                EstadoCuentaResultante: cuenta.EstadoComoTexto(),
                FormularioLicitudId: null,
                ComprobantePdf: null,
                HuellaSolicitud: huellaSolicitud);

            return new SalidaComando<RetiroAhorroDto>(
                solicitudId.ToString("D", CultureInfo.InvariantCulture),
                pendienteDto);
        }

        if (comando.SolicitudAprobacionId is { } solicitudAprobacionId)
        {
            var validacionSolicitud = await ValidarSolicitudAprobacionAsync(
                tx,
                solicitudAprobacionId,
                cajeroId,
                comando.AprobadoPor,
                cuenta.CuentaAhorroId,
                componenteId,
                monto.Centavos,
                turno.TurnoId,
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
            ? null
            : comando.DocumentoSoporte.Trim();

        var solicitudContab = new SolicitudContabilizacion(
            tipoRetiroId.Value,
            monto,
            $"Retiro en cuenta de ahorro {cuenta.NumeroCuenta}",
            TurnoId: turno.TurnoId,
            SocioId: socio.SocioId,
            DocumentoSoporte: documentoSoporteLimpio,
            FechaContable: fecha,
            AprobadoPor: aprobadorEfectivo,
            SolicitudAprobacionId: comando.SolicitudAprobacionId,
            Partidas:
            [
                new PartidaAContabilizar(
                    monto,
                    Componente: ComponenteContableCapital,
                    ProductoId: productoCtx.Producto.ProductoId,
                    SocioId: socio.SocioId,
                    Referencia: documentoSoporteLimpio),
            ]);

        var contabRes = await _contabilizar.EjecutarEnTransaccion(tx, solicitudContab, ct).ConfigureAwait(false);
        if (contabRes.EsFallo)
        {
            return contabRes.Error;
        }

        var contab = contabRes.Valor;

        Guid? formularioLicitudId = null;
        if (evalPla.RequiereFormularioLicitud)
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

        var saldoAnterior = cuenta.SaldoContable;
        var movimientoRes = cuenta.Retirar(
            Guid.CreateVersion7(),
            contab.TransaccionId,
            componenteId,
            monto,
            fecha,
            saldoDisponibleVista,
            saldoMinimoComponente,
            productoCtx.Componente.Retirable);
        if (movimientoRes.EsFallo)
        {
            return movimientoRes.Error;
        }

        var turnoRegistroRes = turno.Registrar(monto, esIngreso: false);
        if (turnoRegistroRes.EsFallo)
        {
            return turnoRegistroRes.Error;
        }

        await _cuentas.RegistrarRetiro(tx, cuenta, movimientoRes.Valor, ct).ConfigureAwait(false);
        await _cuentas.DecrementarSaldoSistemaTurno(tx, turno.TurnoId, monto, ct).ConfigureAwait(false);

        var saldoDisponibleResultante = Dinero.DeCentavos(saldoDisponibleVista.Centavos - monto.Centavos);
        var montoMaximoResultante = CuentaAhorro.CalcularMontoMaximoRetirable(saldoDisponibleResultante, saldoMinimoComponente);

        var dto = new RetiroAhorroDto(
            PendienteDobleFirma: false,
            SolicitudAprobacionId: comando.SolicitudAprobacionId,
            IntencionFinancieraId: null,
            MovimientoId: movimientoRes.Valor.MovimientoId,
            TransaccionId: contab.TransaccionId,
            Comprobante: contab.Comprobante,
            AsientoId: contab.AsientoId,
            NumeroAsiento: contab.NumeroAsiento,
            CuentaAhorroId: cuenta.CuentaAhorroId,
            NumeroCuenta: cuenta.NumeroCuenta,
            SocioId: socio.SocioId,
            TurnoId: turno.TurnoId,
            FechaContable: contab.FechaContable,
            MontoCentavos: monto.Centavos,
            SaldoAnteriorCentavos: saldoAnterior.Centavos,
            SaldoResultanteCentavos: cuenta.SaldoContable.Centavos,
            SaldoDisponibleResultanteCentavos: saldoDisponibleResultante.Centavos,
            MontoMaximoRetirableResultanteCentavos: montoMaximoResultante.Centavos,
            EstadoCuentaResultante: cuenta.EstadoComoTexto(),
            FormularioLicitudId: formularioLicitudId,
            ComprobantePdf: null,
            HuellaSolicitud: huellaSolicitud);

        return new SalidaComando<RetiroAhorroDto>(
            contab.TransaccionId.ToString("D", CultureInfo.InvariantCulture),
            dto);
    }

    private async Task<Resultado<Guid>> ValidarSolicitudAprobacionAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid solicitudAprobacionId,
        Guid cajeroId,
        Guid? aprobadoPorExplicito,
        Guid cuentaAhorroId,
        Guid componenteId,
        long montoCentavos,
        Guid turnoId,
        DateOnly fechaOperativa,
        string huellaIntencion,
        CancellationToken ct)
    {
        var solicitud = await _cuentas
            .ObtenerSolicitudAprobacionRetiro(tx, solicitudAprobacionId, ct)
            .ConfigureAwait(false);
        if (solicitud is null)
        {
            return Error.Funcional(
                CodigosError.Tes013,
                "La solicitud de aprobación indicada no existe.");
        }

        if (!string.Equals(solicitud.Operacion, OperacionRetirarAhorro, StringComparison.Ordinal))
        {
            return Error.Funcional(
                CodigoErrorIntencionDistinta,
                "La solicitud de aprobación corresponde a una operación distinta al retiro de ahorro.");
        }

        if (string.Equals(solicitud.Estado, "RECHAZADA", StringComparison.Ordinal))
        {
            return Error.Funcional(
                CodigosError.Tes013,
                "La solicitud de aprobación fue rechazada por el supervisor; no se puede ejecutar el retiro.");
        }

        if (!string.Equals(solicitud.Estado, "APROBADA", StringComparison.Ordinal))
        {
            return Error.Funcional(
                CodigosError.Tes013,
                "La solicitud de aprobación aún se encuentra pendiente de resolución del supervisor.");
        }

        if (solicitud.SolicitanteId != cajeroId)
        {
            return Error.Funcional(
                CodigosError.Tes013,
                "La solicitud de aprobación pertenece a otro cajero solicitante.");
        }

        if (solicitud.AprobadorId is not { } aprobadorId || aprobadorId == cajeroId)
        {
            return Error.Funcional(
                CodigosError.Tes013,
                "La solicitud de aprobación requiere un aprobador distinto del cajero solicitante.");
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
            || !string.Equals(solicitud.TipoOperacionIntencion, OperacionRetirarAhorro, StringComparison.Ordinal)
            || solicitud.CuentaIdIntencion != cuentaAhorroId
            || solicitud.ComponenteIdIntencion != componenteId
            || solicitud.MontoCentavosIntencion != montoCentavos
            || solicitud.TurnoIdIntencion != turnoId
            || solicitud.FechaOperativaIntencion != fechaOperativa
            || solicitud.SolicitanteIdIntencion != cajeroId
            || !string.Equals(solicitud.HuellaIntencion, huellaIntencion, StringComparison.Ordinal))
        {
            return Error.Funcional(
                CodigoErrorIntencionDistinta,
                "Los parámetros del retiro (cuenta, monto, turno o fecha) no coinciden con la intención aprobada; genere una nueva solicitud de doble firma.");
        }

        return aprobadorId;
    }

    private async Task<Resultado<TurnoCaja>> ResolverTurnoAbiertoCajeroAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid? turnoIdSolicitado,
        Guid cajeroId,
        DateOnly fechaOperativa,
        CancellationToken ct)
    {
        var turno = turnoIdSolicitado is { } turnoId
            ? await _turnos.ObtenerPorId(tx, turnoId, ct).ConfigureAwait(false)
            : await _turnos.ObtenerTurnoAbiertoPorCajero(tx, cajeroId, ct).ConfigureAwait(false);

        if (turno is null || turno.Estado != EstadoTurno.Abierto)
        {
            return Error.Funcional(
                "E-TES-TURNO-NO-ABIERTO",
                "Debe mantener un turno de caja ABIERTO para registrar retiros en efectivo (R-01).");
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

    private async Task<ComprobanteRetiroDto?> EmitirComprobantePostCommitAsync(
        RetiroAhorroDto datos,
        CancellationToken ct)
    {
        if (_exportadorReporte is null)
        {
            return null;
        }

        var tabla = new TablaReporte(
            Titulo: $"Comprobante de retiro de ahorro {datos.Comprobante}",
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
                new Dictionary<string, object?> { ["Concepto"] = "Fecha contable", ["Valor"] = datos.FechaContable },
                new Dictionary<string, object?> { ["Concepto"] = "Cuenta de ahorro", ["Valor"] = datos.NumeroCuenta },
                new Dictionary<string, object?> { ["Concepto"] = "Monto retirado (USD)", ["Valor"] = Dinero.DeCentavos(datos.MontoCentavos) },
                new Dictionary<string, object?> { ["Concepto"] = "Saldo anterior (USD)", ["Valor"] = Dinero.DeCentavos(datos.SaldoAnteriorCentavos) },
                new Dictionary<string, object?> { ["Concepto"] = "Saldo resultante (USD)", ["Valor"] = Dinero.DeCentavos(datos.SaldoResultanteCentavos) },
            ]);

        var archivoRes = await _exportadorReporte.GenerarArchivo(tabla, FormatoSalida.Pdf, ct).ConfigureAwait(false);
        if (archivoRes.EsFallo)
        {
            return null;
        }

        var archivo = archivoRes.Valor;
        return new ComprobanteRetiroDto(
            archivo.NombreArchivo,
            archivo.TipoContenido,
            archivo.Contenido,
            archivo.HuellaSha256);
    }

    private static (string PayloadJson, string HuellaSha256) ConstruirIntencionFinancieraCanon(
        Guid cuentaId,
        Guid componenteId,
        long montoCentavos,
        Guid turnoId,
        DateOnly fechaOperativa,
        Guid solicitanteId)
    {
        var carga = new
        {
            version = 1,
            tipoOperacion = OperacionRetirarAhorro,
            cuentaId = cuentaId.ToString("D"),
            componenteId = componenteId.ToString("D"),
            montoCentavos,
            turnoId = turnoId.ToString("D"),
            fechaOperativa = fechaOperativa.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            solicitanteId = solicitanteId.ToString("D"),
        };

        var json = JsonSerializer.Serialize(carga, OpcionesJsonCanonico);
        var huella = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(json)));
        return (json, huella);
    }

    private static string CalcularHuellaSolicitud(RetirarAhorroComando comando)
    {
        var carga = new
        {
            comando.CuentaAhorroId,
            NumeroCuenta = string.IsNullOrWhiteSpace(comando.NumeroCuenta) ? null : comando.NumeroCuenta.Trim(),
            comando.MontoCentavos,
            comando.TurnoId,
            Naturaleza = comando.Naturaleza?.Trim().ToUpperInvariant(),
            DocumentoSoporte = string.IsNullOrWhiteSpace(comando.DocumentoSoporte) ? null : comando.DocumentoSoporte.Trim(),
            comando.SolicitudAprobacionId,
            comando.AprobadoPor,
            FormularioLicitud = comando.FormularioLicitud is null
                ? null
                : new
                {
                    BeneficiarioFinal = comando.FormularioLicitud.BeneficiarioFinal?.Trim(),
                    OrigenFondos = comando.FormularioLicitud.OrigenFondos?.Trim(),
                    DestinoFondos = comando.FormularioLicitud.DestinoFondos?.Trim(),
                    Forma = comando.FormularioLicitud.Forma?.Trim().ToUpperInvariant(),
                    comando.FormularioLicitud.ArchivoId,
                },
        };

        var json = JsonSerializer.Serialize(carga, OpcionesJsonCanonico);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(json)));
    }

    private sealed record RechazoPlaPendiente(
        Guid SocioId,
        Guid PersonaId,
        DateOnly FechaOperativa,
        Dinero Monto,
        string CodigoSenalPla,
        string Motivo);

    private sealed class EstrategiaRetirarAhorro(
        ServicioRetirarAhorro propietario,
        RetirarAhorroComando comando,
        Guid cajeroId,
        string huellaSolicitud) : IEstrategiaComandoIdempotente<RetiroAhorroDto>
    {
        public RechazoPlaPendiente? RechazoPlaPendiente { get; private set; }

        public Guid ComandoId => comando.ComandoId;

        public string Operacion => OperacionRetirarAhorro;

        public string EntidadTabla => TablaTransaccion;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => propietario.AutorizarCajeroAsync(tx, cajeroId, ct);

        public Task<Resultado<SalidaComando<RetiroAhorroDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            propietario.EjecutarRetiroEnTransaccionAsync(
                transaccion,
                comando,
                cajeroId,
                huellaSolicitud,
                rechazo => RechazoPlaPendiente = rechazo,
                ct);

        public Resultado<RetiroAhorroDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            ArgumentNullException.ThrowIfNull(existente);
            var previo = existente.Como<RetiroAhorroDto>();
            return string.Equals(previo.HuellaSolicitud, huellaSolicitud, StringComparison.Ordinal)
                ? previo
                : Error.Funcional(
                    "E-COM-IDEMPOTENCIA-CONFLICTO",
                    "El identificador del comando ya fue utilizado con una solicitud de retiro distinta.");
        }
    }
}
