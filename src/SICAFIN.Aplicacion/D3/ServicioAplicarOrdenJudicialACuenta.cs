using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.D13;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Ahorro;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Aplicacion.Puertos.Socios;
using SICAFIN.Aplicacion.Puertos.TiposCompartidos;
using SICAFIN.Dominio.Ahorro;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.PersonasSociosYOrganos;
using SICAFIN.Dominio.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Dominio.TiposCompartidos;

namespace SICAFIN.Aplicacion.D3;

/// <summary>Oficio digital adjunto con verificación SHA-256 para respaldar una orden judicial o UAFE (<c>cmp_archivo_digital</c>; <c>SCRUM-144</c>).</summary>
public sealed record OficioDigitalEntrada(
    string NombreArchivo,
    string Clasificacion,
    ReadOnlyMemory<byte> Contenido,
    Guid PoliticaRetencionId,
    string? HuellaSha256Esperada = null,
    long? TamanoBytesDeclarado = null,
    DateOnly? ConservarHasta = null,
    string? TipoDocumental = null);

/// <summary>Comando idempotente para aplicar una orden judicial o de la UAFE sobre una cuenta de ahorro (<c>CU-D3.8 / SCRUM-144</c>).</summary>
public sealed record AplicarOrdenJudicialComando(
    Guid ComandoId,
    Guid? CuentaAhorroId = null,
    string? NumeroCuenta = null,
    string TipoMedida = "JUDICIAL",
    long? MontoCentavos = null,
    string OrdenNumero = "",
    string OrdenAutoridad = "",
    DateTimeOffset? OrdenRecibidaEnUtc = null,
    OficioDigitalEntrada? OficioDigital = null);

/// <summary>Comando idempotente para levantar una retención o inmovilización judicial/UAFE con orden escrita (<c>CA-2</c>, <c>CA-7</c>).</summary>
public sealed record LevantarOrdenJudicialComando(
    Guid ComandoId,
    Guid BloqueoId,
    string LevantamientoNumero,
    OficioDigitalEntrada? OficioDigital = null);

/// <summary>Comando idempotente para ratificar o modificar una retención <c>RETENCION_PLA</c> de la UAFE mediante orden judicial (<c>CA-8</c>).</summary>
public sealed record RatificarOrdenUafeComando(
    Guid ComandoId,
    Guid BloqueoId,
    string RatificacionNumero,
    long? NuevoMontoCentavos = null,
    OficioDigitalEntrada? OficioDigital = null);

/// <summary>Comando idempotente para ejecutar el traslado contabilizado de fondos retenidos a la cuenta única del BCE (<c>CA-9</c>).</summary>
public sealed record TrasladarFondosOrdenJudicialComando(
    Guid ComandoId,
    Guid BloqueoId,
    string OrdenNumero,
    long? MontoCentavos = null,
    OficioDigitalEntrada? OficioDigital = null);

/// <summary>Consulta de bloqueos y medidas vigentes o históricas sobre una cuenta de ahorro (<c>CA-7</c>).</summary>
public sealed record ConsultarBloqueosCuentaConsulta(
    Guid? CuentaAhorroId = null,
    string? NumeroCuenta = null);

/// <summary>Proyección DTO de un bloqueo de ahorro (<c>aho_bloqueo_ahorro</c>). Libre de tipos de <c>SICAFIN.Dominio</c>.</summary>
public sealed record BloqueoAhorroDto(
    Guid BloqueoId,
    Guid CuentaAhorroId,
    string NumeroCuenta,
    string Tipo,
    string Modalidad,
    long MontoOrdenadoCentavos,
    long ValorRetenidoCentavos,
    bool LimitadoAlDisponible,
    string? AvisoSaldoDisponible,
    DateOnly Desde,
    DateOnly? Hasta,
    string Estado,
    string? OrdenNumero,
    string? OrdenAutoridad,
    DateTimeOffset? OrdenRecibidaEnUtc,
    string? RatificacionNumero,
    string? LevantamientoNumero,
    string EstadoCuenta,
    long SaldoContableCentavos,
    long SaldoBloqueadoCentavos,
    long SaldoDisponibleCentavos,
    DateTimeOffset? VencimientoEjecucionUafeUtc,
    DateTimeOffset? VencimientoVigenciaUafeUtc,
    bool VencidaSinRatificacion,
    string? AvisoVencimiento,
    Guid? ArchivoOficioId,
    string? HuellaOficioSha256,
    string HuellaSolicitud);

/// <summary>Proyección DTO del traslado contabilizado a la cuenta única del BCE (<c>CA-9</c>). Libre de tipos de <c>SICAFIN.Dominio</c>.</summary>
public sealed record TrasladoFondosJudicialDto(
    Guid BloqueoId,
    Guid CuentaAhorroId,
    string NumeroCuenta,
    string LevantamientoNumero,
    long MontoTrasladadoCentavos,
    Guid MovimientoId,
    Guid TransaccionId,
    string Comprobante,
    Guid AsientoId,
    string NumeroAsiento,
    DateOnly FechaContable,
    DateOnly FechaLimiteTransferenciaBce,
    int PlazoDiasTerminoBce,
    string AvisoPlazoTransferencia,
    string EstadoBloqueo,
    string EstadoCuenta,
    long SaldoContableResultanteCentavos,
    long SaldoBloqueadoResultanteCentavos,
    long SaldoDisponibleResultanteCentavos,
    Guid? ArchivoOficioId,
    string? HuellaOficioSha256,
    string HuellaSolicitud);

/// <summary>Resultado de consulta de medidas sobre una cuenta de ahorro (<c>CA-7</c>). Libre de tipos de <c>SICAFIN.Dominio</c>.</summary>
public sealed record BloqueosCuentaConsultaDto(
    Guid CuentaAhorroId,
    string NumeroCuenta,
    string EstadoCuenta,
    long SaldoContableCentavos,
    long SaldoBloqueadoCentavos,
    long SaldoDisponibleCentavos,
    IReadOnlyList<BloqueoAhorroDto> Bloqueos);

/// <summary>
/// Caso de uso <c>CU-D3.8 Aplicar orden judicial a una cuenta</c> (<c>SD-D3.8</c>, <c>SCRUM-144</c>):
/// registra retenciones judiciales (<c>JUDICIAL</c>), inmovilizaciones de cuenta (<c>BLOQUEADA</c>) y
/// retenciones ordenadas por la UAFE (<c>RETENCION_PLA</c>, Ley de Lavado Art. 17.3), limita al saldo
/// disponible informando al representante legal (CA-3), evalúa vencimientos de 72 horas y 8 días (CA-6, CA-7),
/// permite ratificación o modificación judicial (CA-8), levanta medidas con respaldo (CA-2) y ejecuta
/// el traslado contabilizado a la cuenta única del BCE en 5 días término (CA-9, SD-C1).
/// </summary>
public sealed class ServicioAplicarOrdenJudicialACuenta
{
    /// <summary>Permiso funcional requerido en <c>aud_rol_permiso</c> (<c>SCRUM-144</c>).</summary>
    public const string PermisoAplicarOrdenJudicial = "d3.aplicar_orden_judicial_a_una_cuenta";

    /// <summary>Código del parámetro normativo para el plazo de ejecución de inmovilización UAFE en horas.</summary>
    public const string CodigoPlazoEjecucionUafe = "PLAZO_EJECUCION_INMOVILIZACION_UAFE";

    /// <summary>Código del parámetro normativo para el plazo de vigencia de inmovilización UAFE en días.</summary>
    public const string CodigoPlazoVigenciaUafe = "PLAZO_VIGENCIA_INMOVILIZACION_UAFE";

    /// <summary>Código del parámetro normativo para el plazo de traslado a la cuenta única del BCE en días término.</summary>
    public const string CodigoPlazoTransferenciaBce = "PLAZO_TRANSFERENCIA_FONDOS_RETENIDOS";

    private const string RolRepresentanteLegal = "REPRESENTANTE_LEGAL";
    private const string OperacionAplicarOrden = "D3.AplicarOrdenJudicial";
    private const string OperacionLevantarOrden = "D3.LevantarOrdenJudicial";
    private const string OperacionRatificarOrden = "D3.RatificarOrdenUafe";
    private const string OperacionTrasladarFondos = "D3.TrasladarFondosJudicial";
    private const string TablaBloqueoAhorro = "aho_bloqueo_ahorro";
    private const string ModalidadRetencionMonto = "RETENCION_MONTO";
    private const string ModalidadInmovilizacionCuenta = "INMOVILIZACION_CUENTA";
    private const string CodigoTipoTransferencia = "TRANSF_AHO";
    private const string UnidadHoras = "HORAS";
    private const string UnidadDias = "DIAS";
    private const string UnidadDiasTermino = "DIAS_TERMINO";

