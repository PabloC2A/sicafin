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
using SICAFIN.Aplicacion.Puertos.Socios;
using SICAFIN.Dominio.Ahorro;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Contabilidad;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.PrevencionLavado;
using SICAFIN.Dominio.Socios;


namespace SICAFIN.Aplicacion.Socios;

/// <summary>Comando idempotente para capitalizar intereses devengados y registrar la liquidación de haberes.</summary>
public sealed record LiquidarHaberesComando(
    Guid ComandoId,
    Guid SocioId,
    int? PlazoDiasEstatuto = null)
{
    public bool AdmiteFirmaCompensacion { get; init; }
    public Guid? SolicitudCompensacionId { get; init; }
}

/// <summary>Proyección DTO de la liquidación de haberes calculada y persistida. Libre de tipos de <c>SICAFIN.Dominio</c>.</summary>
public sealed record LiquidacionHaberesDto(
    Guid LiquidacionId,
    Guid SocioId,
    Guid CuentaAhorroId,
    string NumeroCuenta,
    DateOnly FechaPerdidaCalidad,
    long SaldoAhorroCentavos,
    long InteresCapitalizadoCentavos,
    long HaberesBrutosCentavos,
    long RetencionGarantiaCentavos,
    long DeudaCreditosCentavos,
    long DeudaCargosCentavos,
    long DeudasCompensadasCentavos,
    long SaldoDeudaEnCobranzaCentavos,
    long ValorNetoCentavos,
    DateOnly FechaLimite,
    string Estado,
    Guid? TransaccionCapitalizacionId,
    Guid? AsientoCapitalizacionId,
    string HuellaSolicitud)
{
    /// <summary>Si existe, solo se registró la solicitud. La liquidación aún no existe.</summary>
    public Guid? SolicitudCompensacionPendienteId { get; init; }
}

/// <summary>Comando idempotente para aprobar/pagar la liquidación de haberes y cancelar la cuenta de ahorro.</summary>
public sealed record PagarLiquidacionHaberesComando(
    Guid ComandoId,
    Guid LiquidacionId,
    string MedioPago = "EFECTIVO",
    Guid? TurnoId = null,
    string? DocumentoSoporte = null,
    Guid? SolicitudAprobacionId = null,
    Guid? AprobadoPor = null,
    DatosFormularioLicitudEntrada? FormularioLicitud = null);

/// <summary>Comprobante PDF emitido tras el <c>COMMIT</c> del pago de liquidación de haberes.</summary>
public sealed record ComprobanteLiquidacionDto(
    string NombreArchivo,
    string TipoContenido,
    byte[] Contenido,
    string HuellaSha256);

/// <summary>Proyección DTO del pago de liquidación de haberes o de la solicitud pendiente de doble firma. Libre de tipos de <c>SICAFIN.Dominio</c>.</summary>
public sealed record PagoLiquidacionHaberesDto(
    bool PendienteDobleFirma,
    Guid? SolicitudAprobacionId,
    Guid? IntencionFinancieraId,
    Guid LiquidacionId,
    Guid SocioId,
    Guid CuentaAhorroId,
    string NumeroCuenta,
    string EstadoCuenta,
    string? CausalCierre,
    DateOnly? FechaPago,
    string MedioPago,
    long ValorNetoPagadoCentavos,
    Guid? TransaccionId,
    string? Comprobante,
    Guid? AsientoId,
    string? NumeroAsiento,
    Guid? FormularioLicitudId,
    ComprobanteLiquidacionDto? ComprobantePdf,
    string HuellaSolicitud);

/// <summary>
/// Caso de uso Liquidar haberes:
/// capitaliza intereses devengados hasta la fecha de liquidación, compensa ahorro contra deudas,
/// cargos y retenciones por garantía dejando el excedente de deuda en cobranza,
/// controla efectivo máximo y licitud de fondos mediante con parámetros vigentes en
/// <c>reg_parametro_normativo</c>, exige turno abierto solo para pagos en efectivo (R-01),
/// gestiona doble firma (R-03), contabiliza atómicamente con <c>Contabilizar</c>,
/// cierra la cuenta de ahorro en estado <c>CANCELADA</c> salvo orden judicial vigente y
/// emite comprobante post-commit.
/// </summary>
public sealed partial class ServicioLiquidarHaberes
{
    /// <summary>Permiso funcional requerido en <c>aud_rol_permiso</c> para liquidar haberes.</summary>
    public const string PermisoLiquidarHaberes = "d3.liquidar_haberes";

    /// <summary>Nombre estable de la operación de cálculo/liquidación en <c>aud_comando_procesado</c>.</summary>
    public const string OperacionLiquidarHaberes = "D3.LiquidarHaberes";

    /// <summary>Nombre estable de la operación de pago de liquidación en <c>aud_comando_procesado</c> y <c>aud_solicitud_aprobacion</c>.</summary>
    public const string OperacionPagarLiquidacion = "D3.PagarLiquidacionHaberes";

    /// <summary>Código del parámetro normativo opcional para el plazo de liquidación de haberes.</summary>
    public const string CodigoPlazoLiquidacion = "PLAZO_LIQUIDACION_HABERES";

    private const string RolSecretario = "SECRETARIO";
    private const string RolCajero = "CAJERO";
    private const string TablaLiquidacion = "per_liquidacion_haberes";
    private const string TablaTransaccion = "tes_transaccion";
    private const string CodigoTipoCapitalizacion = "CAPITALIZACION";
    private const string CodigoTipoRetiroEfectivo = "RET_AHO";
    private const string CodigoTipoTransferencia = "TRANSF_AHO";
    private const string CodigoTipoOrdenPago = "ORDEN_PAGO";
    private const string ComponenteInteres = "INTERES";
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
    private readonly ISocioRepositorio _socios;
    private readonly ICuentaAhorroRepositorio _cuentas;
    private readonly ILiquidacionHaberesRepositorio _liquidaciones;
    private readonly ITurnoCajaRepositorio _turnos;
    private readonly IParametrosVigentes _parametrosVigentes;
    private readonly Contabilizar _contabilizar;
    private readonly ServicioControlLavadoEnEfectivo _controlLavado;
    private readonly TimeProvider _reloj;
    private readonly IExportadorReporte? _exportadorReporte;
    private readonly ICuentaAportacionRepositorio? _aportaciones;

