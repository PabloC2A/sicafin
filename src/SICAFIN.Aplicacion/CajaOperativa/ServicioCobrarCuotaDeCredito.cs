using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Aplicacion.PrevencionLavado;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Ahorro;
using SICAFIN.Aplicacion.Puertos.Aportaciones;
using SICAFIN.Aplicacion.Puertos.CajaOperativa;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Aplicacion.Puertos.Credito;
using SICAFIN.Aplicacion.Puertos.Socios;
using SICAFIN.Dominio.Ahorro;
using SICAFIN.Dominio.Aportaciones;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Contabilidad;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.Credito;
using SICAFIN.Dominio.PrevencionLavado;
using SICAFIN.Dominio.Productos;
using SICAFIN.Dominio.Socios;


namespace SICAFIN.Aplicacion.CajaOperativa;

/// <summary>Consulta previa del crédito vigente, cuotas pendientes y mora liquidada (pasos 1-2).</summary>
public sealed record ConsultarCreditoParaCobroConsulta(
    Guid? CreditoId = null,
    string? NumeroOperacion = null,
    string? CanalCodigo = null);

/// <summary>Detalle por cuota con mora liquidada sobre capital vencido.</summary>
public sealed record CuotaPendienteCobroDto(
    Guid CuotaId,
    int Numero,
    DateOnly Vencimiento,
    long CapitalCentavos,
    long InteresCentavos,
    long CapitalPagadoCentavos,
    long InteresPagadoCentavos,
    long MoraCalculadaCentavos,
    long MoraPagadaCentavos,
    long MoraPendienteCentavos,
    long SaldoPendienteTotalCentavos,
    string Estado);

/// <summary>Proyección del crédito, titular, prelación vigente y cuotas por cobrar.</summary>
public sealed record CreditoParaCobroConsultaDto(
    Guid CreditoId,
    string NumeroOperacion,
    Guid SocioId,
    Guid PersonaId,
    string NumeroSocio,
    string IdentificacionTitular,
    string NombreTitular,
    string EstadoSocio,
    Guid ProductoId,
    string EstadoCredito,
    string EstadoCartera,
    DateOnly FechaConsulta,
    int DiasMora,
    long SaldoCapitalCentavos,
    long CapitalVencidoCentavos,
    long InteresPendienteTotalCentavos,
    long MoraPendienteTotalCentavos,
    long TotalAPagarCentavos,
    string CanalCodigo,
    IReadOnlyList<string> OrdenImputacion,
    IReadOnlyList<CuotaPendienteCobroDto> Cuotas);

/// <summary>Fuente de fondeo declarada en un cobro de cuota de crédito (efectivo, ahorro, transferencia o aportación).</summary>
public sealed record FuentePagoEntrada(
    string TipoFuente,
    long MontoCentavos,
    Guid? CuentaAhorroId = null,
    Guid? CuentaInstitucionalId = null,
    string? Referencia = null);

/// <summary>Fuente de fondeo confirmada y persistida en <c>cre_pago_fuente</c>.</summary>
public sealed record FuentePagoAplicadaDto(
    Guid PagoFuenteId,
    string TipoFuente,
    long MontoCentavos,
    Guid? CuentaAhorroId,
    Guid? CuentaInstitucionalId,
    string? Referencia);

/// <summary>Comando idempotente para cobrar total o parcialmente cuotas de crédito.</summary>
public sealed record CobrarCuotaDeCreditoComando(
    Guid ComandoId,
    Guid? CreditoId = null,
    string? NumeroOperacion = null,
    long MontoCentavos = 0,
    Guid? TurnoId = null,
    string? CanalCodigo = null,
    string? DocumentoSoporte = null,
    Guid? SolicitudAprobacionId = null,
    Guid? AprobadoPor = null,
    DatosFormularioLicitudEntrada? FormularioLicitud = null,
    string? CodigoTipoTransaccion = null,
    IReadOnlyList<FuentePagoEntrada>? Fuentes = null);

/// <summary>Renglón imputado en <c>cre_pago_detalle</c> expuesto sin tipos de dominio.</summary>
public sealed record DetallePagoCuotaDto(
    Guid PagoDetalleId,
    Guid CuotaId,
    int NumeroCuota,
    Guid? CargoId,
    string Componente,
    long ValorCentavos);

/// <summary>Comprobante PDF emitido tras el <c>COMMIT</c>.</summary>
public sealed record ComprobanteCobroCuotaDto(
    string NombreArchivo,
    string TipoContenido,
    byte[] Contenido,
    string HuellaSha256);

/// <summary>Resultado confirmado del cobro de cuota o solicitud pendiente de doble firma.</summary>
public sealed record CobroCuotaCreditoDto(
    bool PendienteDobleFirma,
    Guid? SolicitudAprobacionId,
    Guid? IntencionFinancieraId,
    Guid? PagoId,
    Guid? TransaccionId,
    string? Comprobante,
    Guid? AsientoId,
    string? NumeroAsiento,
    Guid CreditoId,
    string NumeroOperacion,
    Guid SocioId,
    Guid CanalId,
    string CanalCodigo,
    Guid? TurnoId,
    DateOnly FechaContable,
    long MontoPagadoCentavos,
    long MoraImputadaCentavos,
    long InteresImputadoCentavos,
    long CapitalImputadoCentavos,
    long SaldoCapitalAnteriorCentavos,
    long SaldoCapitalResultanteCentavos,
    string EstadoCreditoResultante,
    Guid? FormularioLicitudId,
    IReadOnlyList<DetallePagoCuotaDto> Detalles,
    ComprobanteCobroCuotaDto? ComprobantePdf,
    string HuellaSolicitud,
    IReadOnlyList<FuentePagoAplicadaDto>? FuentesAplicadas = null);