    private readonly EjecutorComandoIdempotente _ejecutor;
    private readonly IUnidadDeTrabajo _unidadDeTrabajo;
    private readonly ISesion _sesion;
    private readonly ISesionUsuarioRepositorio _sesiones;
    private readonly IUsuarioAccesoRepositorio _usuarios;
    private readonly ISocioRepositorio _socios;
    private readonly ICuentaAhorroRepositorio _cuentas;
    private readonly IBloqueoAhorroRepositorio _bloqueos;
    private readonly IArchivoDigitalRepositorio _archivos;
    private readonly IAlmacenArchivoDigital? _almacen;
    private readonly IParametrosVigentes _parametrosVigentes;
    private readonly Contabilizar _contabilizar;
    private readonly ITraductorErrores _traductorErrores;
    private readonly TimeProvider _reloj;

    /// <summary>Inicializa el servicio transaccional para aplicar órdenes judiciales y de la UAFE (<c>CU-D3.8</c>).</summary>
    public ServicioAplicarOrdenJudicialACuenta(
        EjecutorComandoIdempotente ejecutor,
        IUnidadDeTrabajo unidadDeTrabajo,
        ISesion sesion,
        ISesionUsuarioRepositorio sesiones,
        IUsuarioAccesoRepositorio usuarios,
        ISocioRepositorio socios,
        ICuentaAhorroRepositorio cuentas,
        IBloqueoAhorroRepositorio bloqueos,
        IArchivoDigitalRepositorio archivos,
        IAlmacenArchivoDigital? almacen,
        IParametrosVigentes parametrosVigentes,
        Contabilizar contabilizar,
        ITraductorErrores traductorErrores,
        TimeProvider? reloj = null)
    {
        ArgumentNullException.ThrowIfNull(ejecutor);
        ArgumentNullException.ThrowIfNull(unidadDeTrabajo);
        ArgumentNullException.ThrowIfNull(sesion);
        ArgumentNullException.ThrowIfNull(sesiones);
        ArgumentNullException.ThrowIfNull(usuarios);
        ArgumentNullException.ThrowIfNull(socios);
        ArgumentNullException.ThrowIfNull(cuentas);
        ArgumentNullException.ThrowIfNull(bloqueos);
        ArgumentNullException.ThrowIfNull(archivos);
        ArgumentNullException.ThrowIfNull(parametrosVigentes);
        ArgumentNullException.ThrowIfNull(contabilizar);
        ArgumentNullException.ThrowIfNull(traductorErrores);

        _ejecutor = ejecutor;
        _unidadDeTrabajo = unidadDeTrabajo;
        _sesion = sesion;
        _sesiones = sesiones;
        _usuarios = usuarios;
        _socios = socios;
        _cuentas = cuentas;
        _bloqueos = bloqueos;
        _archivos = archivos;
        _almacen = almacen;
        _parametrosVigentes = parametrosVigentes;
        _contabilizar = contabilizar;
        _traductorErrores = traductorErrores;
        _reloj = reloj ?? TimeProvider.System;
    }

    /// <summary>Aplica una orden judicial o UAFE devolviendo <see cref="RespuestaAplicacion{T}"/> libre de tipos de dominio.</summary>
    public async Task<RespuestaAplicacion<BloqueoAhorroDto>> AplicarOrdenParaServicio(
        AplicarOrdenJudicialComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionBasica();
        if (actor.EsFallo)
        {
            return FalloDesdeError<BloqueoAhorroDto>(actor.Error);
        }

        if (comando.ComandoId == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<BloqueoAhorroDto>(
                "E-COM-COMANDO-ID",
                "El identificador del comando es obligatorio.");
        }

        var huellaSolicitud = CalcularHuellaAplicarOrden(comando);
        var estrategia = new EstrategiaAplicarOrden(this, comando, actor.Valor, huellaSolicitud);
        return await EjecutarConLimpiezaArchivoAsync(estrategia, ct).ConfigureAwait(false);
    }

    /// <summary>Aplica una orden judicial o UAFE devolviendo <see cref="Resultado{T}"/> (<c>ServicioAplicarOrdenJudicialAUnaCuenta.aplicarOrden</c>).</summary>
    public async Task<Resultado<BloqueoAhorroDto>> AplicarOrden(
        AplicarOrdenJudicialComando comando,
        CancellationToken ct = default) =>
        ConvertirAResultado(await AplicarOrdenParaServicio(comando, ct).ConfigureAwait(false));

    /// <summary>Levanta una retención o inmovilización judicial/UAFE devolviendo <see cref="RespuestaAplicacion{T}"/>.</summary>
    public async Task<RespuestaAplicacion<BloqueoAhorroDto>> LevantarOrdenParaServicio(
        LevantarOrdenJudicialComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionBasica();
        if (actor.EsFallo)
        {
            return FalloDesdeError<BloqueoAhorroDto>(actor.Error);
        }

        if (comando.ComandoId == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<BloqueoAhorroDto>(
                "E-COM-COMANDO-ID",
                "El identificador del comando es obligatorio.");
        }

        var huellaSolicitud = CalcularHuellaLevantarOrden(comando);
        var estrategia = new EstrategiaLevantarOrden(this, comando, actor.Valor, huellaSolicitud);
        return await EjecutarConLimpiezaArchivoAsync(estrategia, ct).ConfigureAwait(false);
    }

    /// <summary>Levanta una retención o inmovilización devolviendo <see cref="Resultado{T}"/> (<c>ServicioAplicarOrdenJudicialAUnaCuenta.levantarOrden</c>).</summary>
    public async Task<Resultado<BloqueoAhorroDto>> LevantarOrden(
        LevantarOrdenJudicialComando comando,
        CancellationToken ct = default) =>
        ConvertirAResultado(await LevantarOrdenParaServicio(comando, ct).ConfigureAwait(false));

    /// <summary>Ratifica o modifica una retención <c>RETENCION_PLA</c> de la UAFE devolviendo <see cref="RespuestaAplicacion{T}"/>.</summary>
    public async Task<RespuestaAplicacion<BloqueoAhorroDto>> RatificarOrdenParaServicio(
        RatificarOrdenUafeComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionBasica();
        if (actor.EsFallo)
        {
            return FalloDesdeError<BloqueoAhorroDto>(actor.Error);
        }

        if (comando.ComandoId == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<BloqueoAhorroDto>(
                "E-COM-COMANDO-ID",
                "El identificador del comando es obligatorio.");
        }

        var huellaSolicitud = CalcularHuellaRatificarOrden(comando);
        var estrategia = new EstrategiaRatificarOrden(this, comando, actor.Valor, huellaSolicitud);
        return await EjecutarConLimpiezaArchivoAsync(estrategia, ct).ConfigureAwait(false);
    }

    /// <summary>Ratifica o modifica una retención <c>RETENCION_PLA</c> devolviendo <see cref="Resultado{T}"/> (<c>ServicioAplicarOrdenJudicialAUnaCuenta.ratificarOrden</c>).</summary>
    public async Task<Resultado<BloqueoAhorroDto>> RatificarOrden(
        RatificarOrdenUafeComando comando,
        CancellationToken ct = default) =>
        ConvertirAResultado(await RatificarOrdenParaServicio(comando, ct).ConfigureAwait(false));

    /// <summary>Traslada los fondos retenidos a la cuenta única del BCE mediante <c>SD-C1</c> devolviendo <see cref="RespuestaAplicacion{T}"/>.</summary>
    public async Task<RespuestaAplicacion<TrasladoFondosJudicialDto>> TrasladarFondosParaServicio(
        TrasladarFondosOrdenJudicialComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionBasica();
        if (actor.EsFallo)
        {
            return FalloDesdeError<TrasladoFondosJudicialDto>(actor.Error);
        }

        if (comando.ComandoId == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<TrasladoFondosJudicialDto>(
                "E-COM-COMANDO-ID",
                "El identificador del comando es obligatorio.");
        }

        var huellaSolicitud = CalcularHuellaTrasladarFondos(comando);
        var estrategia = new EstrategiaTrasladarFondos(this, comando, actor.Valor, huellaSolicitud);
        return await EjecutarConLimpiezaArchivoAsync(estrategia, ct).ConfigureAwait(false);
    }

