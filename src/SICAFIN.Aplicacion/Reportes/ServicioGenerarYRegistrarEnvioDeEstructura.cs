using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Aplicacion.Puertos.Reportes;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Contabilidad;
using SICAFIN.Dominio.Reportes;


namespace SICAFIN.Aplicacion.Reportes;

/// <summary>Comando idempotente para generar y cuadrar una estructura regulatoria sin envío automático.</summary>
public sealed record PrepararEstructuraComando(
    Guid ComandoId,
    Guid PeriodoContableId,
    string CodigoEstructura,
    bool EsCargaInicial = false,
    Guid? ReemplazaEmisionId = null,
    IReadOnlyDictionary<Guid, long>? ValoresReportadosPorRegla = null);

/// <summary>Comando idempotente para registrar el envío manual de una estructura al portal del ente.</summary>
public sealed record RegistrarEnvioEstructuraComando(
    Guid ComandoId,
    Guid ReporteEmitidoId,
    DateTimeOffset? FechaEnvioUtc = null);

/// <summary>Comando idempotente para registrar el acuse (aceptado o rechazado) emitido por el portal del ente.</summary>
public sealed record RegistrarAcuseEstructuraComando(
    Guid ComandoId,
    Guid ReporteEmitidoId,
    bool Aceptado,
    string AcuseRecibo,
    Guid? AcuseArchivoId = null);

/// <summary>Resultado de una regla de cuadre evaluada al generar la estructura.</summary>
public sealed record ResultadoCuadreEstructuraDto(
    Guid ReglaCuadreId,
    string Descripcion,
    long ValorEstructuraCentavos,
    long ValorContableCentavos,
    long DiferenciaCentavos,
    long ToleranciaCentavos,
    string Resultado);

/// <summary>Proyección de salida al preparar (generar y cuadrar) una estructura regulatoria.</summary>
public sealed record EstructuraPreparadaDto(
    Guid ReporteEmitidoId,
    Guid EstructuraId,
    string CodigoEstructura,
    string VersionManual,
    Guid PeriodoContableId,
    DateOnly FechaCorte,
    DateOnly? FechaLimite,
    int Version,
    Guid? ReemplazaEmisionId,
    string Estado,
    bool Validado,
    string? NombreArchivo,
    string? ContenidoBase64,
    string? HuellaSha256,
    IReadOnlyList<ResultadoCuadreEstructuraDto> Cuadres,
    IReadOnlyList<ResultadoCuadreEstructuraDto> Diferencias);

/// <summary>Proyección de salida al registrar envío manual o acuse de una estructura regulatoria.</summary>
public sealed record EnvioEstructuraDto(
    Guid ReporteEmitidoId,
    Guid EstructuraId,
    string CodigoEstructura,
    Guid PeriodoContableId,
    DateOnly FechaCorte,
    int Version,
    string EstadoEmision,
    string EstadoPeriodoContable,
    DateTimeOffset? EnviadoUtc,
    string? AcuseRecibo);