    /// <summary>Inicializa el servicio transaccional de liquidación de haberes.</summary>
    public ServicioLiquidarHaberes(
        EjecutorComandoIdempotente ejecutor,
        IUnidadDeTrabajo unidadDeTrabajo,
        ISesion sesion,
        ISesionUsuarioRepositorio sesiones,
        IUsuarioAccesoRepositorio usuarios,
        ISocioRepositorio socios,
        ICuentaAhorroRepositorio cuentas,
        ILiquidacionHaberesRepositorio liquidaciones,
        ITurnoCajaRepositorio turnos,
        IParametrosVigentes parametrosVigentes,
        Contabilizar contabilizar,
        ServicioControlLavadoEnEfectivo controlLavado,
        TimeProvider? reloj = null,
        IExportadorReporte? exportadorReporte = null,
        ICuentaAportacionRepositorio? aportaciones = null)
    {
        ArgumentNullException.ThrowIfNull(ejecutor);
        ArgumentNullException.ThrowIfNull(unidadDeTrabajo);
        ArgumentNullException.ThrowIfNull(sesion);
        ArgumentNullException.ThrowIfNull(sesiones);
        ArgumentNullException.ThrowIfNull(usuarios);
        ArgumentNullException.ThrowIfNull(socios);
        ArgumentNullException.ThrowIfNull(cuentas);
        ArgumentNullException.ThrowIfNull(liquidaciones);
        ArgumentNullException.ThrowIfNull(turnos);
        ArgumentNullException.ThrowIfNull(parametrosVigentes);
        ArgumentNullException.ThrowIfNull(contabilizar);
        ArgumentNullException.ThrowIfNull(controlLavado);

        _ejecutor = ejecutor;
        _unidadDeTrabajo = unidadDeTrabajo;
        _sesion = sesion;
        _sesiones = sesiones;
        _usuarios = usuarios;
        _socios = socios;
        _cuentas = cuentas;
        _liquidaciones = liquidaciones;
        _turnos = turnos;
        _parametrosVigentes = parametrosVigentes;
        _contabilizar = contabilizar;
        _controlLavado = controlLavado;
        _reloj = reloj ?? TimeProvider.System;
        _exportadorReporte = exportadorReporte;
        _aportaciones = aportaciones;
    }

    /// <summary>Calcula, capitaliza intereses y registra la liquidación de haberes devolviendo <see cref="RespuestaAplicacion{T}"/>.</summary>
    public async Task<RespuestaAplicacion<LiquidacionHaberesDto>> LiquidarParaServicio(
        LiquidarHaberesComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionBasica();
        if (actor.EsFallo)
        {
            return RespuestaAplicacion.Fallo<LiquidacionHaberesDto>(
                actor.Error.Codigo,
                actor.Error.Mensaje,
                actor.Error.Tipo == TipoError.Tecnico);
        }

        if (comando.ComandoId == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<LiquidacionHaberesDto>(
                "E-COM-COMANDO-ID",
                "El identificador del comando es obligatorio.");
        }

        if (comando.SocioId == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<LiquidacionHaberesDto>(
                "E-PER-SOCIO-REQUERIDO",
                "El identificador del socio es obligatorio.");
        }

        if (comando.SolicitudCompensacionId == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<LiquidacionHaberesDto>(CodigosError.Tes013, "La solicitud de firma no es válida.");
        }

        var huella = CalcularHuellaLiquidar(comando);
        var estrategia = new EstrategiaLiquidarHaberes(this, comando, actor.Valor, huella);
        return await _ejecutor.EjecutarParaServicio(estrategia, ct).ConfigureAwait(false);
    }

    /// <summary>Calcula, capitaliza intereses y registra la liquidación de haberes devolviendo <see cref="Resultado{T}"/> (<c>ServicioLiquidarHaberes.liquidar</c>).</summary>
    public async Task<Resultado<LiquidacionHaberesDto>> Liquidar(
        LiquidarHaberesComando comando,
        CancellationToken ct = default)
    {
        var respuesta = await LiquidarParaServicio(comando, ct).ConfigureAwait(false);
        return ConvertirAResultado(respuesta);
    }

    /// <summary>Ejecuta el pago de la liquidación de haberes y cierra la cuenta de ahorro devolviendo <see cref="RespuestaAplicacion{T}"/>.</summary>
    public async Task<RespuestaAplicacion<PagoLiquidacionHaberesDto>> PagarLiquidacionParaServicio(
        PagarLiquidacionHaberesComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionBasica();
        if (actor.EsFallo)
        {
            return RespuestaAplicacion.Fallo<PagoLiquidacionHaberesDto>(
                actor.Error.Codigo,
                actor.Error.Mensaje,
                actor.Error.Tipo == TipoError.Tecnico);
        }

        if (comando.ComandoId == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<PagoLiquidacionHaberesDto>(
                "E-COM-COMANDO-ID",
                "El identificador del comando es obligatorio.");
        }

        if (comando.LiquidacionId == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<PagoLiquidacionHaberesDto>(
                "E-PER-LIQ-ID",
                "El identificador de la liquidación de haberes es obligatorio.");
        }

        if (comando.TurnoId == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<PagoLiquidacionHaberesDto>(
                "E-TES-TURNO-ID-INVALIDO",
                "El identificador del turno de caja no es válido.");
        }

        if (comando.SolicitudAprobacionId == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<PagoLiquidacionHaberesDto>(
                CodigosError.Tes013,
                "El identificador de la solicitud de aprobación no es válido.");
        }

        if (comando.AprobadoPor == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<PagoLiquidacionHaberesDto>(
                CodigosError.Tes013,
                "El identificador del aprobador no es válido.");
        }

        var medioNormalizado = NormalizarMedioPago(comando.MedioPago);
        if (medioNormalizado.EsFallo)
        {
            return RespuestaAplicacion.Fallo<PagoLiquidacionHaberesDto>(
                medioNormalizado.Error.Codigo,
                medioNormalizado.Error.Mensaje);
        }

        var huella = CalcularHuellaPagar(comando, medioNormalizado.Valor);
        var estrategia = new EstrategiaPagarLiquidacion(this, comando, medioNormalizado.Valor, actor.Valor, huella);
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

    /// <summary>Ejecuta el pago de la liquidación de haberes devolviendo <see cref="Resultado{T}"/> (<c>ServicioLiquidarHaberes.pagarLiquidacion</c>).</summary>
    public async Task<Resultado<PagoLiquidacionHaberesDto>> PagarLiquidacion(
        PagarLiquidacionHaberesComando comando,
        CancellationToken ct = default)
    {
        var respuesta = await PagarLiquidacionParaServicio(comando, ct).ConfigureAwait(false);
        return ConvertirAResultado(respuesta);
    }

    private Resultado<Guid> ValidarSesionBasica() =>
        !_sesion.Autenticada || _sesion.EsSistema || _sesion.UsuarioId is not { Version: 7 } actorId || _sesion.SesionId is not { Version: 7 }
            ? Error.Funcional(
                "E-SEG-SESION",
                "Se requiere una sesión de usuario autenticada para liquidar haberes.")
            : actorId;

    private async Task<Resultado> AutorizarActorEnTransaccionAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        bool permitirCajero,
        CancellationToken ct)
    {
        var usuario = await _usuarios.ObtenerPorId(tx, actorId, ct).ConfigureAwait(false);
        if (usuario is null || usuario.Estado != EstadoUsuario.Activo)
        {
            return Error.Funcional(
                "E-SEG-SESION",
                "El usuario de la sesión no se encuentra activo para liquidar haberes.");
        }

        var rolesYPermisos = await _sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        var rolValido = rolesYPermisos.Roles.Contains(RolSecretario, StringComparer.Ordinal)
            || (permitirCajero && rolesYPermisos.Roles.Contains(RolCajero, StringComparer.Ordinal));

        if (!rolValido || !rolesYPermisos.Permisos.Contains(PermisoLiquidarHaberes, StringComparer.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-PERMISO-DENEGADO",
                "Se requiere un Secretario o Cajero autorizado con el permiso d3.liquidar_haberes.");
        }

        return Resultado.Exito();
    }