    /// <summary>Traslada fondos retenidos a la cuenta única del BCE devolviendo <see cref="Resultado{T}"/> (<c>ServicioAplicarOrdenJudicialAUnaCuenta.trasladarFondos</c>).</summary>
    public async Task<Resultado<TrasladoFondosJudicialDto>> TrasladarFondos(
        TrasladarFondosOrdenJudicialComando comando,
        CancellationToken ct = default) =>
        ConvertirAResultado(await TrasladarFondosParaServicio(comando, ct).ConfigureAwait(false));

    /// <summary>Consulta las medidas de una cuenta y evalúa vencimientos de retenciones UAFE sin ratificación (<c>CA-7</c>).</summary>
    public async Task<RespuestaAplicacion<BloqueosCuentaConsultaDto>> ConsultarBloqueosCuentaParaServicio(
        ConsultarBloqueosCuentaConsulta consulta,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(consulta);

        var actor = ValidarSesionBasica();
        if (actor.EsFallo)
        {
            return FalloDesdeError<BloqueosCuentaConsultaDto>(actor.Error);
        }

        if ((consulta.CuentaAhorroId is null || consulta.CuentaAhorroId == Guid.Empty)
            && string.IsNullOrWhiteSpace(consulta.NumeroCuenta))
        {
            return RespuestaAplicacion.Fallo<BloqueosCuentaConsultaDto>(
                "E-AHO-CUENTA-REQUERIDA",
                "Debe indicar el identificador o el número de la cuenta de ahorro.");
        }

        try
        {
            await using var tx = await _unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            var autorizado = await AutorizarActorEnTransaccionAsync(tx, actor.Valor, ct).ConfigureAwait(false);
            if (autorizado.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return FalloDesdeError<BloqueosCuentaConsultaDto>(autorizado.Error);
            }

            var cuenta = await ResolverCuentaAsync(tx, consulta.CuentaAhorroId, consulta.NumeroCuenta, ct).ConfigureAwait(false);
            if (cuenta is null)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return RespuestaAplicacion.Fallo<BloqueosCuentaConsultaDto>(
                    "E-AHO-CUENTA-NO-ENCONTRADA",
                    "La cuenta de ahorro indicada no existe.");
            }

            var fechaOperativa = await _socios.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false)
                ?? DateOnly.FromDateTime(_reloj.GetUtcNow().UtcDateTime);

            var plazoEjecucionRes = await ObtenerParametroEnteroAsync(CodigoPlazoEjecucionUafe, UnidadHoras, fechaOperativa, ct).ConfigureAwait(false);
            if (plazoEjecucionRes.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return FalloDesdeError<BloqueosCuentaConsultaDto>(plazoEjecucionRes.Error);
            }

            var plazoVigenciaRes = await ObtenerParametroEnteroAsync(CodigoPlazoVigenciaUafe, UnidadDias, fechaOperativa, ct).ConfigureAwait(false);
            if (plazoVigenciaRes.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return FalloDesdeError<BloqueosCuentaConsultaDto>(plazoVigenciaRes.Error);
            }

            var (saldoBloqueadoVigente, saldoDisponibleVista) = await _bloqueos
                .ObtenerDisponibilidadCuenta(tx, cuenta.CuentaAhorroId, ct)
                .ConfigureAwait(false);
            var lista = await _bloqueos.ListarPorCuenta(tx, cuenta.CuentaAhorroId, ct).ConfigureAwait(false);
            await tx.Deshacer(ct).ConfigureAwait(false);

            var ahoraUtc = _reloj.GetUtcNow();
            var dtos = lista.Select(b => MapearBloqueoDto(
                b,
                cuenta,
                montoOrdenadoCentavos: b.Valor.Centavos,
                limitadoAlDisponible: false,
                avisoSaldoDisponible: null,
                saldoBloqueadoVigente.Centavos,
                saldoDisponibleVista.Centavos,
                plazoEjecucionRes.Valor,
                plazoVigenciaRes.Valor,
                ahoraUtc,
                archivoOficioId: null,
                huellaOficio: null,
                huellaSolicitud: string.Empty)).ToArray();