/// <summary>
/// Caso de uso Generar estructura y registrar su envío manual (<c>JPRF Art. 316.2</c>):
/// genera localmente las estructuras B11/D01/S01/C01/C02/OF01 (cero conexión directa a SEPS/UAFE/registros crediticios),
/// valida la ecuación contable previa para B11, evalúa las reglas de cuadre contra contabilidad, verifica la cadena de
/// dependencias (<c>C02 -> C01 -> B11</c>, <c>D01/S01 -> B11</c>) al registrar el envío manual, registra el acuse y
/// actualiza <c>con_periodo_contable</c> (<c>B11_VALIDADO</c> y <c>REPORTES_ENVIADOS</c>).
/// </summary>
public sealed class ServicioGenerarYRegistrarEnvioDeEstructura(
    EjecutorComandoIdempotente ejecutor,
    IReportesEIndicadoresRepositorio repositorio,
    ISesion sesion,
    ISesionUsuarioRepositorio sesiones,
    TimeProvider reloj)
{
    /// <summary>Permiso funcional requerido para generar y registrar envíos de estructuras.</summary>
    public const string PermisoGenerarYRegistrarEnvio = "d10.generar_estructura_y_registrar_su_envio_manual";

    private const string TablaReporte = "rep_reporte_emitido";
    private const string OperacionPreparar = "D10.PrepararEstructura";
    private const string OperacionRegistrarEnvio = "D10.RegistrarEnvioEstructura";
    private const string OperacionRegistrarAcuse = "D10.RegistrarAcuseEstructura";

    /// <summary>Genera el archivo de la estructura y ejecuta los cuadres contables (sin enviar a ningún ente).</summary>
    public Task<RespuestaAplicacion<EstructuraPreparadaDto>> PrepararEstructura(
        PrepararEstructuraComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (ValidarSesionYComando(comando.ComandoId, out var actorId) is { } fallo)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<EstructuraPreparadaDto>(fallo));
        }

        return ejecutor.EjecutarParaServicio(
            comando.ComandoId,
            OperacionPreparar,
            TablaReporte,
            (tx, token) => PrepararEnTxAsync(tx, comando, actorId, token),
            autorizar: (tx, token) => AutorizarAsync(tx, actorId, token),
            ct: ct);
    }

    /// <summary>Registra la fecha de subida manual del archivo al portal del ente (<c>VALIDADO -> ENVIADO</c>).</summary>
    public Task<RespuestaAplicacion<EnvioEstructuraDto>> RegistrarEnvio(
        RegistrarEnvioEstructuraComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (ValidarSesionYComando(comando.ComandoId, out var actorId) is { } fallo)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<EnvioEstructuraDto>(fallo));
        }

        return ejecutor.EjecutarParaServicio(
            comando.ComandoId,
            OperacionRegistrarEnvio,
            TablaReporte,
            (tx, token) => RegistrarEnvioEnTxAsync(tx, comando, actorId, token),
            autorizar: (tx, token) => AutorizarAsync(tx, actorId, token),
            ct: ct);
    }

    /// <summary>Registra el acuse del ente (<c>ACEPTADO</c> o <c>RECHAZADO</c>) y actualiza el período contable.</summary>
    public Task<RespuestaAplicacion<EnvioEstructuraDto>> RegistrarAcuse(
        RegistrarAcuseEstructuraComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (ValidarSesionYComando(comando.ComandoId, out var actorId) is { } fallo)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<EnvioEstructuraDto>(fallo));
        }

        return ejecutor.EjecutarParaServicio(
            comando.ComandoId,
            OperacionRegistrarAcuse,
            TablaReporte,
            (tx, token) => RegistrarAcuseEnTxAsync(tx, comando, actorId, token),
            autorizar: (tx, token) => AutorizarAsync(tx, actorId, token),
            ct: ct);
    }

    private ErrorAplicacion? ValidarSesionYComando(Guid comandoId, out Guid actorId)
    {
        if (!sesion.Autenticada || sesion.UsuarioId is not { } id || id == Guid.Empty)
        {
            actorId = Guid.Empty;
            return ErrorAplicacion.Funcional(
                "E-SEG-SESION",
                "Debe iniciar sesión para generar estructuras o registrar su envío manual.");
        }

        if (comandoId == Guid.Empty || comandoId.Version != 7)
        {
            actorId = Guid.Empty;
            return ErrorAplicacion.Funcional(
                "E-COM-COMANDO-ID",
                "El identificador del comando debe ser un UUID versión 7.");
        }

        actorId = id;
        return null;
    }

    private async Task<Resultado> AutorizarAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        CancellationToken ct)
    {
        if (sesion.EsSistema)
        {
            return Resultado.Exito();
        }

        var rolesYPermisos = await sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        if (!rolesYPermisos.Permisos.Contains(PermisoGenerarYRegistrarEnvio, StringComparer.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-PERMISO-DENEGADO",
                $"El usuario no cuenta con el permiso {PermisoGenerarYRegistrarEnvio}.");
        }

        return Resultado.Exito();
    }

    private async Task<Resultado<SalidaComando<EstructuraPreparadaDto>>> PrepararEnTxAsync(
        ITransaccionUnidadDeTrabajo tx,
        PrepararEstructuraComando comando,
        Guid actorId,
        CancellationToken ct)
    {
        var auth = await AutorizarAsync(tx, actorId, ct).ConfigureAwait(false);
        if (auth.EsFallo)
        {
            return auth.Error;
        }

        if (string.IsNullOrWhiteSpace(comando.CodigoEstructura))
        {
            return Error.Funcional("E-REP-EST-CODIGO", "Seleccione el código de la estructura regulatoria.");
        }

        var periodo = await repositorio.ObtenerPeriodoPorId(tx, comando.PeriodoContableId, ct).ConfigureAwait(false);
        if (periodo is null)
        {
            return Error.Funcional("E-CON-008", "El período contable indicado no existe.");
        }

        if (string.Equals(periodo.Estado, "ABIERTO", StringComparison.OrdinalIgnoreCase))
        {
            return Error.Funcional(
                "E-REP-PERIODO-ABIERTO",
                "El período contable debe estar cerrado antes de generar estructuras regulatorias.");
        }

        var codigo = comando.CodigoEstructura.Trim().ToUpperInvariant();
        var estructura = await repositorio.ObtenerEstructuraVigentePorCodigo(tx, codigo, periodo.FechaCorte, ct)
            .ConfigureAwait(false);
        if (estructura is null)
        {
            return Error.Funcional(
                "E-REP-EST-NO-CONFIGURADA",
                $"No existe una versión vigente configurada para la estructura {codigo} al corte {periodo.FechaCorte:yyyy-MM-dd}.");
        }

        // (HU023): antes de generar el balance B11 verifica que Activos = Pasivos + Patrimonio (Resultado).
        if (string.Equals(estructura.Codigo, "B11", StringComparison.OrdinalIgnoreCase))
        {
            var totales = await repositorio.ObtenerTotalesBalancePeriodo(tx, periodo.PeriodoContableId, ct)
                .ConfigureAwait(false);
            var validacionBalance = ValidadorCuadreContable.ValidarEcuacionBalance(
                totales.ActivoCentavos,
                totales.PasivoCentavos,
                totales.PatrimonioCentavos,
                totales.ResultadoEjercicioCentavos);
            if (validacionBalance.EsFallo)
            {
                return Error.Funcional(
                    "E-REP-B11-DESCUADRE",
                    $"No se genera el balance B11 porque el balance general no cuadra: {validacionBalance.Error.Mensaje}");
            }
        }

        var version = 1;
        Guid? reemplazaEmisionId = null;
        if (comando.ReemplazaEmisionId is { } anteriorId && anteriorId != Guid.Empty)
        {
            var anterior = await repositorio.ObtenerReporteEmitidoPorId(tx, anteriorId, ct).ConfigureAwait(false);
            if (anterior is null)
            {
                return Error.Funcional("E-REP-NO-ENCONTRADO", "La emisión anterior a reemplazar no existe.");
            }

            var reemplazable = anterior.VerificarReemplazable();
            if (reemplazable.EsFallo)
            {
                return reemplazable.Error;
            }

            if (anterior.EstructuraId != estructura.EstructuraId || anterior.FechaCorte != periodo.FechaCorte)
            {
                return Error.Funcional(
                    "E-REP-008",
                    "El reemplazo debe corresponder a la misma estructura y al mismo corte.");
            }

            reemplazaEmisionId = anterior.ReporteEmitidoId;
            version = checked(anterior.Version + 1);
        }

        var obligacion = await repositorio.ObtenerObligacionParaEstructura(tx, estructura.EstructuraId, periodo, ct)
            .ConfigureAwait(false);
        var reglas = await repositorio.ListarReglasCuadre(tx, estructura.EstructuraId, ct).ConfigureAwait(false);
        var saldos = await repositorio.ObtenerSaldosCierrePeriodo(tx, periodo.PeriodoContableId, ct).ConfigureAwait(false);

        var emisionRes = ReporteEmitido.CrearEstructura(
            estructura.EstructuraId,
            periodo.PeriodoContableId,
            periodo.FechaCorte,
            actorId,
            reloj.GetUtcNow(),
            registros: Math.Max(reglas.Count, saldos.Count),
            esCargaInicial: comando.EsCargaInicial,
            reemplazaEmisionId: reemplazaEmisionId,
            version: version,
            obligacionId: obligacion?.ObligacionId);
        if (emisionRes.EsFallo)
        {
            return emisionRes.Error;
        }

        var emision = emisionRes.Valor;
        await repositorio.InsertarReporteEmitido(tx, emision, ct).ConfigureAwait(false);

        var cuadres = new List<ResultadoCuadreEstructuraDto>(reglas.Count);
        var diferencias = new List<ResultadoCuadreEstructuraDto>();
        var numLinea = 1;

        foreach (var regla in reglas)
        {
            var valorContable = await repositorio.ObtenerSaldoContableCuentaEnPeriodo(
                tx,
                periodo.PeriodoContableId,
                regla.CuentaContableId,
                ct).ConfigureAwait(false);

            long valorReportado;
            if (comando.ValoresReportadosPorRegla is not null
                && comando.ValoresReportadosPorRegla.TryGetValue(regla.ReglaCuadreId, out var overrideValor))
            {
                valorReportado = overrideValor;
            }
            else
            {
                valorReportado = await repositorio.CalcularValorOperativoParaRegla(
                    tx,
                    estructura.Codigo,
                    regla,
                    periodo.PeriodoContableId,
                    ct).ConfigureAwait(false);
            }

            var lineaRes = LineaReporteEmitido.CrearCuadre(
                emision.ReporteEmitidoId,
                numLinea++,
                regla.ReglaCuadreId,
                valorReportado,
                valorContable,
                regla.ToleranciaCentavos);
            if (lineaRes.EsFallo)
            {
                return lineaRes.Error;
            }

            var linea = lineaRes.Valor;
            var addRes = emision.AgregarRenglon(linea);
            if (addRes.EsFallo)
            {
                return addRes.Error;
            }

            await repositorio.InsertarLineaReporteEmitido(tx, linea, ct).ConfigureAwait(false);

            var cuadreDto = new ResultadoCuadreEstructuraDto(
                regla.ReglaCuadreId,
                regla.Descripcion,
                linea.ValorCentavos,
                linea.ValorContableCentavos ?? 0L,
                linea.DiferenciaCentavos,
                regla.ToleranciaCentavos,
                linea.ResultadoComoTexto() ?? "NO_CUADRA");
            cuadres.Add(cuadreDto);
            if (linea.ResultadoCuadre == ResultadoCuadreLinea.NoCuadra)
            {
                diferencias.Add(cuadreDto);
            }
        }

        string? nombreArchivo = null;
        string? contenidoBase64 = null;
        string? huellaSha256 = null;
        var validado = false;

        if (diferencias.Count == 0)
        {
            var valRes = emision.Validar();
            if (valRes.EsFallo)
            {
                return valRes.Error;
            }

            await repositorio.ActualizarEstadoValidado(tx, emision.ReporteEmitidoId, ct).ConfigureAwait(false);
            validado = true;

            (nombreArchivo, contenidoBase64, huellaSha256) = GenerarArchivoLocalEstructura(
                estructura,
                periodo.FechaCorte,
                emision.Version,
                cuadres);
        }

        var dto = new EstructuraPreparadaDto(
            emision.ReporteEmitidoId,
            estructura.EstructuraId,
            estructura.Codigo,
            estructura.VersionManual,
            periodo.PeriodoContableId,
            periodo.FechaCorte,
            obligacion?.FechaLimiteCalculada,
            emision.Version,
            emision.ReemplazaEmisionId,
            emision.EstadoComoTexto(),
            validado,
            nombreArchivo,
            contenidoBase64,
            huellaSha256,
            cuadres,
            diferencias);

        return new SalidaComando<EstructuraPreparadaDto>(dto.ReporteEmitidoId.ToString("D"), dto);
    }

    private async Task<Resultado<SalidaComando<EnvioEstructuraDto>>> RegistrarEnvioEnTxAsync(
        ITransaccionUnidadDeTrabajo tx,
        RegistrarEnvioEstructuraComando comando,
        Guid actorId,
        CancellationToken ct)
    {
        var auth = await AutorizarAsync(tx, actorId, ct).ConfigureAwait(false);
        if (auth.EsFallo)
        {
            return auth.Error;
        }

        var emision = await repositorio.ObtenerReporteEmitidoPorId(tx, comando.ReporteEmitidoId, ct).ConfigureAwait(false);
        if (emision is null)
        {
            return Error.Funcional("E-REP-NO-ENCONTRADO", "La emisión de estructura indicada no existe.");
        }

        if (emision.Tipo != TipoReporteEmitido.Estructura || emision.EstructuraId is not { } estructuraId)
        {
            return Error.Funcional("E-REP-004", "La emisión indicada no corresponde a una estructura regulatoria.");
        }

        var estructura = await repositorio.ObtenerEstructuraPorId(tx, estructuraId, ct).ConfigureAwait(false);
        if (estructura is null)
        {
            return Error.Funcional("E-REP-EST-NO-CONFIGURADA", "La estructura regulatoria asociada no existe.");
        }

        var dependenciaAceptada = true;
        if (estructura.RequiereEstructuraId is { } requeridaId)
        {
            dependenciaAceptada = await repositorio.ExisteEstructuraAceptadaEnCorte(
                tx,
                requeridaId,
                emision.FechaCorte,
                ct).ConfigureAwait(false);
        }

        var enviadoUtc = (comando.FechaEnvioUtc ?? reloj.GetUtcNow()).ToUniversalTime();
        var envioRes = emision.RegistrarEnvio(enviadoUtc, dependenciaAceptada);
        if (envioRes.EsFallo)
        {
            return envioRes.Error;
        }

        await repositorio.ActualizarEnvioReporteEmitido(tx, emision.ReporteEmitidoId, enviadoUtc, ct).ConfigureAwait(false);

        var periodo = await repositorio.ObtenerPeriodoPorId(tx, emision.PeriodoContableId, ct).ConfigureAwait(false);
        var dto = new EnvioEstructuraDto(
            emision.ReporteEmitidoId,
            estructura.EstructuraId,
            estructura.Codigo,
            emision.PeriodoContableId,
            emision.FechaCorte,
            emision.Version,
            emision.EstadoComoTexto(),
            periodo?.Estado ?? string.Empty,
            emision.EnviadoUtc,
            emision.AcuseRecibo);

        return new SalidaComando<EnvioEstructuraDto>(dto.ReporteEmitidoId.ToString("D"), dto);
    }

    private async Task<Resultado<SalidaComando<EnvioEstructuraDto>>> RegistrarAcuseEnTxAsync(
        ITransaccionUnidadDeTrabajo tx,
        RegistrarAcuseEstructuraComando comando,
        Guid actorId,
        CancellationToken ct)
    {
        var auth = await AutorizarAsync(tx, actorId, ct).ConfigureAwait(false);
        if (auth.EsFallo)
        {
            return auth.Error;
        }

        var emision = await repositorio.ObtenerReporteEmitidoPorId(tx, comando.ReporteEmitidoId, ct).ConfigureAwait(false);
        if (emision is null)
        {
            return Error.Funcional("E-REP-NO-ENCONTRADO", "La emisión de estructura indicada no existe.");
        }

        if (emision.Tipo != TipoReporteEmitido.Estructura || emision.EstructuraId is not { } estructuraId)
        {
            return Error.Funcional("E-REP-004", "La emisión indicada no corresponde a una estructura regulatoria.");
        }

        var estructura = await repositorio.ObtenerEstructuraPorId(tx, estructuraId, ct).ConfigureAwait(false);
        if (estructura is null)
        {
            return Error.Funcional("E-REP-EST-NO-CONFIGURADA", "La estructura regulatoria asociada no existe.");
        }

        var acuseRes = emision.RegistrarAcuse(comando.Aceptado, comando.AcuseRecibo, comando.AcuseArchivoId);
        if (acuseRes.EsFallo)
        {
            return acuseRes.Error;
        }

        await repositorio.ActualizarAcuseReporteEmitido(
            tx,
            emision.ReporteEmitidoId,
            emision.EstadoComoTexto(),
            emision.AcuseRecibo!,
            emision.AcuseArchivoId,
            ct).ConfigureAwait(false);

        var periodo = await repositorio.ObtenerPeriodoPorId(tx, emision.PeriodoContableId, ct).ConfigureAwait(false);
        var estadoPeriodo = periodo?.Estado ?? string.Empty;

        if (comando.Aceptado && periodo is not null)
        {
            if (string.Equals(estructura.Codigo, "B11", StringComparison.OrdinalIgnoreCase)
                && string.Equals(estadoPeriodo, "CERRADO", StringComparison.OrdinalIgnoreCase))
            {
                await repositorio.ActualizarEstadoPeriodo(
                    tx,
                    periodo.PeriodoContableId,
                    "B11_VALIDADO",
                    reloj.GetUtcNow(),
                    ct).ConfigureAwait(false);
                estadoPeriodo = "B11_VALIDADO";
            }

            if (string.Equals(estadoPeriodo, "B11_VALIDADO", StringComparison.OrdinalIgnoreCase))
            {
                var pendientes = await repositorio.ContarEstructurasObligatoriasSinAceptar(
                    tx,
                    periodo.PeriodoContableId,
                    emision.FechaCorte,
                    ct).ConfigureAwait(false);
                if (pendientes == 0)
                {
                    await repositorio.ActualizarEstadoPeriodo(
                        tx,
                        periodo.PeriodoContableId,
                        "REPORTES_ENVIADOS",
                        fechaValidacionB11Utc: null,
                        ct).ConfigureAwait(false);
                    estadoPeriodo = "REPORTES_ENVIADOS";
                }
            }
        }

        var dto = new EnvioEstructuraDto(
            emision.ReporteEmitidoId,
            estructura.EstructuraId,
            estructura.Codigo,
            emision.PeriodoContableId,
            emision.FechaCorte,
            emision.Version,
            emision.EstadoComoTexto(),
            estadoPeriodo,
            emision.EnviadoUtc,
            emision.AcuseRecibo);

        return new SalidaComando<EnvioEstructuraDto>(dto.ReporteEmitidoId.ToString("D"), dto);
    }

    private static (string NombreArchivo, string ContenidoBase64, string HuellaSha256) GenerarArchivoLocalEstructura(
        EstructuraReporte estructura,
        DateOnly fechaCorte,
        int version,
        IReadOnlyList<ResultadoCuadreEstructuraDto> cuadres)
    {
        // generación estrictamente local en memoria; cero conexión de red hacia SEPS/UAFE/SRI.
        var fechaEtiqueta = fechaCorte.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture);
        var extension = estructura.Formato == FormatoEstructuraReporte.XmlUafe ? ".xml" : ".txt";
        var nombreArchivo = $"{estructura.Codigo}_{fechaEtiqueta}_v{version}{extension}";

        var sb = new StringBuilder();
        sb.AppendLine(string.Create(
            CultureInfo.InvariantCulture,
            $"ESTRUCTURA|{estructura.Codigo}|VERSION_MANUAL|{estructura.VersionManual}|CORTE|{fechaCorte:yyyy-MM-dd}|VERSION|{version}"));
        foreach (var c in cuadres)
        {
            sb.AppendLine(string.Create(
                CultureInfo.InvariantCulture,
                $"CUADRE|{c.ReglaCuadreId:D}|{c.ValorEstructuraCentavos}|{c.ValorContableCentavos}|{c.DiferenciaCentavos}|{c.Resultado}"));
        }

        var bytes = Encoding.UTF8.GetBytes(sb.ToString());
        var hash = Convert.ToHexString(SHA256.HashData(bytes));
        return (nombreArchivo, Convert.ToBase64String(bytes), hash);
    }
}