    private async Task<Resultado<SalidaComando<LiquidacionHaberesDto>>> EjecutarLiquidacionEnTransaccionAsync(
        ITransaccionUnidadDeTrabajo tx,
        LiquidarHaberesComando comando,
        string huellaSolicitud,
        Guid actorId,
        CancellationToken ct)
    {
        var fechaOperativa = await _socios.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
        if (fechaOperativa is not { } fecha)
        {
            return Error.Funcional(
                CodigosError.Reg013,
                "No existe una fecha operativa abierta para liquidar haberes.");
        }

        var socio = await _socios.ObtenerPorId(tx, comando.SocioId, ct).ConfigureAwait(false);
        if (socio is null)
        {
            return Error.Funcional(
                "E-PER-SOCIO-NO-ENCONTRADO",
                "El socio indicado no existe en el registro institucional.");
        }

        if (socio.Estado == EstadoSocio.Activo)
        {
            return Error.Funcional(
                "E-PER-SOCIO-ACTIVO-NO-LIQUIDABLE",
                "Solo se pueden liquidar haberes de un socio previamente dado de baja.");
        }

        var existente = await _liquidaciones.ObtenerPorSocioId(tx, socio.SocioId, ct).ConfigureAwait(false);
        if (existente is not null)
        {
            return Error.Funcional(
                "E-PER-LIQ-DUPLICADA",
                "El socio ya cuenta con una liquidación de haberes registrada.");
        }

        if (_aportaciones is not null)
        {
            var cuentaAportaciones = await _aportaciones.ObtenerPorSocioId(tx, socio.SocioId, ct).ConfigureAwait(false);
            if (cuentaAportaciones is not null
                && (cuentaAportaciones.CapitalAportado.Centavos > 0 || cuentaAportaciones.CertificadosEmitidos > 0))
            {
                return Error.Funcional(
                    "E-APO-LIQUIDACION-PENDIENTE",
                    "El socio mantiene capital o certificados de aportaciones patrimoniales sin liquidar; liquide la cuenta de aportaciones antes de cerrar haberes.");
            }
        }

        var cuenta = await _cuentas.ObtenerPorSocioId(tx, socio.SocioId, ct).ConfigureAwait(false);
        if (cuenta is null)
        {
            return Error.Funcional(
                "E-AHO-CUENTA-NO-ENCONTRADA",
                "El socio dado de baja no posee una cuenta de ahorro para liquidar.");
        }

        if (cuenta.Estado == EstadoCuentaAhorro.Cancelada)
        {
            return Error.Funcional(
                CodigosError.Aho007,
                "La cuenta de ahorro del socio ya se encuentra CANCELADA.");
        }

        var contexto = await _liquidaciones
            .ObtenerContextoLiquidacion(tx, socio.SocioId, cuenta.CuentaAhorroId, fecha, ct)
            .ConfigureAwait(false);

        if (cuenta.Estado == EstadoCuentaAhorro.Bloqueada || contexto.TieneBloqueoJudicialVigente)
        {
            return Error.Funcional(
                "E-AHO-CUENTA-BLOQUEADA-JUDICIAL",
                "Una cuenta BLOQUEADA por orden judicial no se cancela ni liquida hasta que se levante la orden.");
        }

        var disponibilidad = ValidarFondosParaCierre(cuenta, contexto);
        if (disponibilidad.EsFallo)
        {
            return disponibilidad.Error;
        }

        var saldoAhorroPrevio = cuenta.SaldoContable;
        var interesPendiente = contexto.InteresDevengadoPendiente;
        var plazo = await ResolverPlazoDiasAsync(comando.PlazoDiasEstatuto, socio.FechaSalida ?? fecha, ct).ConfigureAwait(false);
        if (plazo.EsFallo)
        {
            return plazo.Error;
        }

        var desgloseRes = LiquidacionHaberes.CalcularDesglose(
            saldoAhorroPrevio,
            interesPendiente,
            contexto.DeudaCreditos,
            contexto.DeudaCargosSocio,
            contexto.RetencionGarantiaVigente);
        if (desgloseRes.EsFallo)
        {
            return desgloseRes.Error;
        }

        var liqRes = socio.LiquidarHaberes(
            Guid.CreateVersion7(),
            fecha,
            saldoAhorroPrevio,
            interesPendiente,
            contexto.DeudaCreditos,
            contexto.DeudaCargosSocio,
            contexto.RetencionGarantiaVigente,
            plazo.Valor);
        if (liqRes.EsFallo)
        {
            return liqRes.Error;
        }

        var liquidacion = liqRes.Valor;
        var desglose = desgloseRes.Valor;

        if (desglose.DeudasCompensadas > desglose.DeudaCargos)
        {
            return Error.Funcional("E-PER-LIQ-CREDITO", "Regularice el crédito antes de liquidar. No se puede descontar capital sin imputar el pago a sus cuotas.");
        }

        var dto = new LiquidacionHaberesDto(
            LiquidacionId: liquidacion.LiquidacionId,
            SocioId: socio.SocioId,
            CuentaAhorroId: cuenta.CuentaAhorroId,
            NumeroCuenta: cuenta.NumeroCuenta,
            FechaPerdidaCalidad: liquidacion.FechaPerdidaCalidad,
            SaldoAhorroCentavos: desglose.SaldoAhorro.Centavos,
            InteresCapitalizadoCentavos: desglose.InteresPendiente.Centavos,
            HaberesBrutosCentavos: desglose.HaberesBrutos.Centavos,
            RetencionGarantiaCentavos: desglose.RetencionGarantia.Centavos,
            DeudaCreditosCentavos: desglose.DeudaCreditos.Centavos,
            DeudaCargosCentavos: desglose.DeudaCargos.Centavos,
            DeudasCompensadasCentavos: desglose.DeudasCompensadas.Centavos,
            SaldoDeudaEnCobranzaCentavos: desglose.SaldoDeudaEnCobranza.Centavos,
            ValorNetoCentavos: desglose.ValorNeto.Centavos,
            FechaLimite: liquidacion.FechaLimite,
            Estado: liquidacion.Estado == EstadoLiquidacionHaberes.Pagada ? "PAGADA" : "PENDIENTE",
            TransaccionCapitalizacionId: null,
            AsientoCapitalizacionId: null,
            HuellaSolicitud: huellaSolicitud);

        PlanCompensacion? plan = null;
        if (desglose.DeudasCompensadas.EsPositivo)
        {
            var preparacion = await PrepararCompensacion(tx, comando, cuenta, contexto, liquidacion, fecha, actorId, ct)
                .ConfigureAwait(false);
            if (preparacion.EsFallo)
            {
                return preparacion.Error;
            }

            plan = preparacion.Valor;
            if (plan.SolicitudPendienteId is { } pendiente)
            {
                // Solo la intención y la solicitud quedan confirmadas, sin movimientos financieros.
                return new SalidaComando<LiquidacionHaberesDto>(pendiente.ToString("D"), dto with
                {
                    LiquidacionId = Guid.Empty,
                    Estado = "PENDIENTE_FIRMA",
                    InteresCapitalizadoCentavos = 0,
                    SolicitudCompensacionPendienteId = pendiente,
                });
            }
        }
        else if (comando.SolicitudCompensacionId.HasValue)
        {
            return Error.Funcional(CodigoErrorIntencionDistinta, "La liquidación ya no requiere compensar cargos.");
        }

        Guid? transaccionCapId = null;
        Guid? asientoCapId = null;

        // (UR-27, RF-08): capitalizar intereses devengados hasta la fecha de liquidación antes de liquidar.
        if (interesPendiente.Centavos > 0)
        {
            var productoCtx = await _cuentas.ObtenerProductoContratado(tx, cuenta.CuentaAhorroId, fecha, ct).ConfigureAwait(false);
            if (productoCtx is null)
            {
                return Error.Funcional(
                    "E-AHO-PRODUCTO-NO-VIGENTE",
                    "No existe un producto de ahorro vigente para capitalizar los intereses devengados.");
            }

            var tipoCapId = await _liquidaciones
                .ObtenerTipoTransaccionIdPorCodigo(tx, CodigoTipoCapitalizacion, ct)
                .ConfigureAwait(false);
            if (tipoCapId is null)
            {
                return Error.Tecnico(
                    "E-TES-TIPO-NO-CONFIGURADO",
                    "No existe el tipo de transacción CAPITALIZACION configurado en tes_tipo_transaccion.");
            }

            var solicitudCap = new SolicitudContabilizacion(
                tipoCapId.Value,
                interesPendiente,
                $"Capitalización de intereses por liquidación de haberes {cuenta.NumeroCuenta}",
                TurnoId: null,
                SocioId: socio.SocioId,
                DocumentoSoporte: $"LIQ-CAP-{socio.NumeroSocio}",
                FechaContable: fecha,
                Partidas:
                [
                    new PartidaAContabilizar(
                        interesPendiente,
                        Componente: ComponenteInteres,
                        ProductoId: productoCtx.Producto.ProductoId,
                        SocioId: socio.SocioId,
                        Referencia: cuenta.NumeroCuenta),
                ]);

            var contabCap = await _contabilizar.EjecutarEnTransaccion(tx, solicitudCap, ct).ConfigureAwait(false);
            if (contabCap.EsFallo)
            {
                return contabCap.Error;
            }

            transaccionCapId = contabCap.Valor.TransaccionId;
            asientoCapId = contabCap.Valor.AsientoId;

        var versionProductoId = productoCtx.Condiciones.VersionProductoId;
            var movCapRes = cuenta.CapitalizarInteres(
                Guid.CreateVersion7(),
                contabCap.Valor.TransaccionId,
                versionProductoId,
                interesPendiente,
                fecha);
            if (movCapRes.EsFallo)
            {
                return movCapRes.Error;
            }

            var periodoCap = fecha.ToString("yyyy-MM", CultureInfo.InvariantCulture);
            await _liquidaciones.RegistrarCapitalizacion(
                tx,
                cuenta,
                movCapRes.Valor,
                Guid.CreateVersion7(),
                periodoCap,
                contexto.DevengosPendientesIds,
                ct).ConfigureAwait(false);
        }

        await _liquidaciones.Insertar(tx, liquidacion, ct).ConfigureAwait(false);

        if (plan is not null)
        {
            var compensacion = await CompensarCargosAsync(tx, cuenta, contexto, liquidacion, plan, fecha, ct).ConfigureAwait(false);
            if (compensacion.EsFallo)
            {
                return compensacion.Error;
            }
        }

        return new SalidaComando<LiquidacionHaberesDto>(
            liquidacion.LiquidacionId.ToString("D", CultureInfo.InvariantCulture),
            dto with { TransaccionCapitalizacionId = transaccionCapId, AsientoCapitalizacionId = asientoCapId });
    }