            return RespuestaAplicacion.Exito(new BloqueosCuentaConsultaDto(
                cuenta.CuentaAhorroId,
                cuenta.NumeroCuenta,
                cuenta.EstadoComoTexto(),
                cuenta.SaldoContable.Centavos,
                saldoBloqueadoVigente.Centavos,
                saldoDisponibleVista.Centavos,
                dtos));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            var error = _traductorErrores.Traducir(ex);
            return FalloDesdeError<BloqueosCuentaConsultaDto>(error);
        }
    }

    private async Task<RespuestaAplicacion<T>> EjecutarConLimpiezaArchivoAsync<T>(
        EstrategiaConArchivo<T> estrategia,
        CancellationToken ct)
    {
        RespuestaAplicacion<T> respuesta;
        try
        {
            respuesta = await _ejecutor.EjecutarParaServicio(estrategia, ct).ConfigureAwait(false);
        }
        catch (Exception)
        {
            await LimpiarArchivosHuerfanosAsync(estrategia.ArchivosGuardados).ConfigureAwait(false);
            throw;
        }

        if (respuesta.EsFallo && estrategia.ArchivosGuardados.Count > 0)
        {
            await LimpiarArchivosHuerfanosAsync(estrategia.ArchivosGuardados).ConfigureAwait(false);
        }

        return respuesta;
    }

    private async Task LimpiarArchivosHuerfanosAsync(IEnumerable<Guid> archivoIds)
    {
        if (_almacen is null)
        {
            return;
        }

        foreach (var id in archivoIds)
        {
            await _almacen.EliminarSiExiste(id).ConfigureAwait(false);
        }
    }

    private Resultado<Guid> ValidarSesionBasica() =>
        !_sesion.Autenticada || _sesion.EsSistema || _sesion.UsuarioId is not { Version: 7 } actorId
            ? Error.Funcional(
                "E-SEG-SESION",
                "Se requiere una sesión de usuario autenticada para gestionar órdenes judiciales.")
            : actorId;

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
                "El usuario de la sesión no se encuentra activo para gestionar órdenes judiciales.");
        }

        var rolesYPermisos = await _sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        if (!rolesYPermisos.Roles.Contains(RolRepresentanteLegal, StringComparer.Ordinal)
            || !rolesYPermisos.Permisos.Contains(PermisoAplicarOrdenJudicial, StringComparer.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-PERMISO-DENEGADO",
                "Solo un Representante Legal vigente con el permiso d3.aplicar_orden_judicial_a_una_cuenta puede aplicar o levantar órdenes judiciales.");
        }

        return Resultado.Exito();
    }

    private async Task<Resultado<SalidaComando<BloqueoAhorroDto>>> EjecutarAplicarOrdenEnTransaccionAsync(
        ITransaccionUnidadDeTrabajo tx,
        AplicarOrdenJudicialComando comando,
        Guid actorId,
        string huellaSolicitud,
        Action<Guid> registrarArchivoGuardado,
        CancellationToken ct)
    {
        if ((comando.CuentaAhorroId is null || comando.CuentaAhorroId == Guid.Empty)
            && string.IsNullOrWhiteSpace(comando.NumeroCuenta))
        {
            return Error.Funcional(
                "E-AHO-CUENTA-REQUERIDA",
                "Debe indicar el identificador o el número de la cuenta de ahorro.");
        }

        var modalidadRes = ParsearModalidadOrden(comando.TipoMedida);
        if (modalidadRes.EsFallo)
        {
            return modalidadRes.Error;
        }

        var modalidad = modalidadRes.Valor;

        if (comando.OrdenRecibidaEnUtc is not { } recibidaUtc || recibidaUtc == default)
        {
            return Error.Funcional(
                "E-AHO-ORDEN-RECEPCION-REQUERIDA",
                "La fecha y hora de recepción de la orden es obligatoria.");
        }

        var fechaOperativa = await _socios.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
        if (!fechaOperativa.HasValue)
        {
            return Error.Funcional(
                CodigosError.Reg013,
                "No existe una fecha operativa abierta para registrar la orden judicial.");
        }

        var cuenta = await ResolverCuentaAsync(tx, comando.CuentaAhorroId, comando.NumeroCuenta, ct).ConfigureAwait(false);
        if (cuenta is null)
        {
            return Error.Funcional("E-AHO-CUENTA-NO-ENCONTRADA", "La cuenta de ahorro indicada no existe.");
        }

        if (cuenta.Estado == EstadoCuentaAhorro.Cancelada)
        {
            return Error.Funcional(
                CodigosError.Aho007,
                "La cuenta está cancelada y no admite órdenes judiciales o de retención.");
        }

        var archivoRes = await ArchivarOficioSiPresenteAsync(
            tx,
            comando.OficioDigital,
            actorId,
            registrarArchivoGuardado,
            ct).ConfigureAwait(false);
        if (archivoRes.EsFallo)
        {
            return archivoRes.Error;
        }

        var archivoOficio = archivoRes.Valor;

        var (saldoBloqueadoAntes, saldoDisponibleVistaAntes) = await _bloqueos
            .ObtenerDisponibilidadCuenta(tx, cuenta.CuentaAhorroId, ct)
            .ConfigureAwait(false);

        var plazoEjecucionRes = await ObtenerParametroEnteroAsync(CodigoPlazoEjecucionUafe, UnidadHoras, fechaOperativa.Value, ct).ConfigureAwait(false);
        if (plazoEjecucionRes.EsFallo)
        {
            return plazoEjecucionRes.Error;
        }

        var plazoVigenciaRes = await ObtenerParametroEnteroAsync(CodigoPlazoVigenciaUafe, UnidadDias, fechaOperativa.Value, ct).ConfigureAwait(false);
        if (plazoVigenciaRes.EsFallo)
        {
            return plazoVigenciaRes.Error;
        }

        BloqueoAhorro bloqueo;
        long montoOrdenadoCentavos;
        var limitadoAlDisponible = false;
        string? avisoSaldoDisponible = null;

        if (modalidad == ModalidadMedida.InmovilizacionCuenta)
        {
            if (cuenta.Estado is not (EstadoCuentaAhorro.Activa or EstadoCuentaAhorro.Inactiva))
            {
                return Error.Funcional(
                    "E-AHO-CUENTA-BLOQUEADA",
                    "Solo una cuenta en estado ACTIVA o INACTIVA puede ser inmovilizada.");
            }

            if (comando.MontoCentavos is > 0)
            {
                return Error.Funcional(
                    "E-AHO-MONTO-INVALIDO",
                    "La inmovilización total de la cuenta no admite un monto parcial; utilice la modalidad de retención.");
            }

            var inmRes = cuenta.Inmovilizar();
            if (inmRes.EsFallo)
            {
                return inmRes.Error;
            }

            var bloqueoRes = BloqueoAhorro.CrearOrdenJudicial(
                Guid.CreateVersion7(),
                cuenta.CuentaAhorroId,
                Dinero.Cero,
                fechaOperativa.Value,
                comando.OrdenNumero,
                comando.OrdenAutoridad,
                recibidaUtc);
            if (bloqueoRes.EsFallo)
            {
                return bloqueoRes.Error;
            }

            bloqueo = bloqueoRes.Valor;
            montoOrdenadoCentavos = 0L;
        }
        else
        {
            if (comando.MontoCentavos is not { } montoRaw || montoRaw <= 0 || montoRaw > CuentaAhorro.MontoMaximoCentavos)
            {
                return Error.Funcional(
                    "E-AHO-MONTO-INVALIDO",
                    "El monto de retención ordenado debe ser mayor que cero y no superar el máximo permitido.");
            }

            if (cuenta.Estado is not (EstadoCuentaAhorro.Activa or EstadoCuentaAhorro.Inactiva))
            {
                return Error.Funcional(
                    "E-AHO-CUENTA-BLOQUEADA",
                    "Solo una cuenta en estado ACTIVA o INACTIVA admite nuevas retenciones según la precondición operativa.");
            }

            montoOrdenadoCentavos = montoRaw;
            var montoOrdenado = Dinero.DeCentavos(montoRaw);
            var bloqueoCuentaRes = cuenta.Bloquear(montoOrdenado, saldoDisponibleVistaAntes);
            if (bloqueoCuentaRes.EsFallo)
            {
                return bloqueoCuentaRes.Error;
            }

            var (montoRetenido, limitado) = bloqueoCuentaRes.Valor;
            limitadoAlDisponible = limitado;
            if (limitado)
            {
                avisoSaldoDisponible =
                    $"La retención ordenada (USD {montoOrdenado}) supera el saldo disponible (USD {saldoDisponibleVistaAntes}); se registró la retención por USD {montoRetenido} hasta el disponible vigente.";
            }

            var creacionBloqueo = modalidad == ModalidadMedida.RetencionPlaUafe
                ? BloqueoAhorro.CrearRetencionUafe(
                    Guid.CreateVersion7(),
                    cuenta.CuentaAhorroId,
                    montoRetenido,
                    fechaOperativa.Value,
                    comando.OrdenNumero,
                    comando.OrdenAutoridad,
                    recibidaUtc)
                : BloqueoAhorro.CrearOrdenJudicial(
                    Guid.CreateVersion7(),
                    cuenta.CuentaAhorroId,
                    montoRetenido,
                    fechaOperativa.Value,
                    comando.OrdenNumero,
                    comando.OrdenAutoridad,
                    recibidaUtc);

            if (creacionBloqueo.EsFallo)
            {
                return creacionBloqueo.Error;
            }

            bloqueo = creacionBloqueo.Valor;
        }

        await _bloqueos.Insertar(tx, bloqueo, ct).ConfigureAwait(false);
        await _bloqueos.ActualizarEstadoYSaldoBloqueadoCuenta(tx, cuenta, ct).ConfigureAwait(false);

        var (saldoBloqueadoVigenteDespues, saldoDisponibleVistaDespues) = await _bloqueos
            .ObtenerDisponibilidadCuenta(tx, cuenta.CuentaAhorroId, ct)
            .ConfigureAwait(false);

        var dto = MapearBloqueoDto(
            bloqueo,
            cuenta,
            montoOrdenadoCentavos,
            limitadoAlDisponible,
            avisoSaldoDisponible,
            saldoBloqueadoVigenteDespues.Centavos,
            saldoDisponibleVistaDespues.Centavos,
            plazoEjecucionRes.Valor,
            plazoVigenciaRes.Valor,
            _reloj.GetUtcNow(),
            archivoOficio?.ArchivoId,
            archivoOficio?.Huella,
            huellaSolicitud);

        return new SalidaComando<BloqueoAhorroDto>(bloqueo.BloqueoId.ToString("D", CultureInfo.InvariantCulture), dto);
    }

    private async Task<Resultado<SalidaComando<BloqueoAhorroDto>>> EjecutarLevantarOrdenEnTransaccionAsync(
        ITransaccionUnidadDeTrabajo tx,
        LevantarOrdenJudicialComando comando,
        Guid actorId,
        string huellaSolicitud,
        Action<Guid> registrarArchivoGuardado,
        CancellationToken ct)
    {
        if (comando.BloqueoId == Guid.Empty)
        {
            return Error.Funcional("E-AHO-BLOQUEO-ID", "El identificador del bloqueo es obligatorio.");
        }

        var fechaOperativa = await _socios.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
        if (!fechaOperativa.HasValue)
        {
            return Error.Funcional(CodigosError.Reg013, "No existe una fecha operativa abierta para levantar la orden.");
        }

        var bloqueo = await _bloqueos.ObtenerPorId(tx, comando.BloqueoId, ct).ConfigureAwait(false);
        if (bloqueo is null || bloqueo.CuentaAhorroId is not { } cuentaAhorroId)
        {
            return Error.Funcional("E-AHO-BLOQUEO-NO-ENCONTRADO", "El bloqueo judicial o de retención indicado no existe.");
        }

        var cuenta = await _cuentas.ObtenerPorId(tx, cuentaAhorroId, ct).ConfigureAwait(false);
        if (cuenta is null)
        {
            return Error.Funcional("E-AHO-CUENTA-NO-ENCONTRADA", "La cuenta de ahorro asociada no existe.");
        }

        var archivoRes = await ArchivarOficioSiPresenteAsync(
            tx,
            comando.OficioDigital,
            actorId,
            registrarArchivoGuardado,
            ct).ConfigureAwait(false);
        if (archivoRes.EsFallo)
        {
            return archivoRes.Error;
        }

        var archivoOficio = archivoRes.Valor;

        var liberarBloqueoRes = bloqueo.Liberar(comando.LevantamientoNumero, fechaOperativa.Value);
        if (liberarBloqueoRes.EsFallo)
        {
            return liberarBloqueoRes.Error;
        }

        if (bloqueo.Valor.Centavos > 0)
        {
            var liberarSaldoRes = cuenta.Liberar(bloqueo.Valor);
            if (liberarSaldoRes.EsFallo)
            {
                return liberarSaldoRes.Error;
            }
        }

        if (cuenta.Estado == EstadoCuentaAhorro.Bloqueada
            && bloqueo.Tipo == TipoBloqueoAhorro.Judicial
            && bloqueo.Valor.Centavos == 0)
        {
            var vigentes = await _bloqueos.ListarVigentesPorCuenta(tx, cuenta.CuentaAhorroId, ct).ConfigureAwait(false);
            var otrasInmovilizaciones = vigentes.Any(b =>
                b.BloqueoId != bloqueo.BloqueoId
                && b.Tipo == TipoBloqueoAhorro.Judicial
                && b.Valor.Centavos == 0);

            var levantarInmRes = cuenta.LevantarInmovilizacion(otrasInmovilizaciones);
            if (levantarInmRes.EsFallo)
            {
                return levantarInmRes.Error;
            }
        }

        await _bloqueos.Actualizar(tx, bloqueo, ct).ConfigureAwait(false);
        await _bloqueos.ActualizarEstadoYSaldoBloqueadoCuenta(tx, cuenta, ct).ConfigureAwait(false);

        var plazoEjecucionRes = await ObtenerParametroEnteroAsync(CodigoPlazoEjecucionUafe, UnidadHoras, fechaOperativa.Value, ct).ConfigureAwait(false);
        if (plazoEjecucionRes.EsFallo)
        {
            return plazoEjecucionRes.Error;
        }

        var plazoVigenciaRes = await ObtenerParametroEnteroAsync(CodigoPlazoVigenciaUafe, UnidadDias, fechaOperativa.Value, ct).ConfigureAwait(false);
        if (plazoVigenciaRes.EsFallo)
        {
            return plazoVigenciaRes.Error;
        }

        var (saldoBloqueadoVigenteDespues, saldoDisponibleVistaDespues) = await _bloqueos
            .ObtenerDisponibilidadCuenta(tx, cuenta.CuentaAhorroId, ct)
            .ConfigureAwait(false);

        var dto = MapearBloqueoDto(
            bloqueo,
            cuenta,
            bloqueo.Valor.Centavos,
            limitadoAlDisponible: false,
            avisoSaldoDisponible: null,
            saldoBloqueadoVigenteDespues.Centavos,
            saldoDisponibleVistaDespues.Centavos,
            plazoEjecucionRes.Valor,
            plazoVigenciaRes.Valor,
            _reloj.GetUtcNow(),
            archivoOficio?.ArchivoId,
            archivoOficio?.Huella,
            huellaSolicitud);

        return new SalidaComando<BloqueoAhorroDto>(bloqueo.BloqueoId.ToString("D", CultureInfo.InvariantCulture), dto);
    }

    private async Task<Resultado<SalidaComando<BloqueoAhorroDto>>> EjecutarRatificarOrdenEnTransaccionAsync(
        ITransaccionUnidadDeTrabajo tx,
        RatificarOrdenUafeComando comando,
        Guid actorId,
        string huellaSolicitud,
        Action<Guid> registrarArchivoGuardado,
        CancellationToken ct)
    {
        if (comando.BloqueoId == Guid.Empty)
        {
            return Error.Funcional("E-AHO-BLOQUEO-ID", "El identificador del bloqueo es obligatorio.");
        }

        var fechaOperativa = await _socios.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
        if (!fechaOperativa.HasValue)
        {
            return Error.Funcional(CodigosError.Reg013, "No existe una fecha operativa abierta para ratificar la orden.");
        }

        var bloqueo = await _bloqueos.ObtenerPorId(tx, comando.BloqueoId, ct).ConfigureAwait(false);
        if (bloqueo is null || bloqueo.CuentaAhorroId is not { } cuentaAhorroId)
        {
            return Error.Funcional("E-AHO-BLOQUEO-NO-ENCONTRADO", "El bloqueo de retención indicado no existe.");
        }

        var cuenta = await _cuentas.ObtenerPorId(tx, cuentaAhorroId, ct).ConfigureAwait(false);
        if (cuenta is null)
        {
            return Error.Funcional("E-AHO-CUENTA-NO-ENCONTRADA", "La cuenta de ahorro asociada no existe.");
        }

        var archivoRes = await ArchivarOficioSiPresenteAsync(
            tx,
            comando.OficioDigital,
            actorId,
            registrarArchivoGuardado,
            ct).ConfigureAwait(false);
        if (archivoRes.EsFallo)
        {
            return archivoRes.Error;
        }

        var archivoOficio = archivoRes.Valor;
        var valorAnterior = bloqueo.Valor;
        var limitadoAlDisponible = false;
        string? avisoSaldoDisponible = null;
        long montoOrdenadoCentavos = valorAnterior.Centavos;
        Dinero? nuevoMontoEfectivo = null;

        if (comando.NuevoMontoCentavos is { } nuevoRaw)
        {
            if (nuevoRaw <= 0 || nuevoRaw > CuentaAhorro.MontoMaximoCentavos)
            {
                return Error.Funcional(
                    "E-AHO-MONTO-INVALIDO",
                    "El monto modificado por el juez debe ser mayor que cero y no superar el máximo permitido.");
            }

            montoOrdenadoCentavos = nuevoRaw;
            var (_, disponibleActual) = await _bloqueos
                .ObtenerDisponibilidadCuenta(tx, cuenta.CuentaAhorroId, ct)
                .ConfigureAwait(false);
            var maximoPermitidoCentavos = checked(disponibleActual.Centavos + valorAnterior.Centavos);
            if (nuevoRaw > maximoPermitidoCentavos)
            {
                limitadoAlDisponible = true;
                var ajustado = Dinero.DeCentavos(Math.Max(1L, maximoPermitidoCentavos));
                avisoSaldoDisponible =
                    $"El monto modificado por el juez (USD {Dinero.DeCentavos(nuevoRaw)}) supera el disponible; se ajustó a USD {ajustado}.";
                nuevoMontoEfectivo = ajustado;
            }
            else
            {
                nuevoMontoEfectivo = Dinero.DeCentavos(nuevoRaw);
            }
        }

        var ratificarRes = bloqueo.RatificarOModificar(comando.RatificacionNumero, nuevoMontoEfectivo);
        if (ratificarRes.EsFallo)
        {
            return ratificarRes.Error;
        }

        if (nuevoMontoEfectivo is { } montoActualizado)
        {
            var ajusteCuenta = cuenta.AjustarSaldoBloqueado(valorAnterior, montoActualizado);
            if (ajusteCuenta.EsFallo)
            {
                return ajusteCuenta.Error;
            }

            await _bloqueos.ActualizarEstadoYSaldoBloqueadoCuenta(tx, cuenta, ct).ConfigureAwait(false);
        }

        await _bloqueos.Actualizar(tx, bloqueo, ct).ConfigureAwait(false);

        var plazoEjecucionRes = await ObtenerParametroEnteroAsync(CodigoPlazoEjecucionUafe, UnidadHoras, fechaOperativa.Value, ct).ConfigureAwait(false);
        if (plazoEjecucionRes.EsFallo)
        {
            return plazoEjecucionRes.Error;
        }

        var plazoVigenciaRes = await ObtenerParametroEnteroAsync(CodigoPlazoVigenciaUafe, UnidadDias, fechaOperativa.Value, ct).ConfigureAwait(false);
        if (plazoVigenciaRes.EsFallo)
        {
            return plazoVigenciaRes.Error;
        }

        var (saldoBloqueadoVigenteDespues, saldoDisponibleVistaDespues) = await _bloqueos
            .ObtenerDisponibilidadCuenta(tx, cuenta.CuentaAhorroId, ct)
            .ConfigureAwait(false);

        var dto = MapearBloqueoDto(
            bloqueo,
            cuenta,
            montoOrdenadoCentavos,
            limitadoAlDisponible,
            avisoSaldoDisponible,
            saldoBloqueadoVigenteDespues.Centavos,
            saldoDisponibleVistaDespues.Centavos,
            plazoEjecucionRes.Valor,
            plazoVigenciaRes.Valor,
            _reloj.GetUtcNow(),
            archivoOficio?.ArchivoId,
            archivoOficio?.Huella,
            huellaSolicitud);

        return new SalidaComando<BloqueoAhorroDto>(bloqueo.BloqueoId.ToString("D", CultureInfo.InvariantCulture), dto);
    }

    private async Task<Resultado<SalidaComando<TrasladoFondosJudicialDto>>> EjecutarTrasladarFondosEnTransaccionAsync(
        ITransaccionUnidadDeTrabajo tx,
        TrasladarFondosOrdenJudicialComando comando,
        Guid actorId,
        string huellaSolicitud,
        Action<Guid> registrarArchivoGuardado,
        CancellationToken ct)
    {
        if (comando.BloqueoId == Guid.Empty)
        {
            return Error.Funcional("E-AHO-BLOQUEO-ID", "El identificador del bloqueo es obligatorio.");
        }

        var ordenLimpia = comando.OrdenNumero?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(ordenLimpia) || ordenLimpia.Length > BloqueoAhorro.LongitudMaximaTextoOrden)
        {
            return Error.Funcional(
                "E-AHO-ORDEN-NUMERO-REQUERIDO",
                "El número de la orden judicial de traslado a la cuenta única del BCE es obligatorio.");
        }

        var fechaOperativa = await _socios.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
        if (!fechaOperativa.HasValue)
        {
            return Error.Funcional(CodigosError.Reg013, "No existe una fecha operativa abierta para ejecutar el traslado.");
        }

        var bloqueo = await _bloqueos.ObtenerPorId(tx, comando.BloqueoId, ct).ConfigureAwait(false);
        if (bloqueo is null || bloqueo.CuentaAhorroId is not { } cuentaAhorroId)
        {
            return Error.Funcional("E-AHO-BLOQUEO-NO-ENCONTRADO", "El bloqueo judicial o de retención indicado no existe.");
        }

        if (bloqueo.Tipo is not (TipoBloqueoAhorro.Judicial or TipoBloqueoAhorro.RetencionPla))
        {
            return Error.Funcional(
                "E-AHO-TIPO-BLOQUEO",
                "Solo una retención JUDICIAL o RETENCION_PLA puede trasladarse a la cuenta única del BCE.");
        }

        var cuenta = await _cuentas.ObtenerPorId(tx, cuentaAhorroId, ct).ConfigureAwait(false);
        if (cuenta is null)
        {
            return Error.Funcional("E-AHO-CUENTA-NO-ENCONTRADA", "La cuenta de ahorro asociada no existe.");
        }

        var productoCtx = await _cuentas.ObtenerProductoAhorroVigente(tx, fechaOperativa.Value, ct).ConfigureAwait(false);
        if (productoCtx is null && cuenta.SaldosComponentes.Count == 0)
        {
            return Error.Funcional(
                "E-AHO-PRODUCTO-NO-VIGENTE",
                "No existe un componente de ahorro vigente asociado a la cuenta para registrar el egreso.");
        }

        var componenteId = cuenta.SaldosComponentes.Count > 0
            ? cuenta.SaldosComponentes[0].ComponenteId
            : productoCtx!.Componente.ComponenteId;

        var archivoRes = await ArchivarOficioSiPresenteAsync(
            tx,
            comando.OficioDigital,
            actorId,
            registrarArchivoGuardado,
            ct).ConfigureAwait(false);
        if (archivoRes.EsFallo)
        {
            return archivoRes.Error;
        }

        var archivoOficio = archivoRes.Valor;

        var plazoTransferenciaRes = await ObtenerParametroEnteroAsync(
            CodigoPlazoTransferenciaBce,
            UnidadDiasTermino,
            fechaOperativa.Value,
            ct).ConfigureAwait(false);
        if (plazoTransferenciaRes.EsFallo)
        {
            return plazoTransferenciaRes.Error;
        }

        var plazoDiasTermino = plazoTransferenciaRes.Valor;
        var feriados = await _bloqueos.ListarFeriadosVigentes(
            tx,
            fechaOperativa.Value,
            fechaOperativa.Value.AddDays(plazoDiasTermino * 4 + 14),
            ct).ConfigureAwait(false);
        var fechaLimiteRes = BloqueoAhorro.CalcularVencimientoTrasladoBce(fechaOperativa.Value, plazoDiasTermino, feriados);
        if (fechaLimiteRes.EsFallo)
        {
            return fechaLimiteRes.Error;
        }

        var montoCentavos = comando.MontoCentavos
            ?? (bloqueo.Valor.Centavos > 0 ? bloqueo.Valor.Centavos : cuenta.SaldoContable.Centavos);
        if (montoCentavos <= 0 || montoCentavos > CuentaAhorro.MontoMaximoCentavos)
        {
            return Error.Funcional("E-AHO-MONTO-INVALIDO", "El monto del traslado a la cuenta única del BCE debe ser mayor que cero.");
        }

        if (bloqueo.Valor.Centavos > 0 && montoCentavos > bloqueo.Valor.Centavos)
        {
            return Error.Funcional(
                "E-AHO-MONTO-EXCEDE-RETENCION",
                "El monto del traslado no puede superar el valor retenido en la medida.");
        }

        var tipoTransaccionId = await _bloqueos
            .ObtenerTipoTransaccionIdPorCodigo(tx, CodigoTipoTransferencia, ct)
            .ConfigureAwait(false);
        if (tipoTransaccionId is null)
        {
            return Error.Tecnico(
                "E-TES-TIPO-NO-CONFIGURADO",
                $"No existe el tipo de transacción {CodigoTipoTransferencia} configurado en tes_tipo_transaccion.");
        }

        var montoTraslado = Dinero.DeCentavos(montoCentavos);
        var liberarBloqueoRes = bloqueo.Liberar(ordenLimpia, fechaOperativa.Value);
        if (liberarBloqueoRes.EsFallo)
        {
            return liberarBloqueoRes.Error;
        }

        if (bloqueo.Valor.Centavos > 0)
        {
            var liberarSaldoRes = cuenta.Liberar(bloqueo.Valor);
            if (liberarSaldoRes.EsFallo)
            {
                return liberarSaldoRes.Error;
            }
        }

        if (cuenta.Estado == EstadoCuentaAhorro.Bloqueada
            && bloqueo.Tipo == TipoBloqueoAhorro.Judicial
            && bloqueo.Valor.Centavos == 0)
        {
            var vigentes = await _bloqueos.ListarVigentesPorCuenta(tx, cuenta.CuentaAhorroId, ct).ConfigureAwait(false);
            var otrasInmovilizaciones = vigentes.Any(b =>
                b.BloqueoId != bloqueo.BloqueoId
                && b.Tipo == TipoBloqueoAhorro.Judicial
                && b.Valor.Centavos == 0);
            var levantarInmRes = cuenta.LevantarInmovilizacion(otrasInmovilizaciones);
            if (levantarInmRes.EsFallo)
            {
                return levantarInmRes.Error;
            }
        }

        var solicitudContab = new SolicitudContabilizacion(
            tipoTransaccionId.Value,
            montoTraslado,
            $"Traslado judicial a cuenta única del BCE · cuenta {cuenta.NumeroCuenta} · orden {ordenLimpia}",
            TurnoId: null,
            SocioId: cuenta.SocioId,
            DocumentoSoporte: ordenLimpia,
            FechaContable: fechaOperativa.Value);

        var contabRes = await _contabilizar.EjecutarEnTransaccion(tx, solicitudContab, ct).ConfigureAwait(false);
        if (contabRes.EsFallo)
        {
            return contabRes.Error;
        }

        var contab = contabRes.Valor;
        var debitoRes = cuenta.DebitarPorTrasladoJudicial(
            Guid.CreateVersion7(),
            contab.TransaccionId,
            componenteId,
            montoTraslado,
            fechaOperativa.Value);
        if (debitoRes.EsFallo)
        {
            return debitoRes.Error;
        }

        await _bloqueos.RegistrarTrasladoFondos(tx, bloqueo, cuenta, debitoRes.Valor, ct).ConfigureAwait(false);

        var (saldoBloqueadoDespues, saldoDisponibleDespues) = await _bloqueos
            .ObtenerDisponibilidadCuenta(tx, cuenta.CuentaAhorroId, ct)
            .ConfigureAwait(false);

        var fechaLimite = fechaLimiteRes.Valor;
        var avisoPlazo =
            $"Traslado a la cuenta única del BCE registrado con la orden {ordenLimpia}; plazo normativo máximo de {plazoDiasTermino} días término (calendario de la caja) hasta el {fechaLimite:yyyy-MM-dd}.";

        var dto = new TrasladoFondosJudicialDto(
            bloqueo.BloqueoId,
            cuenta.CuentaAhorroId,
            cuenta.NumeroCuenta,
            bloqueo.LevantamientoNumero!,
            montoTraslado.Centavos,
            debitoRes.Valor.MovimientoId,
            contab.TransaccionId,
            contab.Comprobante,
            contab.AsientoId,
            contab.NumeroAsiento,
            contab.FechaContable,
            fechaLimite,
            plazoDiasTermino,
            avisoPlazo,
            bloqueo.EstadoComoTexto(),
            cuenta.EstadoComoTexto(),
            cuenta.SaldoContable.Centavos,
            saldoBloqueadoDespues.Centavos,
            saldoDisponibleDespues.Centavos,
            archivoOficio?.ArchivoId,
            archivoOficio?.Huella,
            huellaSolicitud);

        return new SalidaComando<TrasladoFondosJudicialDto>(contab.TransaccionId.ToString("D", CultureInfo.InvariantCulture), dto);
    }

    private async Task<CuentaAhorro?> ResolverCuentaAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid? cuentaAhorroId,
        string? numeroCuenta,
        CancellationToken ct)
    {
        if (cuentaAhorroId is { } id && id != Guid.Empty)
        {
            return await _cuentas.ObtenerPorId(tx, id, ct).ConfigureAwait(false);
        }

        if (!string.IsNullOrWhiteSpace(numeroCuenta))
        {
            return await _cuentas.ObtenerPorNumeroCuenta(tx, numeroCuenta.Trim(), ct).ConfigureAwait(false);
        }

        return null;
    }

    private async Task<Resultado<ArchivoDigital?>> ArchivarOficioSiPresenteAsync(
        ITransaccionUnidadDeTrabajo tx,
        OficioDigitalEntrada? oficio,
        Guid actorId,
        Action<Guid> registrarArchivoGuardado,
        CancellationToken ct)
    {
        if (oficio is null)
        {
            return Resultado<ArchivoDigital?>.Exito(null);
        }

        if (oficio.PoliticaRetencionId == Guid.Empty)
        {
            return Error.Funcional("E-CMP-POLITICA-RETENCION", "La política de retención documental del oficio es obligatoria.");
        }

        var politicaExiste = await _bloqueos.PoliticaRetencionExiste(tx, oficio.PoliticaRetencionId, ct).ConfigureAwait(false);
        if (!politicaExiste)
        {
            return Error.Funcional("E-CMP-POLITICA-RETENCION", "La política de retención documental indicada no existe.");
        }

        var clasificacionRes = ArchivoDigital.ParsearClasificacion(oficio.Clasificacion);
        if (clasificacionRes.EsFallo)
        {
            return clasificacionRes.Error;
        }

        var tipoDoc = TipoDocumental.Evidencia;
        if (!string.IsNullOrWhiteSpace(oficio.TipoDocumental))
        {
            var tipoDocRes = ArchivoDigital.ParsearTipoDocumental(oficio.TipoDocumental);
            if (tipoDocRes.EsFallo)
            {
                return tipoDocRes.Error;
            }

            tipoDoc = tipoDocRes.Valor;
        }

        var archivoId = Guid.CreateVersion7();
        var archivoRes = ArchivoDigital.RegistrarDocumento(
            archivoId,
            oficio.NombreArchivo,
            tipoDoc,
            clasificacionRes.Valor,
            oficio.Contenido.Span,
            _reloj.GetUtcNow(),
            actorId,
            oficio.PoliticaRetencionId,
            oficio.ConservarHasta,
            oficio.HuellaSha256Esperada,
            oficio.TamanoBytesDeclarado);
        if (archivoRes.EsFallo)
        {
            return archivoRes.Error;
        }

        if (_almacen is not null)
        {
            await _almacen.Guardar(archivoId, oficio.Contenido, ct).ConfigureAwait(false);
            registrarArchivoGuardado(archivoId);
        }

        await _archivos.Insertar(tx, archivoRes.Valor, ct).ConfigureAwait(false);
        return Resultado<ArchivoDigital?>.Exito(archivoRes.Valor);
    }

    private async Task<Resultado<int>> ObtenerParametroEnteroAsync(
        string codigo,
        string unidadEsperada,
        DateOnly fechaOperativa,
        CancellationToken ct)
    {
        var parametro = await _parametrosVigentes.ObtenerVigente(codigo, fechaOperativa, ct).ConfigureAwait(false);
        if (parametro is null)
        {
            return Error.Tecnico(
                "E-REG-PARAMETRO-NO-CONFIGURADO",
                $"No existe un valor vigente configurado en reg_parametro_normativo para «{codigo}».");
        }

        if (!string.Equals(parametro.Unidad, unidadEsperada, StringComparison.Ordinal))
        {
            return Error.Tecnico(
                "E-REG-UNIDAD-PARAMETRO",
                $"El parámetro normativo «{codigo}» registra una unidad incompatible ({parametro.Unidad}).");
        }

        if (parametro.Valor <= 0 || parametro.Valor > int.MaxValue)
        {
            return Error.Tecnico(
                "E-REG-PARAMETRO-INVALIDO",
                $"El parámetro normativo «{codigo}» contiene un valor inválido ({parametro.Valor}).");
        }

        return (int)parametro.Valor;
    }

    private static Resultado<ModalidadMedida> ParsearModalidadOrden(string? tipoMedida) =>
        (tipoMedida?.Trim().ToUpperInvariant()) switch
        {
            "JUDICIAL" or "RETENCION_JUDICIAL" => ModalidadMedida.RetencionJudicial,
            "INMOVILIZAR" or "INMOVILIZAR_CUENTA" => ModalidadMedida.InmovilizacionCuenta,
            "RETENCION_PLA" or "UAFE" => ModalidadMedida.RetencionPlaUafe,
            _ => Error.Funcional(
                "E-AHO-TIPO-BLOQUEO",
                "El tipo de medida debe ser JUDICIAL, INMOVILIZAR_CUENTA o RETENCION_PLA."),
        };

    private static BloqueoAhorroDto MapearBloqueoDto(
        BloqueoAhorro bloqueo,
        CuentaAhorro cuenta,
        long montoOrdenadoCentavos,
        bool limitadoAlDisponible,
        string? avisoSaldoDisponible,
        long saldoBloqueadoVigenteCentavos,
        long saldoDisponibleVistaCentavos,
        int plazoEjecucionUafeHoras,
        int plazoVigenciaUafeDias,
        DateTimeOffset ahoraUtc,
        Guid? archivoOficioId,
        string? huellaOficio,
        string huellaSolicitud)
    {
        var vencimientoEjecucion = bloqueo.CalcularVencimientoEjecucionUafe(plazoEjecucionUafeHoras);
        var vencimientoVigencia = bloqueo.CalcularVencimientoVigenciaUafe(plazoVigenciaUafeDias);
        var vencidaSinRatificacion = bloqueo.EstaVencidaSinRatificacion(ahoraUtc, plazoVigenciaUafeDias);

        string? avisoVencimiento = null;
        if (vencidaSinRatificacion && vencimientoVigencia.HasValue)
        {
            avisoVencimiento =
                $"La retención UAFE ({bloqueo.OrdenNumero}) venció el {vencimientoVigencia.Value.ToUniversalTime():yyyy-MM-ddTHH:mm:ssZ} sin ratificación judicial; levantarla requiere acción del representante legal con su respaldo (levantamiento_numero).";
        }

        var modalidad = bloqueo.Tipo == TipoBloqueoAhorro.Judicial
            && bloqueo.Valor.Centavos == 0
            && cuenta.Estado == EstadoCuentaAhorro.Bloqueada
                ? ModalidadInmovilizacionCuenta
                : ModalidadRetencionMonto;

        return new BloqueoAhorroDto(
            bloqueo.BloqueoId,
            bloqueo.CuentaAhorroId ?? cuenta.CuentaAhorroId,
            cuenta.NumeroCuenta,
            bloqueo.TipoComoTexto(),
            modalidad,
            montoOrdenadoCentavos,
            bloqueo.Valor.Centavos,
            limitadoAlDisponible,
            avisoSaldoDisponible,
            bloqueo.Desde,
            bloqueo.Hasta,
            bloqueo.EstadoComoTexto(),
            bloqueo.OrdenNumero,
            bloqueo.OrdenAutoridad,
            bloqueo.OrdenRecibidaEnUtc,
            bloqueo.RatificacionNumero,
            bloqueo.LevantamientoNumero,
            cuenta.EstadoComoTexto(),
            cuenta.SaldoContable.Centavos,
            saldoBloqueadoVigenteCentavos,
            saldoDisponibleVistaCentavos,
            vencimientoEjecucion,
            vencimientoVigencia,
            vencidaSinRatificacion,
            avisoVencimiento,
            archivoOficioId,
            huellaOficio,
            huellaSolicitud);
    }

    private static RespuestaAplicacion<T> FalloDesdeError<T>(Error error) =>
        RespuestaAplicacion.Fallo<T>(error.Codigo, error.Mensaje, error.Tipo == TipoError.Tecnico);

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

    private static string CalcularHuellaAplicarOrden(AplicarOrdenJudicialComando comando) =>
        CalcularSha256Json(new
        {
            comando.CuentaAhorroId,
            NumeroCuenta = comando.NumeroCuenta?.Trim(),
            TipoMedida = comando.TipoMedida?.Trim().ToUpperInvariant(),
            comando.MontoCentavos,
            OrdenNumero = comando.OrdenNumero?.Trim(),
            OrdenAutoridad = comando.OrdenAutoridad?.Trim(),
            OrdenRecibidaEnUtc = comando.OrdenRecibidaEnUtc?.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture),
            Oficio = ProyectarHuellaArchivo(comando.OficioDigital),
        });

    private static string CalcularHuellaLevantarOrden(LevantarOrdenJudicialComando comando) =>
        CalcularSha256Json(new
        {
            comando.BloqueoId,
            LevantamientoNumero = comando.LevantamientoNumero?.Trim(),
            Oficio = ProyectarHuellaArchivo(comando.OficioDigital),
        });

    private static string CalcularHuellaRatificarOrden(RatificarOrdenUafeComando comando) =>
        CalcularSha256Json(new
        {
            comando.BloqueoId,
            RatificacionNumero = comando.RatificacionNumero?.Trim(),
            comando.NuevoMontoCentavos,
            Oficio = ProyectarHuellaArchivo(comando.OficioDigital),
        });

    private static string CalcularHuellaTrasladarFondos(TrasladarFondosOrdenJudicialComando comando) =>
        CalcularSha256Json(new
        {
            comando.BloqueoId,
            OrdenNumero = comando.OrdenNumero?.Trim(),
            comando.MontoCentavos,
            Oficio = ProyectarHuellaArchivo(comando.OficioDigital),
        });

    private static object? ProyectarHuellaArchivo(OficioDigitalEntrada? oficio) =>
        oficio is null
            ? null
            : new
            {
                NombreArchivo = oficio.NombreArchivo?.Trim(),
                Clasificacion = oficio.Clasificacion?.Trim().ToUpperInvariant(),
                oficio.PoliticaRetencionId,
                Sha256 = Convert.ToHexStringLower(SHA256.HashData(oficio.Contenido.Span)),
            };

    private static string CalcularSha256Json(object carga)
    {
        var json = JsonSerializer.Serialize(carga);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(json)));
    }

    private enum ModalidadMedida
    {
        RetencionJudicial,
        InmovilizacionCuenta,
        RetencionPlaUafe,
    }

    private abstract class EstrategiaConArchivo<T>(
        ServicioAplicarOrdenJudicialACuenta propietario,
        Guid comandoId,
        string operacion,
        Guid actorId,
        string huellaSolicitud) : IEstrategiaComandoIdempotente<T>
    {
        protected ServicioAplicarOrdenJudicialACuenta Propietario { get; } = propietario;

        protected Guid ActorId { get; } = actorId;

        protected string HuellaSolicitud { get; } = huellaSolicitud;

        public List<Guid> ArchivosGuardados { get; } = [];

        public Guid ComandoId => comandoId;

        public string Operacion => operacion;

        public string EntidadTabla => TablaBloqueoAhorro;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => Propietario.AutorizarActorEnTransaccionAsync(tx, ActorId, ct);

        public abstract Task<Resultado<SalidaComando<T>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default);

        public abstract Resultado<T> ResolverIdempotencia(ComandoProcesado existente);

        protected Resultado<T> ValidarHuellaIdempotencia(T previo, string huellaPrevia) =>
            string.Equals(huellaPrevia, HuellaSolicitud, StringComparison.Ordinal)
                ? previo
                : Error.Funcional(
                    "E-COM-IDEMPOTENCIA-CONFLICTO",
                    "El identificador del comando ya fue utilizado con una solicitud distinta.");
    }

    private sealed class EstrategiaAplicarOrden(
        ServicioAplicarOrdenJudicialACuenta propietario,
        AplicarOrdenJudicialComando comando,
        Guid actorId,
        string huellaSolicitud)
        : EstrategiaConArchivo<BloqueoAhorroDto>(propietario, comando.ComandoId, OperacionAplicarOrden, actorId, huellaSolicitud)
    {
        public override Task<Resultado<SalidaComando<BloqueoAhorroDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            Propietario.EjecutarAplicarOrdenEnTransaccionAsync(
                transaccion,
                comando,
                ActorId,
                HuellaSolicitud,
                id => ArchivosGuardados.Add(id),
                ct);

        public override Resultado<BloqueoAhorroDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            ArgumentNullException.ThrowIfNull(existente);
            var previo = existente.Como<BloqueoAhorroDto>();
            return ValidarHuellaIdempotencia(previo, previo.HuellaSolicitud);
        }
    }

    private sealed class EstrategiaLevantarOrden(
        ServicioAplicarOrdenJudicialACuenta propietario,
        LevantarOrdenJudicialComando comando,
        Guid actorId,
        string huellaSolicitud)
        : EstrategiaConArchivo<BloqueoAhorroDto>(propietario, comando.ComandoId, OperacionLevantarOrden, actorId, huellaSolicitud)
    {
        public override Task<Resultado<SalidaComando<BloqueoAhorroDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            Propietario.EjecutarLevantarOrdenEnTransaccionAsync(
                transaccion,
                comando,
                ActorId,
                HuellaSolicitud,
                id => ArchivosGuardados.Add(id),
                ct);

        public override Resultado<BloqueoAhorroDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            ArgumentNullException.ThrowIfNull(existente);
            var previo = existente.Como<BloqueoAhorroDto>();
            return ValidarHuellaIdempotencia(previo, previo.HuellaSolicitud);
        }
    }

    private sealed class EstrategiaRatificarOrden(
        ServicioAplicarOrdenJudicialACuenta propietario,
        RatificarOrdenUafeComando comando,
        Guid actorId,
        string huellaSolicitud)
        : EstrategiaConArchivo<BloqueoAhorroDto>(propietario, comando.ComandoId, OperacionRatificarOrden, actorId, huellaSolicitud)
    {
        public override Task<Resultado<SalidaComando<BloqueoAhorroDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            Propietario.EjecutarRatificarOrdenEnTransaccionAsync(
                transaccion,
                comando,
                ActorId,
                HuellaSolicitud,
                id => ArchivosGuardados.Add(id),
                ct);

        public override Resultado<BloqueoAhorroDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            ArgumentNullException.ThrowIfNull(existente);
            var previo = existente.Como<BloqueoAhorroDto>();
            return ValidarHuellaIdempotencia(previo, previo.HuellaSolicitud);
        }
    }

    private sealed class EstrategiaTrasladarFondos(
        ServicioAplicarOrdenJudicialACuenta propietario,
        TrasladarFondosOrdenJudicialComando comando,
        Guid actorId,
        string huellaSolicitud)
        : EstrategiaConArchivo<TrasladoFondosJudicialDto>(propietario, comando.ComandoId, OperacionTrasladarFondos, actorId, huellaSolicitud)
    {
        public override Task<Resultado<SalidaComando<TrasladoFondosJudicialDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            Propietario.EjecutarTrasladarFondosEnTransaccionAsync(
                transaccion,
                comando,
                ActorId,
                HuellaSolicitud,
                id => ArchivosGuardados.Add(id),
                ct);

        public override Resultado<TrasladoFondosJudicialDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            ArgumentNullException.ThrowIfNull(existente);
            var previo = existente.Como<TrasladoFondosJudicialDto>();
            return ValidarHuellaIdempotencia(previo, previo.HuellaSolicitud);
        }
    }
}