/// <summary>
/// Caso de uso Cobrar cuota de crédito:
/// consulta el crédito vigente liquidando interés de mora por tramos vigentes sobre capital vencido
/// (sin anatocismo), exige turno <c>ABIERTO</c> del cajero en operaciones con efectivo
/// (<c>R-01</c>), controla <c>EFECTIVO_MAXIMO</c> y <c>UMBRAL_LICITUD</c> desde <see cref="IParametrosVigentes"/>
/// gestiona doble firma con intención inmutable (<c>R-03</c>), imputa el pago según la
/// prelación configurada por producto/canal (<c>MORA → INTERES → CAPITAL</c> por defecto), contabiliza
/// atómicamente con <c>Contabilizar</c>, persiste pago/detalles/cuotas/crédito en la misma
/// unidad de trabajo <c>BEGIN IMMEDIATE</c> y emite el comprobante con desglose tras el <c>COMMIT</c>.
/// </summary>
public sealed class ServicioCobrarCuotaDeCredito
{
    /// <summary>Permiso funcional requerido en <c>aud_rol_permiso</c> para cobrar cuotas de crédito.</summary>
    public const string PermisoCobrarCuota = "d1.cobrar_cuota_de_credito";

    /// <summary>Nombre estable de la operación idempotente en <c>aud_comando_procesado</c> y <c>aud_solicitud_aprobacion</c>.</summary>
    public const string OperacionCobrarCuota = "D1.CobrarCuotaDeCredito";

    /// <summary>Código canónico del tipo de transacción en <c>tes_tipo_transaccion</c> para pago de crédito.</summary>
    public const string CodigoTipoTransaccionPorDefecto = "PAGO_CRE";

    /// <summary>Código de canal de pago por defecto en estación de caja.</summary>
    public const string CodigoCanalPorDefecto = "VENTANILLA";

    private const string RolCajero = "CAJERO";
    private const string TablaTransaccion = "tes_transaccion";
    private const string CodigoErrorLicitudRequerida = "E-PLA-LICITUD-REQUERIDA";
    private const string CodigoErrorIntencionDistinta = "E-AUD-INTENCION-DISTINTA";
    private const long MontoMaximoCentavos = 999_999_999_999_999L;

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
    private readonly IParametrosVigentes _parametrosVigentes;
    private readonly Contabilizar _contabilizar;
    private readonly ServicioControlLavadoEnEfectivo _controlLavado;
    private readonly ITraductorErrores _traductorErrores;
    private readonly TimeProvider _reloj;
    private readonly IExportadorReporte? _exportadorReporte;
    private readonly ICuentaAhorroRepositorio? _cuentasAhorro;
    private readonly ICuentaAportacionRepositorio? _cuentasAportacion;