    private async Task<Resultado<SalidaComando<PagoLiquidacionHaberesDto>>> EjecutarPagoEnTransaccionAsync(
        ITransaccionUnidadDeTrabajo tx,
        PagarLiquidacionHaberesComando comando,
        string medioPago,
        Guid actorId,
        string huellaSolicitud,
        Action<RechazoPlaPendiente> registrarRechazoPla,
        CancellationToken ct)
    {
        var fechaOperativa = await _socios.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
        if (fechaOperativa is not { } fecha)
        {
            return Error.Funcional(
                CodigosError.Reg013,
                "No existe una fecha operativa abierta para pagar la liquidación de haberes.");
        }

        var liquidacion = await _liquidaciones.ObtenerPorId(tx, comando.LiquidacionId, ct).ConfigureAwait(false);
        if (liquidacion is null)
        {
            return Error.Funcional(
                "E-PER-LIQ-NO-ENCONTRADA",
                "La liquidación de haberes indicada no existe.");
        }

        if (liquidacion.Estado == EstadoLiquidacionHaberes.Pagada)
        {
            return Error.Funcional(
                "E-PER-LIQ-YA-PAGADA",
                "La liquidación de haberes ya fue pagada y cerrada.");
        }

        var socio = await _socios.ObtenerPorId(tx, liquidacion.SocioId, ct).ConfigureAwait(false);
        if (socio is null)
        {
            return Error.Funcional(
                "E-PER-SOCIO-NO-ENCONTRADO",
                "El socio asociado a la liquidación no existe.");
        }

        var cuenta = await _cuentas.ObtenerPorSocioId(tx, socio.SocioId, ct).ConfigureAwait(false);
        if (cuenta is null)
        {
            return Error.Funcional(
                "E-AHO-CUENTA-NO-ENCONTRADA",
                "La cuenta de ahorro del socio no existe.");
        }

        var contexto = await _liquidaciones
            .ObtenerContextoLiquidacion(tx, socio.SocioId, cuenta.CuentaAhorroId, fecha, ct)
            .ConfigureAwait(false);

        if (cuenta.Estado == EstadoCuentaAhorro.Bloqueada || contexto.TieneBloqueoJudicialVigente)
        {
            return Error.Funcional(
                "E-AHO-CUENTA-BLOQUEADA-JUDICIAL",
                "Una cuenta BLOQUEADA por orden judicial no se cancela hasta que se levante la orden.");
        }

        var disponibilidad = ValidarFondosParaCierre(cuenta, contexto);
        if (disponibilidad.EsFallo)
        {
            return disponibilidad.Error;
        }

        var causalCierre = ResolverCausalCierre(socio);

        if (cuenta.SaldoContable != liquidacion.ValorNeto)
        {
            return Error.Funcional("E-PER-LIQ-SALDO", "El saldo de la cuenta ya no coincide con el neto de la liquidación. Revise sus movimientos.");
        }

        // La compensación ya se registró con su propia transacción y asiento al liquidar.
        if (liquidacion.ValorNeto.EsCero)
        {
            var cierreRes = cuenta.Cerrar(fecha, causalCierre, contexto.TieneBloqueoJudicialVigente);
            if (cierreRes.EsFallo)
            {
                return cierreRes.Error;
            }

            var pagoCeroRes = liquidacion.Pagar(fecha, transaccionId: null);
            if (pagoCeroRes.EsFallo)
            {
                return pagoCeroRes.Error;
            }

            await _liquidaciones.RegistrarDebitoYCierreCuenta(tx, cuenta, movimientoDebito: null, ct).ConfigureAwait(false);
            await _liquidaciones.RegistrarPago(tx, liquidacion, ct).ConfigureAwait(false);

            var dtoCero = new PagoLiquidacionHaberesDto(
                PendienteDobleFirma: false,
                SolicitudAprobacionId: null,
                IntencionFinancieraId: null,
                LiquidacionId: liquidacion.LiquidacionId,
                SocioId: socio.SocioId,
                CuentaAhorroId: cuenta.CuentaAhorroId,
                NumeroCuenta: cuenta.NumeroCuenta,
                EstadoCuenta: cuenta.EstadoComoTexto(),
                CausalCierre: cuenta.CausalCierre,
                FechaPago: liquidacion.FechaPago,
                MedioPago: medioPago,
                ValorNetoPagadoCentavos: 0L,
                TransaccionId: null,
                Comprobante: null,
                AsientoId: null,
                NumeroAsiento: null,
                FormularioLicitudId: null,
                ComprobantePdf: null,
                HuellaSolicitud: huellaSolicitud);

            return new SalidaComando<PagoLiquidacionHaberesDto>(
                liquidacion.LiquidacionId.ToString("D", CultureInfo.InvariantCulture),
                dtoCero);
        }

        var esEfectivo = string.Equals(medioPago, "EFECTIVO", StringComparison.Ordinal);
        var codigoTipoTx = medioPago switch
        {
            "EFECTIVO" => CodigoTipoRetiroEfectivo,
            "TRANSFERENCIA" => CodigoTipoTransferencia,
            "ORDEN_PAGO" => CodigoTipoOrdenPago,
            _ => CodigoTipoRetiroEfectivo,
        };

        // (R-01): efectivo exige turno ABIERTO del cajero; sin efectivo no exige turno.
        TurnoCaja? turno = null;
        if (esEfectivo)
        {
            var turnoRes = await ResolverTurnoAbiertoCajeroAsync(tx, comando.TurnoId, actorId, fecha, ct)
                .ConfigureAwait(false);
            if (turnoRes.EsFallo)
            {
                return turnoRes.Error;
            }

            turno = turnoRes.Valor;
        }

        var tipoTxId = await _liquidaciones.ObtenerTipoTransaccionIdPorCodigo(tx, codigoTipoTx, ct).ConfigureAwait(false);
        if (tipoTxId is null)
        {
            return Error.Tecnico(
                "E-TES-TIPO-NO-CONFIGURADO",
                $"No existe el tipo de transacción {codigoTipoTx} configurado en tes_tipo_transaccion.");
        }

        var productoCtx = await _cuentas.ObtenerProductoContratado(tx, cuenta.CuentaAhorroId, fecha, ct).ConfigureAwait(false);
        if (productoCtx is null)
        {
            return Error.Funcional(
                "E-AHO-PRODUCTO-NO-VIGENTE",
                "No existe un producto de ahorro a la vista activo vigente para ejecutar el pago de liquidación.");
        }

        var montoNeto = liquidacion.ValorNeto;
        EvaluacionControlEfectivoEnTransaccion? evalPla = null;

        // control de efectivo máximo y licitud leyendo parámetros vigentes de reg_parametro_normativo.
        if (esEfectivo)
        {
            var evalPlaRes = await _controlLavado
                .EvaluarEnTransaccion(
                    tx,
                    new EvaluarControlEfectivoComando(
                        ComandoId: null,
                        SocioId: socio.SocioId,
                        PersonaId: socio.PersonaId,
                        TipoTransaccionId: tipoTxId.Value,
                        CodigoTipoTransaccion: null,
                        MontoCentavos: montoNeto.Centavos,
                        DescripcionOperacion: $"Liquidación de haberes cuenta {cuenta.NumeroCuenta}",
                        CuentaAhorroId: cuenta.CuentaAhorroId,
                        EvaluarTopeResu: false),
                    ct)
                .ConfigureAwait(false);
            if (evalPlaRes.EsFallo)
            {
                return evalPlaRes.Error;
            }

            evalPla = evalPlaRes.Valor;
            if (!evalPla.Permitida)
            {
                registrarRechazoPla(new RechazoPlaPendiente(
                    socio.SocioId,
                    evalPla.PersonaId,
                    evalPla.FechaOperativa,
                    montoNeto,
                    evalPla.CodigoSenalPla ?? MotorPla.CodigoSenalRechazoEfectivoMaximo,
                    $"Liquidación de haberes cuenta {cuenta.NumeroCuenta}: {evalPla.Mensaje}"));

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
                        $"El efectivo acumulado del mes alcanza el umbral de licitud vigente (USD {Dinero.DeCentavos(evalPla.UmbralLicitudVigenteCentavos)}). Registre el formulario de licitud de fondos antes de pagar en efectivo.");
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

        var versionProductoId = productoCtx.Condiciones.VersionProductoId;

        // (R-03): doble firma desde el monto configurado en tes_tipo_transaccion.
        var reglaDobleFirma = await _cuentas
            .ObtenerReglaDobleFirmaTipoTransaccion(tx, tipoTxId.Value, ct)
            .ConfigureAwait(false);
        var requiereDobleFirma = reglaDobleFirma is { RequiereDobleFirma: true } regla
            && (regla.MontoDobleFirma.Centavos == 0 || montoNeto.Centavos >= regla.MontoDobleFirma.Centavos);

        Guid? aprobadorEfectivo = comando.AprobadoPor;
        if (requiereDobleFirma && comando.SolicitudAprobacionId is null)
        {
            if (turno is null)
            {
                return Error.Funcional(
                    CodigosError.Tes013,
                    "La operación exige doble firma mediante una solicitud de aprobación aprobada por un supervisor (R-03).");
            }

            var (payloadIntencionJson, huellaIntencion) = ConstruirIntencionFinancieraCanon(
                cuenta.CuentaAhorroId,
                versionProductoId,
                montoNeto.Centavos,
                turno.TurnoId,
                fecha,
                actorId);

            var intencionId = Guid.CreateVersion7();
            var solicitudId = Guid.CreateVersion7();
            var ahoraUtc = _reloj.GetUtcNow();

            await _cuentas.RegistrarIntencionYSolicitudAprobacion(
                tx,
                new IntencionFinancieraRetiroEntrada(
                    intencionId,
                    Version: 1,
                    OperacionPagarLiquidacion,
                    cuenta.CuentaAhorroId,
                    versionProductoId,
                    montoNeto.Centavos,
                    turno.TurnoId,
                    fecha,
                    actorId,
                    payloadIntencionJson,
                    huellaIntencion,
                    ahoraUtc),
                new SolicitudAprobacionRetiroEntrada(
                    solicitudId,
                    OperacionPagarLiquidacion,
                    TablaTransaccion,
                    liquidacion.LiquidacionId.ToString("D", CultureInfo.InvariantCulture),
                    actorId,
                    ahoraUtc,
                    intencionId),
                ct).ConfigureAwait(false);

            var pendienteDto = new PagoLiquidacionHaberesDto(
                PendienteDobleFirma: true,
                SolicitudAprobacionId: solicitudId,
                IntencionFinancieraId: intencionId,
                LiquidacionId: liquidacion.LiquidacionId,
                SocioId: socio.SocioId,
                CuentaAhorroId: cuenta.CuentaAhorroId,
                NumeroCuenta: cuenta.NumeroCuenta,
                EstadoCuenta: cuenta.EstadoComoTexto(),
                CausalCierre: null,
                FechaPago: null,
                MedioPago: medioPago,
                ValorNetoPagadoCentavos: montoNeto.Centavos,
                TransaccionId: null,
                Comprobante: null,
                AsientoId: null,
                NumeroAsiento: null,
                FormularioLicitudId: null,
                ComprobantePdf: null,
                HuellaSolicitud: huellaSolicitud);

            return new SalidaComando<PagoLiquidacionHaberesDto>(
                solicitudId.ToString("D", CultureInfo.InvariantCulture),
                pendienteDto);
        }

        if (comando.SolicitudAprobacionId is { } solicitudAprobacionId)
        {
            var validacionSol = await ValidarSolicitudAprobacionAsync(
                tx,
                solicitudAprobacionId,
                actorId,
                comando.AprobadoPor,
                cuenta.CuentaAhorroId,
                versionProductoId,
                montoNeto.Centavos,
                turno?.TurnoId,
                fecha,
                ct).ConfigureAwait(false);
            if (validacionSol.EsFallo)
            {
                return validacionSol.Error;
            }

            aprobadorEfectivo = validacionSol.Valor;
        }

        var documentoSoporte = string.IsNullOrWhiteSpace(comando.DocumentoSoporte)
            ? $"LIQ-{socio.NumeroSocio}"
            : comando.DocumentoSoporte.Trim();

        // contabilización atómica en la misma unidad de trabajo.
        var solicitudContab = new SolicitudContabilizacion(
            tipoTxId.Value,
            montoNeto,
            $"Liquidación de haberes socio {socio.NumeroSocio} cuenta {cuenta.NumeroCuenta}",
            TurnoId: turno?.TurnoId,
            SocioId: socio.SocioId,
            DocumentoSoporte: documentoSoporte,
            FechaContable: fecha,
            AprobadoPor: aprobadorEfectivo,
            SolicitudAprobacionId: comando.SolicitudAprobacionId);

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

        var debitoRes = cuenta.DebitarPorLiquidacion(
            Guid.CreateVersion7(),
            contab.TransaccionId,
            versionProductoId,
            montoNeto,
            fecha);
        if (debitoRes.EsFallo)
        {
            return debitoRes.Error;
        }

        var cierreCuentaRes = cuenta.Cerrar(fecha, causalCierre, contexto.TieneBloqueoJudicialVigente);
        if (cierreCuentaRes.EsFallo)
        {
            return cierreCuentaRes.Error;
        }

        var pagoRes = liquidacion.Pagar(fecha, contab.TransaccionId);
        if (pagoRes.EsFallo)
        {
            return pagoRes.Error;
        }

        if (turno is not null)
        {
            var turnoReg = turno.Registrar(montoNeto, esIngreso: false);
            if (turnoReg.EsFallo)
            {
                return turnoReg.Error;
            }

            await _cuentas.DecrementarSaldoSistemaTurno(tx, turno.TurnoId, montoNeto, ct).ConfigureAwait(false);
        }

        await _liquidaciones.RegistrarDebitoYCierreCuenta(tx, cuenta, debitoRes.Valor, ct).ConfigureAwait(false);
        await _liquidaciones.RegistrarPago(tx, liquidacion, ct).ConfigureAwait(false);

        var dto = new PagoLiquidacionHaberesDto(
            PendienteDobleFirma: false,
            SolicitudAprobacionId: comando.SolicitudAprobacionId,
            IntencionFinancieraId: null,
            LiquidacionId: liquidacion.LiquidacionId,
            SocioId: socio.SocioId,
            CuentaAhorroId: cuenta.CuentaAhorroId,
            NumeroCuenta: cuenta.NumeroCuenta,
            EstadoCuenta: cuenta.EstadoComoTexto(),
            CausalCierre: cuenta.CausalCierre,
            FechaPago: liquidacion.FechaPago,
            MedioPago: medioPago,
            ValorNetoPagadoCentavos: montoNeto.Centavos,
            TransaccionId: contab.TransaccionId,
            Comprobante: contab.Comprobante,
            AsientoId: contab.AsientoId,
            NumeroAsiento: contab.NumeroAsiento,
            FormularioLicitudId: formularioLicitudId,
            ComprobantePdf: null,
            HuellaSolicitud: huellaSolicitud);

        return new SalidaComando<PagoLiquidacionHaberesDto>(
            liquidacion.LiquidacionId.ToString("D", CultureInfo.InvariantCulture),
            dto);
    }

    // La liquidación definitiva es única e inmutable. Un remanente retenido impediría
    // cancelar la cuenta incluso después de liberar el bloqueo, pues el neto ya estaría fijado.
    private static Resultado ValidarFondosParaCierre(CuentaAhorro cuenta, ContextoLiquidacionSocio contexto)
    {
        if (contexto.RetencionGarantiaVigente.EsPositivo || cuenta.SaldoBloqueado.EsPositivo)
        {
            return Error.Funcional("E-PER-LIQ-RETENCION-VIGENTE",
                "El ahorro mantiene fondos retenidos. Reintente la liquidación definitiva cuando se liberen.");
        }

        return Resultado.Exito();
    }

    private async Task<Resultado<int>> ResolverPlazoDiasAsync(int? solicitado, DateOnly fechaPerdida, CancellationToken ct)
    {
        var parametro = await _parametrosVigentes.ObtenerVigente(CodigoPlazoLiquidacion, fechaPerdida, ct).ConfigureAwait(false);
        if (parametro is null)
        {
            return solicitado ?? LiquidacionHaberes.PlazoEstatutoDefectoDias;
        }

        if (parametro.Unidad != "DIAS" || parametro.Valor is <= 0 or > 3650
            || (solicitado.HasValue && solicitado.Value != parametro.Valor))
        {
            return Error.Funcional("E-PER-LIQ-PLAZO-INVALIDO",
                "El plazo debe coincidir con la configuración vigente en días calendario a la fecha de salida.");
        }

        return (int)parametro.Valor;
    }

    private async Task<Resultado<TurnoCaja>> ResolverTurnoAbiertoCajeroAsync(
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
                "Debe mantener un turno de caja ABIERTO para entregar el pago de liquidación en efectivo (R-01).");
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

    private async Task<Resultado<Guid>> ValidarSolicitudAprobacionAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid solicitudAprobacionId,
        Guid actorId,
        Guid? aprobadoPorExplicito,
        Guid cuentaAhorroId,
        Guid versionProductoId,
        long montoCentavos,
        Guid? turnoId,
        DateOnly fechaOperativa,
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

        if (!string.Equals(solicitud.Operacion, OperacionPagarLiquidacion, StringComparison.Ordinal))
        {
            return Error.Funcional(
                CodigoErrorIntencionDistinta,
                "La solicitud de aprobación corresponde a una operación distinta al pago de liquidación de haberes.");
        }

        if (string.Equals(solicitud.Estado, "RECHAZADA", StringComparison.Ordinal))
        {
            return Error.Funcional(
                CodigosError.Tes013,
                "La solicitud de aprobación fue rechazada por el supervisor; no se puede ejecutar el pago.");
        }

        if (!string.Equals(solicitud.Estado, "APROBADA", StringComparison.Ordinal))
        {
            return Error.Funcional(
                CodigosError.Tes013,
                "La solicitud de aprobación aún se encuentra pendiente de resolución del supervisor.");
        }

        if (solicitud.SolicitanteId != actorId)
        {
            return Error.Funcional(
                CodigosError.Tes013,
                "La solicitud de aprobación pertenece a otro usuario solicitante.");
        }

        if (solicitud.AprobadorId is not { } aprobadorId || aprobadorId == actorId)
        {
            return Error.Funcional(
                CodigosError.Tes013,
                "La solicitud de aprobación requiere un aprobador distinto del solicitante.");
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

        if (solicitud.IntencionFinancieraId is not null && turnoId is { } tid)
        {
            var (_, huellaEsperada) = ConstruirIntencionFinancieraCanon(
                cuentaAhorroId,
                versionProductoId,
                montoCentavos,
                tid,
                fechaOperativa,
                actorId);

            if (!string.Equals(solicitud.TipoOperacionIntencion, OperacionPagarLiquidacion, StringComparison.Ordinal)
                || solicitud.CuentaIdIntencion != cuentaAhorroId
                || solicitud.VersionProductoIdIntencion != versionProductoId
                || solicitud.MontoCentavosIntencion != montoCentavos
                || solicitud.TurnoIdIntencion != tid
                || solicitud.FechaOperativaIntencion != fechaOperativa
                || solicitud.SolicitanteIdIntencion != actorId
                || !string.Equals(solicitud.HuellaIntencion, huellaEsperada, StringComparison.Ordinal))
            {
                return Error.Funcional(
                    CodigoErrorIntencionDistinta,
                    "Los parámetros del pago de liquidación no coinciden con la intención aprobada; genere una nueva solicitud de doble firma.");
            }
        }

        return aprobadorId;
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

    private async Task<ComprobanteLiquidacionDto?> EmitirComprobantePostCommitAsync(
        PagoLiquidacionHaberesDto datos,
        CancellationToken ct)
    {
        if (_exportadorReporte is null)
        {
            return null;
        }

        var tabla = new TablaReporte(
            Titulo: $"Comprobante de liquidación de haberes {datos.Comprobante ?? datos.LiquidacionId.ToString("D", CultureInfo.InvariantCulture)}",
            FechaCorte: datos.FechaPago ?? RelojNegocio.FechaActual(_reloj),
            EsPreliminar: false,
            Columnas:
            [
                new ColumnaReporte("Concepto", "Concepto"),
                new ColumnaReporte("Valor", "Valor"),
            ],
            Filas:
            [
                new Dictionary<string, object?> { ["Concepto"] = "Liquidación", ["Valor"] = datos.LiquidacionId },
                new Dictionary<string, object?> { ["Concepto"] = "Cuenta cancelada", ["Valor"] = datos.NumeroCuenta },
                new Dictionary<string, object?> { ["Concepto"] = "Causal de cierre", ["Valor"] = datos.CausalCierre },
                new Dictionary<string, object?> { ["Concepto"] = "Medio de pago", ["Valor"] = datos.MedioPago },
                new Dictionary<string, object?> { ["Concepto"] = "Valor neto pagado (USD)", ["Valor"] = Dinero.DeCentavos(datos.ValorNetoPagadoCentavos) },
                new Dictionary<string, object?> { ["Concepto"] = "Comprobante", ["Valor"] = datos.Comprobante ?? "SIN_EGRESO" },
                new Dictionary<string, object?> { ["Concepto"] = "Asiento contable", ["Valor"] = datos.NumeroAsiento ?? "SIN_ASIENTO" },
            ]);

        var archivoRes = await _exportadorReporte.GenerarArchivo(tabla, FormatoSalida.Pdf, ct).ConfigureAwait(false);
        if (archivoRes.EsFallo)
        {
            return null;
        }

        var archivo = archivoRes.Valor;
        return new ComprobanteLiquidacionDto(
            archivo.NombreArchivo,
            archivo.TipoContenido,
            archivo.Contenido,
            archivo.HuellaSha256);
    }

    private static string ResolverCausalCierre(Socio socio)
    {
        if (!string.IsNullOrWhiteSpace(socio.MotivoSalida))
        {
            var limpio = socio.MotivoSalida.Trim();
            return limpio.Length <= 30 ? limpio : limpio[..30];
        }

        return socio.Estado switch
        {
            EstadoSocio.Retirado => "RETIRO_SOCIO",
            EstadoSocio.Excluido => "EXCLUSION_SOCIO",
            EstadoSocio.Fallecido => "FALLECIMIENTO_SOCIO",
            _ => "LIQUIDACION_HABERES",
        };
    }

    private static Resultado<string> NormalizarMedioPago(string? medioPago)
    {
        var texto = string.IsNullOrWhiteSpace(medioPago)
            ? "EFECTIVO"
            : medioPago.Trim().ToUpperInvariant();

        return texto switch
        {
            "EFECTIVO" or "TRANSFERENCIA" or "ORDEN_PAGO" => texto,
            _ => Error.Funcional(
                "E-PER-LIQ-MEDIO-PAGO",
                "El medio de pago debe ser EFECTIVO, TRANSFERENCIA u ORDEN_PAGO."),
        };
    }

    private static Resultado<T> ConvertirAResultado<T>(RespuestaAplicacion<T> respuesta)
    {
        if (respuesta.Exito)
        {
            return respuesta.Datos!;
        }

        return respuesta.Error.EsTecnico
            ? Error.Tecnico(respuesta.Error.Codigo, respuesta.Error.Mensaje)
            : Error.Funcional(respuesta.Error.Codigo, respuesta.Error.Mensaje);
    }

    private static string CalcularHuellaLiquidar(LiquidarHaberesComando comando)
    {
        // Conservar la huella de los comandos emitidos antes del soporte de firma.
        object carga = comando.AdmiteFirmaCompensacion || comando.SolicitudCompensacionId.HasValue
            ? new { comando.SocioId, comando.PlazoDiasEstatuto, comando.AdmiteFirmaCompensacion, comando.SolicitudCompensacionId }
            : new { comando.SocioId, comando.PlazoDiasEstatuto };

        var json = JsonSerializer.Serialize(carga, OpcionesJsonCanonico);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(json)));
    }

    private static string CalcularHuellaPagar(PagarLiquidacionHaberesComando comando, string medioPago)
    {
        var carga = new
        {
            comando.LiquidacionId,
            MedioPago = medioPago,
            comando.TurnoId,
            DocumentoSoporte = comando.DocumentoSoporte?.Trim(),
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

    private static (string PayloadJson, string HuellaSha256) ConstruirIntencionFinancieraCanon(
        Guid cuentaId,
        Guid versionProductoId,
        long montoCentavos,
        Guid turnoId,
        DateOnly fechaOperativa,
        Guid solicitanteId)
    {
        var carga = new
        {
            version = 1,
            tipoOperacion = OperacionPagarLiquidacion,
            cuentaId = cuentaId.ToString("D"),
            // Preserve the signed JSON field of version 1, including outstanding approvals.
            componenteId = versionProductoId.ToString("D"),
            montoCentavos,
            turnoId = turnoId.ToString("D"),
            fechaOperativa = fechaOperativa.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            solicitanteId = solicitanteId.ToString("D"),
        };

        var json = JsonSerializer.Serialize(carga, OpcionesJsonCanonico);
        var huella = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(json)));
        return (json, huella);
    }

    private sealed record RechazoPlaPendiente(
        Guid SocioId,
        Guid PersonaId,
        DateOnly FechaOperativa,
        Dinero Monto,
        string CodigoSenalPla,
        string Motivo);