    /// <summary>Inicializa el servicio transaccional de cobro de cuotas de crédito.</summary>
    public ServicioCobrarCuotaDeCredito(
        EjecutorComandoIdempotente ejecutor,
        IUnidadDeTrabajo unidadDeTrabajo,
        ISesion sesion,
        ISesionUsuarioRepositorio sesiones,
        IUsuarioAccesoRepositorio usuarios,
        ITurnoCajaRepositorio turnos,
        ISocioRepositorio socios,
        ICreditoRepositorio creditos,
        IPagoCreditoRepositorio pagos,
        IParametrosVigentes parametrosVigentes,
        Contabilizar contabilizar,
        ServicioControlLavadoEnEfectivo controlLavado,
        ITraductorErrores traductorErrores,
        TimeProvider? reloj = null,
        IExportadorReporte? exportadorReporte = null,
        ICuentaAhorroRepositorio? cuentasAhorro = null,
        ICuentaAportacionRepositorio? cuentasAportacion = null)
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
        _parametrosVigentes = parametrosVigentes;
        _contabilizar = contabilizar;
        _controlLavado = controlLavado;
        _traductorErrores = traductorErrores;
        _reloj = reloj ?? TimeProvider.System;
        _exportadorReporte = exportadorReporte;
        _cuentasAhorro = cuentasAhorro;
        _cuentasAportacion = cuentasAportacion;
    }

    /// <summary>Consulta el crédito vigente y liquida el interés de mora proyectado a la fecha operativa (pasos 1-2).</summary>
    public async Task<RespuestaAplicacion<CreditoParaCobroConsultaDto>> ConsultarCredito(
        ConsultarCreditoParaCobroConsulta consulta,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(consulta);

        var actor = ValidarSesionBasica();
        if (actor.EsFallo)
        {
            return RespuestaAplicacion.Fallo<CreditoParaCobroConsultaDto>(actor.Error.Codigo, actor.Error.Mensaje);
        }

        if ((consulta.CreditoId is null || consulta.CreditoId == Guid.Empty)
            && string.IsNullOrWhiteSpace(consulta.NumeroOperacion))
        {
            return RespuestaAplicacion.Fallo<CreditoParaCobroConsultaDto>(
                "E-CRE-CREDITO-ID",
                "Indique el identificador o el número de operación del crédito para consultar.");
        }

        try
        {
            await using var tx = await _unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            var autorizado = await AutorizarCajeroAsync(tx, actor.Valor, ct).ConfigureAwait(false);
            if (autorizado.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return RespuestaAplicacion.Fallo<CreditoParaCobroConsultaDto>(autorizado.Error.Codigo, autorizado.Error.Mensaje);
            }

            var fechaOperativa = await _usuarios.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
            if (fechaOperativa is not { } fecha)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return RespuestaAplicacion.Fallo<CreditoParaCobroConsultaDto>(
                    CodigosError.Reg013,
                    "No existe una fecha operativa abierta para consultar el crédito.");
            }

            var credito = await ResolverCreditoAsync(tx, consulta.CreditoId, consulta.NumeroOperacion, ct).ConfigureAwait(false);
            if (credito is null)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return RespuestaAplicacion.Fallo<CreditoParaCobroConsultaDto>(
                    "E-CRE-NO-ENCONTRADO",
                    "El crédito indicado no existe.");
            }

            var titular = await _pagos.ObtenerTitularCredito(tx, credito.SocioId, ct).ConfigureAwait(false);
            if (titular is null)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return RespuestaAplicacion.Fallo<CreditoParaCobroConsultaDto>(
                    "E-PER-SOCIO-NO-ENCONTRADO",
                    "El socio titular del crédito no existe.");
            }

            var codigoCanal = NormalizarCodigoCanal(consulta.CanalCodigo);
            var canal = await _pagos.ObtenerCanalPagoPorCodigo(tx, codigoCanal, ct).ConfigureAwait(false);
            if (canal is null)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return RespuestaAplicacion.Fallo<CreditoParaCobroConsultaDto>(
                    "E-CRE-CANAL-NO-ENCONTRADO",
                    $"No existe el canal de pago '{codigoCanal}'.");
            }

            var ordenConfig = await _pagos.ListarOrdenImputacion(tx, credito.ProductoId, canal.CanalId, ct).ConfigureAwait(false);
            var orden = canal.Imputar(credito.ProductoId, ordenConfig);
            var cargosExistentes = await _pagos.ListarCargosPorCredito(tx, credito.CreditoId, ct).ConfigureAwait(false);
            await tx.Deshacer(ct).ConfigureAwait(false);

            var parametrosMoraRes = await LeerParametrosMoraAsync(fecha, ct).ConfigureAwait(false);
            if (parametrosMoraRes.EsFallo)
            {
                return RespuestaAplicacion.Fallo<CreditoParaCobroConsultaDto>(
                    parametrosMoraRes.Error.Codigo,
                    parametrosMoraRes.Error.Mensaje,
                    parametrosMoraRes.Error.Tipo == TipoError.Tecnico);
            }

            var (tramosMora, baseDiasAnio) = parametrosMoraRes.Valor;
            IReadOnlyList<CargoCredito> cargosProyectados = cargosExistentes;
            if (credito.Estado == EstadoCredito.Vigente)
            {
                var cargosRes = credito.GenerarCargos(fecha, cargosExistentes, tramosMora, baseDiasAnio);
                if (cargosRes.EsFallo)
                {
                    return RespuestaAplicacion.Fallo<CreditoParaCobroConsultaDto>(cargosRes.Error.Codigo, cargosRes.Error.Mensaje);
                }

                cargosProyectados = cargosRes.Valor.CargosTotales;
            }

            var cargosPorCuota = cargosProyectados
                .GroupBy(static c => c.CuotaId)
                .ToDictionary(static g => g.Key, static g => g.ToArray());

            var cuotasDto = new List<CuotaPendienteCobroDto>(credito.Cuotas.Count);
            long interesPendienteTotal = 0;
            long moraPendienteTotal = 0;
            long capitalVencidoActual = 0;
            var diasMoraActual = 0;

            foreach (var cuota in credito.Cuotas.OrderBy(static c => c.Numero))
            {
                var cargosCuota = cargosPorCuota.TryGetValue(cuota.CuotaId, out var lista) ? lista : [];
                var moraCalculada = cargosCuota.Sum(static c => c.Valor.Centavos);
                var moraPagada = cargosCuota.Sum(static c => c.Pagado.Centavos);
                var moraPendiente = cargosCuota.Sum(static c => c.SaldoPendiente.Centavos);
                var saldoCuota = checked(cuota.CapitalPendiente.Centavos + cuota.InteresPendiente.Centavos + moraPendiente);

                interesPendienteTotal = checked(interesPendienteTotal + cuota.InteresPendiente.Centavos);
                moraPendienteTotal = checked(moraPendienteTotal + moraPendiente);

                if (cuota.Vencimiento < fecha && cuota.CapitalPendiente.Centavos > 0)
                {
                    capitalVencidoActual = checked(capitalVencidoActual + cuota.CapitalPendiente.Centavos);
                    diasMoraActual = Math.Max(diasMoraActual, fecha.DayNumber - cuota.Vencimiento.DayNumber);
                }

                cuotasDto.Add(new CuotaPendienteCobroDto(
                    cuota.CuotaId,
                    cuota.Numero,
                    cuota.Vencimiento,
                    cuota.Capital.Centavos,
                    cuota.Interes.Centavos,
                    cuota.CapitalPagado.Centavos,
                    cuota.InteresPagado.Centavos,
                    moraCalculada,
                    moraPagada,
                    moraPendiente,
                    saldoCuota,
                    cuota.EstadoComoTexto()));
            }

            var totalAPagar = checked(credito.SaldoCapital.Centavos + interesPendienteTotal + moraPendienteTotal);
            return RespuestaAplicacion.Exito(new CreditoParaCobroConsultaDto(
                credito.CreditoId,
                credito.NumeroOperacion,
                credito.SocioId,
                titular.PersonaId,
                titular.NumeroSocio,
                titular.Identificacion,
                titular.NombreTitular,
                titular.EstadoSocio,
                credito.ProductoId,
                credito.EstadoComoTexto(),
                credito.EstadoCarteraComoTexto(),
                fecha,
                Math.Max(credito.DiasMora, diasMoraActual),
                credito.SaldoCapital.Centavos,
                Math.Max(credito.CapitalVencido.Centavos, capitalVencidoActual),
                interesPendienteTotal,
                moraPendienteTotal,
                totalAPagar,
                canal.Codigo,
                [.. orden.Select(ComponenteATexto)],
                cuotasDto));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            var error = _traductorErrores.Traducir(ex);
            return RespuestaAplicacion.Fallo<CreditoParaCobroConsultaDto>(
                error.Codigo,
                error.Mensaje,
                error.Tipo == TipoError.Tecnico);
        }
    }

    /// <summary>
    /// Ejecuta el cobro total o parcial de cuotas de crédito en una sola unidad de trabajo
    /// (<c>BEGIN IMMEDIATE … COMMIT</c>) y emite el comprobante PDF tras el <c>COMMIT</c>.
    /// </summary>
    public async Task<RespuestaAplicacion<CobroCuotaCreditoDto>> CobrarCuota(
        CobrarCuotaDeCreditoComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionBasica();
        if (actor.EsFallo)
        {
            return RespuestaAplicacion.Fallo<CobroCuotaCreditoDto>(actor.Error.Codigo, actor.Error.Mensaje);
        }

        if (comando.ComandoId == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<CobroCuotaCreditoDto>(
                "E-COM-COMANDO-ID",
                "El identificador del comando es obligatorio.");
        }

        var validacionEntrada = ValidarEntradaCobro(comando);
        if (validacionEntrada.EsFallo)
        {
            return RespuestaAplicacion.Fallo<CobroCuotaCreditoDto>(
                validacionEntrada.Error.Codigo,
                validacionEntrada.Error.Mensaje);
        }

        var huellaSolicitud = CalcularHuellaSolicitud(comando);
        var estrategia = new EstrategiaCobrarCuotaDeCredito(this, comando, actor.Valor, huellaSolicitud);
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

    private static Resultado ValidarEntradaCobro(CobrarCuotaDeCreditoComando comando)
    {
        if ((comando.CreditoId is null || comando.CreditoId == Guid.Empty)
            && string.IsNullOrWhiteSpace(comando.NumeroOperacion))
        {
            return Error.Funcional(
                "E-CRE-CREDITO-ID",
                "Indique el identificador o el número de operación del crédito.");
        }

        if (comando.MontoCentavos <= 0 || comando.MontoCentavos > MontoMaximoCentavos)
        {
            return Error.Funcional(
                "E-CRE-PAGO-MONTO-INVALIDO",
                "El monto a cobrar de la cuota debe ser mayor que cero y no superar el máximo permitido.");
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
                "Se requiere una sesión de usuario autenticada para cobrar cuotas de crédito.")
            : actorId;

    private async Task<Resultado> AutorizarCajeroAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        CancellationToken ct,
        long? montoOperacionCentavos = null)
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
            || !rolesYPermisos.Permisos.Contains(PermisoCobrarCuota, StringComparer.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-PERMISO-DENEGADO",
                "Solo un cajero activo con el permiso d1.cobrar_cuota_de_credito puede cobrar cuotas de crédito.");
        }

        if (montoOperacionCentavos is > 0 && !rolesYPermisos.CumpleMontoLimite(PermisoCobrarCuota, montoOperacionCentavos.Value))
        {
            return Error.Funcional(
                "E-SEG-MONTO-LIMITE",
                "El monto de la operación supera el tope autorizado para el permiso d1.cobrar_cuota_de_credito.");
        }

        return Resultado.Exito();
    }

    private async Task<Resultado<SalidaComando<CobroCuotaCreditoDto>>> EjecutarCobroEnTransaccionAsync(
        ITransaccionUnidadDeTrabajo tx,
        CobrarCuotaDeCreditoComando comando,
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
                "No existe una fecha operativa abierta para registrar el cobro de cuota.");
        }

        var credito = await ResolverCreditoAsync(tx, comando.CreditoId, comando.NumeroOperacion, ct).ConfigureAwait(false);
        if (credito is null)
        {
            return Error.Funcional("E-CRE-NO-ENCONTRADO", "El crédito indicado no existe.");
        }

        if (credito.Estado != EstadoCredito.Vigente)
        {
            return Error.Funcional(
                "E-CRE-ESTADO-PAGO",
                "Solo un crédito en estado VIGENTE admite cobro de cuotas en ventanilla.");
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
                "Solo un socio en estado ACTIVO puede pagar cuotas de crédito en ventanilla.");
        }

        var segmentoId = await _pagos.ObtenerSegmentoProducto(tx, credito.ProductoId, ct).ConfigureAwait(false);
        if (segmentoId is not { } segId || segId == Guid.Empty)
        {
            return Error.Funcional(
                "E-CRE-PRODUCTO-NO-ENCONTRADO",
                "El producto de crédito asociado no existe.");
        }

        var codigoCanal = NormalizarCodigoCanal(comando.CanalCodigo);
        var canal = await _pagos.ObtenerCanalPagoPorCodigo(tx, codigoCanal, ct).ConfigureAwait(false);
        if (canal is null)
        {
            return Error.Funcional(
                "E-CRE-CANAL-NO-ENCONTRADO",
                $"No existe el canal de pago '{codigoCanal}'.");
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

        var pagoId = Guid.CreateVersion7();
        var tieneFuentesExplicitas = comando.Fuentes is { Count: > 0 };
        var fuentesValidadas = new List<FuentePagoCredito>();
        var cuentasAhorroPreparadas = new List<(FuentePagoCredito Fuente, CuentaAhorro Cuenta, ProductoAhorroVigenteContexto Contrato, Dinero SaldoDisponibleVista)>();
        var cuentasAportacionPreparadas = new List<(FuentePagoCredito Fuente, CuentaAportaciones Cuenta, CondicionesAportacion Condiciones)>();
        long montoEfectivoCentavos;

        if (tieneFuentesExplicitas)
        {
            var conciliacionEntrada = ConciliacionCobro.Validar(
                comando.MontoCentavos,
                comando.Fuentes!.Select(static f => f.MontoCentavos));
            if (conciliacionEntrada.EsFallo)
            {
                return conciliacionEntrada.Error;
            }

            long efectivoAcumulado = 0;
            foreach (var entrada in comando.Fuentes!)
            {
                var tipoFuenteRes = FuentePagoCredito.ParsearTipo(entrada.TipoFuente);
                if (tipoFuenteRes.EsFallo)
                {
                    return tipoFuenteRes.Error;
                }

                var fuenteRes = FuentePagoCredito.Crear(
                    Guid.CreateVersion7(),
                    pagoId,
                    tipoFuenteRes.Valor,
                    Dinero.DeCentavos(entrada.MontoCentavos),
                    entrada.CuentaAhorroId,
                    entrada.CuentaInstitucionalId,
                    entrada.Referencia);
                if (fuenteRes.EsFallo)
                {
                    return fuenteRes.Error;
                }

                var fuente = fuenteRes.Valor;
                fuentesValidadas.Add(fuente);
                if (fuente.Tipo == TipoFuentePagoCredito.Efectivo)
                {
                    efectivoAcumulado = checked(efectivoAcumulado + fuente.Valor.Centavos);
                }
                else if (fuente.Tipo == TipoFuentePagoCredito.CuentaAhorro)
                {
                    if (_cuentasAhorro is null)
                    {
                        return Error.Tecnico(
                            "E-AHO-REPOSITORIO-NO-DISPONIBLE",
                            "El servicio de cobro no dispone del repositorio de cuentas de ahorro para debitar esta fuente.");
                    }

                    var cuenta = await _cuentasAhorro.ObtenerPorId(tx, fuente.CuentaAhorroId!.Value, ct).ConfigureAwait(false);
                    if (cuenta is null)
                    {
                        return Error.Funcional("E-AHO-CUENTA-NO-EXISTE", "La cuenta de ahorro indicada para fondear el pago no existe.");
                    }

                    if (cuenta.SocioId != socio.SocioId)
                    {
                        return Error.Funcional("E-AHO-TITULAR-DISTINTO", "La cuenta de ahorro de fondeo debe pertenecer al socio titular del crédito.");
                    }

                    var contrato = await _cuentasAhorro.ObtenerProductoContratado(tx, cuenta.CuentaAhorroId, fecha, ct).ConfigureAwait(false);
                    if (contrato is null)
                    {
                        return Error.Funcional("E-AHO-SIN-CONTRATO", "La cuenta de ahorro no tiene condiciones contractuales vigentes.");
                    }

                    var (_, saldoDispVista) = await _cuentasAhorro.ObtenerDisponibilidadRetiro(tx, cuenta.CuentaAhorroId, ct).ConfigureAwait(false);
                    cuentasAhorroPreparadas.Add((fuente, cuenta, contrato, saldoDispVista));
                }
                else if (fuente.Tipo == TipoFuentePagoCredito.CertificadoAportacion)
                {
                    if (_cuentasAportacion is null)
                    {
                        return Error.Tecnico(
                            "E-APO-REPOSITORIO-NO-DISPONIBLE",
                            "El servicio de cobro no dispone del repositorio de aportaciones para aplicar certificados.");
                    }

                    var cuentaApo = await _cuentasAportacion.ObtenerPorSocioId(tx, socio.SocioId, ct).ConfigureAwait(false);
                    if (cuentaApo is null)
                    {
                        return Error.Funcional("E-APO-CUENTA-NO-EXISTE", "El socio no tiene una cuenta de aportaciones patrimoniales registrada.");
                    }

                    var condicionesApo = await _cuentasAportacion.ObtenerCondicionesPorVersion(tx, cuentaApo.VersionProductoId, ct).ConfigureAwait(false);
                    if (condicionesApo is null)
                    {
                        return Error.Funcional("E-APO-SIN-CONDICIONES", "No existen condiciones vigentes para la cuenta de aportaciones.");
                    }

                    cuentasAportacionPreparadas.Add((fuente, cuentaApo, condicionesApo));
                }
            }

            montoEfectivoCentavos = efectivoAcumulado;
        }
        else
        {
            montoEfectivoCentavos = tipo.AfectaEfectivo ? comando.MontoCentavos : 0L;
        }

        var requiereEfectivo = tieneFuentesExplicitas
            ? montoEfectivoCentavos > 0
            : tipo.AfectaEfectivo || string.Equals(canal.Codigo, CodigoCanalPorDefecto, StringComparison.OrdinalIgnoreCase);

        TurnoCaja? turno = null;
        if (requiereEfectivo)
        {
            var turnoRes = await ResolverTurnoAbiertoCajeroAsync(tx, comando.TurnoId, cajeroId, fecha, ct).ConfigureAwait(false);
            if (turnoRes.EsFallo)
            {
                return turnoRes.Error;
            }

            turno = turnoRes.Valor;
        }

        var ordenConfig = await _pagos.ListarOrdenImputacion(tx, credito.ProductoId, canal.CanalId, ct).ConfigureAwait(false);
        var ordenImputacion = canal.Imputar(credito.ProductoId, ordenConfig);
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

        var monto = Dinero.DeCentavos(comando.MontoCentavos);
        var previsRes = credito.PrevisualizarImputacion(monto, fecha, cargosTotales, ordenImputacion);
        if (previsRes.EsFallo)
        {
            return previsRes.Error;
        }

        var previs = previsRes.Valor;

        EvaluacionControlEfectivoEnTransaccion? evalPla = null;
        if (montoEfectivoCentavos > 0)
        {
            var controlEfectivoRes = await EvaluarControlEfectivoAsync(
                tx,
                comando,
                socio,
                tipo.TipoId,
                credito.NumeroOperacion,
                Dinero.DeCentavos(montoEfectivoCentavos),
                fecha,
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
            monto.Centavos,
            turnoIntencionId,
            fecha,
            cajeroId);

        var requiereDobleFirma = tipo.RequiereDobleFirma
            && (tipo.MontoDobleFirma.Centavos == 0 || monto.Centavos >= tipo.MontoDobleFirma.Centavos);

        Guid? aprobadorEfectivo = comando.AprobadoPor;
        if (requiereDobleFirma && comando.SolicitudAprobacionId is null)
        {
            if (turno is null)
            {
                return Error.Funcional(
                    "E-TES-TURNO-NO-ABIERTO",
                    "Debe mantener un turno de caja ABIERTO para solicitar aprobación de doble firma.");
            }

            var intencionId = Guid.CreateVersion7();
            var solicitudId = Guid.CreateVersion7();
            var ahoraUtc = _reloj.GetUtcNow();

            await _pagos
                .RegistrarIntencionYSolicitudAprobacion(
                    tx,
                    new IntencionFinancieraPagoCreditoEntrada(
                        intencionId,
                        Version: 1,
                        OperacionCobrarCuota,
                        credito.CreditoId,
                        canal.CanalId,
                        monto.Centavos,
                        turno.TurnoId,
                        fecha,
                        cajeroId,
                        payloadIntencionJson,
                        huellaIntencion,
                        ahoraUtc),
                    new SolicitudAprobacionPagoCreditoEntrada(
                        solicitudId,
                        OperacionCobrarCuota,
                        TablaTransaccion,
                        credito.CreditoId.ToString("D"),
                        cajeroId,
                        ahoraUtc,
                        intencionId),
                    ct)
                .ConfigureAwait(false);

            var pendienteDto = new CobroCuotaCreditoDto(
                PendienteDobleFirma: true,
                SolicitudAprobacionId: solicitudId,
                IntencionFinancieraId: intencionId,
                PagoId: null,
                TransaccionId: null,
                Comprobante: null,
                AsientoId: null,
                NumeroAsiento: null,
                CreditoId: credito.CreditoId,
                NumeroOperacion: credito.NumeroOperacion,
                SocioId: socio.SocioId,
                CanalId: canal.CanalId,
                CanalCodigo: canal.Codigo,
                TurnoId: turno.TurnoId,
                FechaContable: fecha,
                MontoPagadoCentavos: monto.Centavos,
                MoraImputadaCentavos: previs.MoraTotal.Centavos,
                InteresImputadoCentavos: previs.InteresTotal.Centavos,
                CapitalImputadoCentavos: previs.CapitalTotal.Centavos,
                SaldoCapitalAnteriorCentavos: credito.SaldoCapital.Centavos,
                SaldoCapitalResultanteCentavos: credito.SaldoCapital.Centavos,
                EstadoCreditoResultante: credito.EstadoComoTexto(),
                FormularioLicitudId: null,
                Detalles: [],
                ComprobantePdf: null,
                HuellaSolicitud: huellaSolicitud);

            return new SalidaComando<CobroCuotaCreditoDto>(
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
                credito.CreditoId,
                canal.CanalId,
                monto.Centavos,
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

        var estadoCarteraTexto = EstadoCarteraATexto(previs.EstadoCarteraAntesPago);
        var partidas = new List<PartidaAContabilizar>(3);
        if (previs.MoraTotal.Centavos > 0)
        {
            partidas.Add(new PartidaAContabilizar(
                previs.MoraTotal,
                Componente: "MORA",
                ProductoId: credito.ProductoId,
                SegmentoId: segId,
                EstadoCartera: estadoCarteraTexto,
                SocioId: socio.SocioId,
                Referencia: documentoSoporteLimpio));
        }

        if (previs.InteresTotal.Centavos > 0)
        {
            partidas.Add(new PartidaAContabilizar(
                previs.InteresTotal,
                Componente: "INTERES",
                ProductoId: credito.ProductoId,
                SegmentoId: segId,
                EstadoCartera: estadoCarteraTexto,
                SocioId: socio.SocioId,
                Referencia: documentoSoporteLimpio));
        }

        if (previs.CapitalTotal.Centavos > 0)
        {
            partidas.Add(new PartidaAContabilizar(
                previs.CapitalTotal,
                Componente: "CAPITAL",
                ProductoId: credito.ProductoId,
                SegmentoId: segId,
                EstadoCartera: estadoCarteraTexto,
                SocioId: socio.SocioId,
                Referencia: documentoSoporteLimpio));
        }

        IReadOnlyList<PartidaAContabilizar>? partidasDebe = null;
        if (tieneFuentesExplicitas)
        {
            partidasDebe = fuentesValidadas
                .Select(f => new PartidaAContabilizar(
                    f.Valor,
                    Componente: f.ComponenteContable(),
                    ProductoId: credito.ProductoId,
                    SegmentoId: segId,
                    EstadoCartera: estadoCarteraTexto,
                    SocioId: socio.SocioId,
                    Referencia: f.Referencia ?? documentoSoporteLimpio))
                .ToArray();
        }

        var solicitudContab = new SolicitudContabilizacion(
            tipo.TipoId,
            monto,
            $"Cobro de cuota crédito {credito.NumeroOperacion} al socio {socio.NumeroSocio}",
            TurnoId: turno?.TurnoId,
            SocioId: socio.SocioId,
            DocumentoSoporte: documentoSoporteLimpio,
            FechaContable: fecha,
            AprobadoPor: aprobadorEfectivo,
            SolicitudAprobacionId: comando.SolicitudAprobacionId,
            Partidas: partidas,
            PartidasDebe: partidasDebe);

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

        var aplicacionRes = credito.AplicarPago(
            pagoId,
            contab.TransaccionId,
            canal.CanalId,
            monto,
            fecha,
            cargosTotales,
            ordenImputacion);
        if (aplicacionRes.EsFallo)
        {
            return aplicacionRes.Error;
        }

        var resultadoPago = aplicacionRes.Valor;
        var pagoPersistir = resultadoPago.Pago;
        if (tieneFuentesExplicitas)
        {
            var conFuentesRes = pagoPersistir.ConFuentes(fuentesValidadas);
            if (conFuentesRes.EsFallo)
            {
                return conFuentesRes.Error;
            }

            pagoPersistir = conFuentesRes.Valor;
        }

        var movimientosAhorroADebitar = new List<(CuentaAhorro Cuenta, MovimientoAhorro Movimiento)>(cuentasAhorroPreparadas.Count);
        foreach (var (fuente, cuenta, contrato, saldoDispVista) in cuentasAhorroPreparadas)
        {
            var retiroRes = cuenta.Retirar(
                Guid.CreateVersion7(),
                contab.TransaccionId,
                contrato.Condiciones.VersionProductoId,
                fuente.Valor,
                fecha,
                saldoDispVista,
                contrato.Condiciones.SaldoMinimo,
                contrato.Condiciones.Retirable);
            if (retiroRes.EsFallo)
            {
                return retiroRes.Error;
            }

            movimientosAhorroADebitar.Add((cuenta, retiroRes.Valor));
        }

        var movimientosAportacionADebitar = new List<(CuentaAportaciones Cuenta, MovimientoAportacion Movimiento)>(cuentasAportacionPreparadas.Count);
        foreach (var (fuente, cuentaApo, condicionesApo) in cuentasAportacionPreparadas)
        {
            var aplicacionApo = cuentaApo.AplicarACredito(
                Guid.CreateVersion7(),
                contab.TransaccionId,
                condicionesApo,
                fuente.Valor,
                fecha);
            if (aplicacionApo.EsFallo)
            {
                return aplicacionApo.Error;
            }

            movimientosAportacionADebitar.Add((cuentaApo, aplicacionApo.Valor));
        }

        if (turno is not null && montoEfectivoCentavos > 0)
        {
            var turnoRegistroRes = turno.Registrar(Dinero.DeCentavos(montoEfectivoCentavos), esIngreso: true);
            if (turnoRegistroRes.EsFallo)
            {
                return turnoRegistroRes.Error;
            }
        }

        // Insertar cargos nuevos ANTES de actualizar cuotas (trg_cre_cargo_credito__sin_anatocismo) y antes del detalle de pago (FK).
        if (nuevosCargos.Count > 0)
        {
            await _pagos.InsertarCargos(tx, nuevosCargos, ct).ConfigureAwait(false);
        }

        var cargosExistentesModificados = resultadoPago.CargosModificados
            .Where(c => !nuevosCargos.Contains(c) || c.Pagado.Centavos > 0)
            .ToArray();
        if (cargosExistentesModificados.Length > 0)
        {
            await _pagos.ActualizarCargosPagados(tx, cargosExistentesModificados, ct).ConfigureAwait(false);
        }

        await _pagos.ActualizarCuotasPagadas(tx, resultadoPago.CuotasModificadas, ct).ConfigureAwait(false);
        await _pagos.ActualizarCreditoTrasPago(tx, credito, ct).ConfigureAwait(false);
        await _pagos.InsertarPagoYDetalles(tx, pagoPersistir, ct).ConfigureAwait(false);

        foreach (var (cuenta, mov) in movimientosAhorroADebitar)
        {
            await _cuentasAhorro!.RegistrarRetiro(tx, cuenta, mov, ct).ConfigureAwait(false);
        }

        foreach (var (cuentaApo, movApo) in movimientosAportacionADebitar)
        {
            await _cuentasAportacion!.RegistrarMovimientoYCertificados(tx, cuentaApo, movApo, [], ct).ConfigureAwait(false);
        }

        if (turno is not null && montoEfectivoCentavos > 0)
        {
            await _pagos.IncrementarSaldoSistemaTurno(tx, turno.TurnoId, Dinero.DeCentavos(montoEfectivoCentavos), ct).ConfigureAwait(false);
        }

        var detallesDto = pagoPersistir.Detalles
            .Select(static d => new DetallePagoCuotaDto(
                d.PagoDetalleId,
                d.CuotaId,
                d.NumeroCuota,
                d.CargoId,
                d.ComponenteComoTexto(),
                d.Valor.Centavos))
            .ToArray();

        var fuentesDto = pagoPersistir.Fuentes.Count > 0
            ? pagoPersistir.Fuentes
                .Select(static f => new FuentePagoAplicadaDto(
                    f.PagoFuenteId,
                    f.TipoComoTexto(),
                    f.Valor.Centavos,
                    f.CuentaAhorroId,
                    f.CuentaInstitucionalId,
                    f.Referencia))
                .ToArray()
            : null;

        var dto = new CobroCuotaCreditoDto(
            PendienteDobleFirma: false,
            SolicitudAprobacionId: comando.SolicitudAprobacionId,
            IntencionFinancieraId: null,
            PagoId: pagoPersistir.PagoId,
            TransaccionId: contab.TransaccionId,
            Comprobante: contab.Comprobante,
            AsientoId: contab.AsientoId,
            NumeroAsiento: contab.NumeroAsiento,
            CreditoId: credito.CreditoId,
            NumeroOperacion: credito.NumeroOperacion,
            SocioId: socio.SocioId,
            CanalId: canal.CanalId,
            CanalCodigo: canal.Codigo,
            TurnoId: turno?.TurnoId,
            FechaContable: contab.FechaContable,
            MontoPagadoCentavos: monto.Centavos,
            MoraImputadaCentavos: pagoPersistir.TotalMora.Centavos,
            InteresImputadoCentavos: pagoPersistir.TotalInteres.Centavos,
            CapitalImputadoCentavos: pagoPersistir.TotalCapital.Centavos,
            SaldoCapitalAnteriorCentavos: resultadoPago.SaldoCapitalAnterior.Centavos,
            SaldoCapitalResultanteCentavos: resultadoPago.SaldoCapitalResultante.Centavos,
            EstadoCreditoResultante: credito.EstadoComoTexto(),
            FormularioLicitudId: formularioLicitudId,
            Detalles: detallesDto,
            ComprobantePdf: null,
            HuellaSolicitud: huellaSolicitud,
            FuentesAplicadas: fuentesDto);

        return new SalidaComando<CobroCuotaCreditoDto>(
            contab.TransaccionId.ToString("D", CultureInfo.InvariantCulture),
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
        CobrarCuotaDeCreditoComando comando,
        Socio socio,
        Guid tipoTransaccionId,
        string numeroOperacion,
        Dinero monto,
        DateOnly fecha,
        Action<RechazoPlaPendiente> registrarRechazoPla,
        CancellationToken ct)
    {
        var efectivoMaxRes = await _parametrosVigentes.EfectivoMaximo(fecha, ct).ConfigureAwait(false);
        if (efectivoMaxRes.EsFallo)
        {
            return efectivoMaxRes.Error;
        }

        var umbralLicitudRes = await _parametrosVigentes.UmbralLicitud(fecha, ct).ConfigureAwait(false);
        if (umbralLicitudRes.EsFallo)
        {
            return umbralLicitudRes.Error;
        }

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
                    DescripcionOperacion: $"Cobro de cuota crédito {numeroOperacion} al socio {socio.NumeroSocio}",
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
                $"Cobro de cuota crédito {numeroOperacion} al socio {socio.NumeroSocio}: {evalPla.Mensaje}"));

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
                    $"El efectivo acumulado del mes alcanza el umbral de licitud vigente (USD {Dinero.DeCentavos(evalPla.UmbralLicitudVigenteCentavos)}). Registre el formulario de licitud de fondos antes de finalizar el cobro.");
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
        Guid cajeroId,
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
            return Error.Funcional(
                CodigosError.Tes013,
                "La solicitud de aprobación indicada no existe.");
        }

        if (!string.Equals(solicitud.Operacion, OperacionCobrarCuota, StringComparison.Ordinal))
        {
            return Error.Funcional(
                CodigoErrorIntencionDistinta,
                "La solicitud de aprobación corresponde a una operación distinta al cobro de cuota de crédito.");
        }

        if (string.Equals(solicitud.Estado, "RECHAZADA", StringComparison.Ordinal))
        {
            return Error.Funcional(
                CodigosError.Tes013,
                "La solicitud de aprobación fue rechazada por el supervisor; no se puede ejecutar el cobro.");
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
            || !string.Equals(solicitud.TipoOperacionIntencion, OperacionCobrarCuota, StringComparison.Ordinal)
            || solicitud.CreditoIdIntencion != creditoId
            || solicitud.CanalIdIntencion != canalId
            || solicitud.MontoCentavosIntencion != montoCentavos
            || solicitud.TurnoIdIntencion != turnoId
            || solicitud.FechaOperativaIntencion != fechaOperativa
            || solicitud.SolicitanteIdIntencion != cajeroId
            || !string.Equals(solicitud.HuellaIntencion, huellaIntencion, StringComparison.Ordinal))
        {
            return Error.Funcional(
                CodigoErrorIntencionDistinta,
                "Los parámetros del cobro (crédito, canal, monto, turno o fecha) no coinciden con la intención aprobada; genere una nueva solicitud de doble firma.");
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
                "Debe mantener un turno de caja ABIERTO para cobrar cuotas de crédito en efectivo (R-01).");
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
        await using var txSecuencial = await _unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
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

    private async Task<ComprobanteCobroCuotaDto?> EmitirComprobantePostCommitAsync(
        CobroCuotaCreditoDto datos,
        CancellationToken ct)
    {
        if (_exportadorReporte is null)
        {
            return null;
        }

        var tabla = new TablaReporte(
            Titulo: $"Comprobante de cobro de cuota {datos.Comprobante}",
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
                new Dictionary<string, object?> { ["Concepto"] = "Operación de crédito", ["Valor"] = datos.NumeroOperacion },
                new Dictionary<string, object?> { ["Concepto"] = "Canal de pago", ["Valor"] = datos.CanalCodigo },
                new Dictionary<string, object?> { ["Concepto"] = "Mora imputada (USD)", ["Valor"] = Dinero.DeCentavos(datos.MoraImputadaCentavos) },
                new Dictionary<string, object?> { ["Concepto"] = "Interés imputado (USD)", ["Valor"] = Dinero.DeCentavos(datos.InteresImputadoCentavos) },
                new Dictionary<string, object?> { ["Concepto"] = "Capital imputado (USD)", ["Valor"] = Dinero.DeCentavos(datos.CapitalImputadoCentavos) },
                new Dictionary<string, object?> { ["Concepto"] = "Total pagado (USD)", ["Valor"] = Dinero.DeCentavos(datos.MontoPagadoCentavos) },
                new Dictionary<string, object?> { ["Concepto"] = "Saldo capital resultante (USD)", ["Valor"] = Dinero.DeCentavos(datos.SaldoCapitalResultanteCentavos) },
                new Dictionary<string, object?> { ["Concepto"] = "Estado del crédito", ["Valor"] = datos.EstadoCreditoResultante },
            ]);

        var archivoRes = await _exportadorReporte.GenerarArchivo(tabla, FormatoSalida.Pdf, ct).ConfigureAwait(false);
        if (archivoRes.EsFallo)
        {
            return null;
        }

        var archivo = archivoRes.Valor;
        return new ComprobanteCobroCuotaDto(
            archivo.NombreArchivo,
            archivo.TipoContenido,
            archivo.Contenido,
            archivo.HuellaSha256);
    }

    private static string NormalizarCodigoCanal(string? codigoCanal) =>
        string.IsNullOrWhiteSpace(codigoCanal)
            ? CodigoCanalPorDefecto
            : codigoCanal.Trim().ToUpperInvariant();

    private static string ComponenteATexto(ComponentePago componente) => componente switch
    {
        ComponentePago.Mora => "MORA",
        ComponentePago.Interes => "INTERES",
        ComponentePago.Capital => "CAPITAL",
        _ => throw new InvalidOperationException("Componente de pago no soportado."),
    };

    private static string EstadoCarteraATexto(EstadoCarteraCredito estadoCartera) => estadoCartera switch
    {
        EstadoCarteraCredito.PorVencer => "POR_VENCER",
        EstadoCarteraCredito.NoDevenga => "NO_DEVENGA",
        EstadoCarteraCredito.Vencida => "VENCIDA",
        EstadoCarteraCredito.Castigada => "CASTIGADA",
        _ => throw new InvalidOperationException("Estado de cartera no soportado."),
    };

    private static (string PayloadJson, string HuellaSha256) ConstruirIntencionFinancieraCanon(
        Guid creditoId,
        Guid canalId,
        long montoCentavos,
        Guid turnoId,
        DateOnly fechaOperativa,
        Guid solicitanteId)
    {
        var carga = new
        {
            version = 1,
            tipoOperacion = OperacionCobrarCuota,
            creditoId = creditoId.ToString("D"),
            canalId = canalId.ToString("D"),
            montoCentavos,
            turnoId = turnoId.ToString("D"),
            fechaOperativa = fechaOperativa.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            solicitanteId = solicitanteId.ToString("D"),
        };

        var json = JsonSerializer.Serialize(carga, OpcionesJsonCanonico);
        var huella = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(json)));
        return (json, huella);
    }

    private static string CalcularHuellaSolicitud(CobrarCuotaDeCreditoComando comando)
    {
        var carga = new
        {
            comando.CreditoId,
            NumeroOperacion = string.IsNullOrWhiteSpace(comando.NumeroOperacion) ? null : comando.NumeroOperacion.Trim(),
            comando.MontoCentavos,
            comando.TurnoId,
            CanalCodigo = NormalizarCodigoCanal(comando.CanalCodigo),
            DocumentoSoporte = string.IsNullOrWhiteSpace(comando.DocumentoSoporte) ? null : comando.DocumentoSoporte.Trim(),
            comando.SolicitudAprobacionId,
            comando.AprobadoPor,
            CodigoTipoTransaccion = string.IsNullOrWhiteSpace(comando.CodigoTipoTransaccion)
                ? CodigoTipoTransaccionPorDefecto
                : comando.CodigoTipoTransaccion.Trim().ToUpperInvariant(),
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

    private sealed class EstrategiaCobrarCuotaDeCredito(
        ServicioCobrarCuotaDeCredito propietario,
        CobrarCuotaDeCreditoComando comando,
        Guid cajeroId,
        string huellaSolicitud) : IEstrategiaComandoIdempotente<CobroCuotaCreditoDto>
    {
        public RechazoPlaPendiente? RechazoPlaPendiente { get; private set; }

        public Guid ComandoId => comando.ComandoId;

        public string Operacion => OperacionCobrarCuota;

        public string EntidadTabla => TablaTransaccion;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => propietario.AutorizarCajeroAsync(tx, cajeroId, ct, comando.MontoCentavos);

        public Task<Resultado<SalidaComando<CobroCuotaCreditoDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            propietario.EjecutarCobroEnTransaccionAsync(
                transaccion,
                comando,
                cajeroId,
                huellaSolicitud,
                rechazo => RechazoPlaPendiente = rechazo,
                ct);

        public Resultado<CobroCuotaCreditoDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            ArgumentNullException.ThrowIfNull(existente);
            var previo = existente.Como<CobroCuotaCreditoDto>();
            return string.Equals(previo.HuellaSolicitud, huellaSolicitud, StringComparison.Ordinal)
                ? previo
                : Error.Funcional(
                    "E-COM-IDEMPOTENCIA-CONFLICTO",
                    "El identificador del comando ya fue utilizado con una solicitud de cobro de cuota distinta.");
        }
    }
}