    private sealed class EstrategiaLiquidarHaberes(
        ServicioLiquidarHaberes propietario,
        LiquidarHaberesComando comando,
        Guid actorId,
        string huellaSolicitud) : IEstrategiaComandoIdempotente<LiquidacionHaberesDto>
    {
        public Guid ComandoId => comando.ComandoId;

        public string Operacion => OperacionLiquidarHaberes;

        public string EntidadTabla => TablaLiquidacion;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => propietario.AutorizarActorEnTransaccionAsync(tx, actorId, permitirCajero: false, ct);

        public Task<Resultado<SalidaComando<LiquidacionHaberesDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            propietario.EjecutarLiquidacionEnTransaccionAsync(transaccion, comando, huellaSolicitud, actorId, ct);

        public Resultado<LiquidacionHaberesDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            ArgumentNullException.ThrowIfNull(existente);
            var previo = existente.Como<LiquidacionHaberesDto>();
            return string.Equals(previo.HuellaSolicitud, huellaSolicitud, StringComparison.Ordinal)
                ? previo
                : Error.Funcional(
                    "E-COM-IDEMPOTENCIA-CONFLICTO",
                    "El identificador del comando ya fue utilizado con una solicitud de liquidación distinta.");
        }
    }

    private sealed class EstrategiaPagarLiquidacion(
        ServicioLiquidarHaberes propietario,
        PagarLiquidacionHaberesComando comando,
        string medioPago,
        Guid actorId,
        string huellaSolicitud) : IEstrategiaComandoIdempotente<PagoLiquidacionHaberesDto>
    {
        public RechazoPlaPendiente? RechazoPlaPendiente { get; private set; }

        public Guid ComandoId => comando.ComandoId;

        public string Operacion => OperacionPagarLiquidacion;

        public string EntidadTabla => TablaLiquidacion;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => propietario.AutorizarActorEnTransaccionAsync(tx, actorId, permitirCajero: true, ct);

        public Task<Resultado<SalidaComando<PagoLiquidacionHaberesDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            propietario.EjecutarPagoEnTransaccionAsync(
                transaccion,
                comando,
                medioPago,
                actorId,
                huellaSolicitud,
                rechazo => RechazoPlaPendiente = rechazo,
                ct);

        public Resultado<PagoLiquidacionHaberesDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            ArgumentNullException.ThrowIfNull(existente);
            var previo = existente.Como<PagoLiquidacionHaberesDto>();
            return string.Equals(previo.HuellaSolicitud, huellaSolicitud, StringComparison.Ordinal)
                ? previo
                : Error.Funcional(
                    "E-COM-IDEMPOTENCIA-CONFLICTO",
                    "El identificador del comando ya fue utilizado con una solicitud de pago de liquidación distinta.");
        }
    }
}
