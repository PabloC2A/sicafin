using System.Globalization;
using Google.Protobuf;
using Grpc.Core;
using Microsoft.AspNetCore.RateLimiting;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Reportes;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Reportes;
using SICAFIN.Servicio.Host;
using OtroReporteSolicitudApp = SICAFIN.Aplicacion.Reportes.ConsultarOtroReporteContableSolicitud;
using OtroReporteSolicitudProto = SICAFIN.Contratos.Reportes.ConsultarOtroReporteContableSolicitud;
using ReporteBasicoSolicitudApp = SICAFIN.Aplicacion.Reportes.ConsultarReporteContableBasicoSolicitud;
using ReporteBasicoSolicitudProto = SICAFIN.Contratos.Reportes.ConsultarReporteContableBasicoSolicitud;

namespace SICAFIN.Servicio.Modulos.Reportes;

/// <summary>Adaptador gRPC del módulo de reportes e indicadores.</summary>
[EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
public sealed partial class ReportesEIndicadoresGrpc(
    ServicioConsultarOtrosReportesContables otrosReportes,
    ServicioConsultarReportesContablesBasicos reportesBasicos,
    ServicioEmitirEstadosFinancieros estadosFinancieros,
    ServicioConfigurarEstructurasDeReporte configurarEstructuras,
    ServicioGenerarYRegistrarEnvioDeEstructura envioEstructuras,
    ServicioListarEmisionesFinancieras? listadoEmisiones = null)
    : ServicioReportesEIndicadores.ServicioReportesEIndicadoresBase
{
    /// <inheritdoc />
    public override async Task<ConsultarOtroReporteContableRespuesta> ConsultarOtroReporteContable(
        OtroReporteSolicitudProto request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        var tipo = ParsearTipoOtroReporte(request.TipoReporte);
        if (tipo is null)
        {
            return new ConsultarOtroReporteContableRespuesta
            {
                Exito = false,
                Error = CrearError("E-REP-TIPO", "Seleccione un tipo de reporte contable operativo válido.", TipoError.Funcional),
            };
        }

        if (!IntentarParsearFechaOpcional(request.FechaDesde, out var fechaDesde)
            || !IntentarParsearFechaOpcional(request.FechaCorte, out var fechaCorte))
        {
            return new ConsultarOtroReporteContableRespuesta
            {
                Exito = false,
                Error = CrearError("E-REP-FECHA", "Las fechas deben usar el formato AAAA-MM-DD.", TipoError.Funcional),
            };
        }

        if (!IntentarParsearGuidOpcional(request.EjercicioId, out var ejercicioId))
        {
            return new ConsultarOtroReporteContableRespuesta
            {
                Exito = false,
                Error = CrearError("E-REP-EJERCICIO", "El identificador del ejercicio fiscal no es un UUID válido.", TipoError.Funcional),
            };
        }

        if (!IntentarParsearFormatoOpcional(request.FormatoExportacion, out var formato))
        {
            return new ConsultarOtroReporteContableRespuesta
            {
                Exito = false,
                Error = CrearError("E-REP-FORMATO", "El formato de exportación debe ser PDF o EXCEL.", TipoError.Funcional),
            };
        }

        var res = await otrosReportes.ConsultarReporte(
            new OtroReporteSolicitudApp(
                tipo.Value,
                fechaDesde,
                fechaCorte,
                request.GruposContables.Count > 0 ? [.. request.GruposContables] : null,
                ejercicioId,
                formato),
            context.CancellationToken).ConfigureAwait(false);

        if (res.EsFallo)
        {
            return new ConsultarOtroReporteContableRespuesta { Exito = false, Error = MapearError(res.Error) };
        }

        var salida = new ConsultarOtroReporteContableRespuesta
        {
            Exito = true,
            Tabla = MapearTabla(res.Datos!.Tabla),
        };
        if (res.Datos.ArchivoExportado is { } archivo)
        {
            salida.Archivo = MapearArchivo(archivo);
        }

        return salida;
    }

    /// <inheritdoc />
    public override async Task<ConsultarReporteContableBasicoRespuesta> ConsultarReporteContableBasico(
        ReporteBasicoSolicitudProto request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        var tipo = ParsearTipoReporteBasico(request.TipoReporte);
        if (tipo is null)
        {
            return new ConsultarReporteContableBasicoRespuesta
            {
                Exito = false,
                Error = CrearError("E-REP-TIPO", "Seleccione un tipo de reporte contable básico válido.", TipoError.Funcional),
            };
        }

        if (!DateOnly.TryParseExact(request.FechaCorte?.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var fechaCorte))
        {
            return new ConsultarReporteContableBasicoRespuesta
            {
                Exito = false,
                Error = CrearError("E-REP-FECHA-CORTE", "La fecha de corte debe usar el formato AAAA-MM-DD.", TipoError.Funcional),
            };
        }

        if (!IntentarParsearFechaOpcional(request.FechaDesde, out var fechaDesde))
        {
            return new ConsultarReporteContableBasicoRespuesta
            {
                Exito = false,
                Error = CrearError("E-REP-FECHA-DESDE", "La fecha inicial debe usar el formato AAAA-MM-DD.", TipoError.Funcional),
            };
        }

        if (!IntentarParsearGuidOpcional(request.CuentaContableId, out var cuentaId))
        {
            return new ConsultarReporteContableBasicoRespuesta
            {
                Exito = false,
                Error = CrearError("E-REP-CUENTA", "La cuenta contable indicada no es un UUID válido.", TipoError.Funcional),
            };
        }

        if (!IntentarParsearFormatoOpcional(request.FormatoExportacion, out var formato))
        {
            return new ConsultarReporteContableBasicoRespuesta
            {
                Exito = false,
                Error = CrearError("E-REP-FORMATO", "El formato de exportación debe ser PDF o EXCEL.", TipoError.Funcional),
            };
        }

        int? nivel = request.HasNivelDetalle ? request.NivelDetalle : null;
        var res = await reportesBasicos.ConsultarReporteBasico(
            new ReporteBasicoSolicitudApp(
                tipo.Value,
                fechaCorte,
                nivel,
                fechaDesde,
                cuentaId,
                formato),
            context.CancellationToken).ConfigureAwait(false);

        if (res.EsFallo)
        {
            return new ConsultarReporteContableBasicoRespuesta { Exito = false, Error = MapearError(res.Error) };
        }

        var d = res.Datos!;
        var salida = new ConsultarReporteContableBasicoRespuesta
        {
            Exito = true,
            Tabla = MapearTabla(d.Tabla),
            EsPreliminar = d.EsPreliminar,
            Cuadra = d.Cuadra,
        };
        salida.LineasFirmaManual.AddRange(d.LineasFirmaManual);
        if (d.ArchivoExportado is { } archivo)
        {
            salida.Archivo = MapearArchivo(archivo);
        }

        return salida;
    }

    /// <inheritdoc />
    public override async Task<EstadoFinancieroEmitidoRespuesta> EmitirEstadoFinanciero(
        EmitirEstadoFinancieroSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!IntentarParsearGuidRequerido(request.ComandoId?.Valor, out var comandoId))
        {
            return RechazarEstado("E-COM-COMANDO-ID", "El identificador del comando no tiene formato UUID válido.");
        }

        if (!IntentarParsearGuidRequerido(request.PeriodoContableId, out var periodoId))
        {
            return RechazarEstado("E-REP-PERIODO", "El identificador del período contable no tiene formato UUID válido.");
        }

        if (!IntentarParsearGuidOpcional(request.ArchivoId, out var archivoId))
        {
            return RechazarEstado("E-REP-ARCHIVO", "El identificador del archivo digital no tiene formato UUID válido.");
        }

        var res = await estadosFinancieros.EmitirEstado(
            new EmitirEstadoFinancieroComando(comandoId, periodoId, request.TipoEstado, archivoId),
            context.CancellationToken).ConfigureAwait(false);

        return res.EsFallo
            ? new EstadoFinancieroEmitidoRespuesta { Exito = false, Error = MapearError(res.Error) }
            : new EstadoFinancieroEmitidoRespuesta { Exito = true, EstadoFinanciero = MapearEstado(res.Datos!) };
    }

    /// <inheritdoc />
    public override async Task<EmitirJuegoEstadosFinancierosRespuesta> EmitirJuegoEstadosFinancieros(
        EmitirJuegoEstadosFinancierosSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!IntentarParsearGuidRequerido(request.ComandoId?.Valor, out var comandoId))
        {
            return new EmitirJuegoEstadosFinancierosRespuesta
            {
                Exito = false,
                Error = CrearError("E-COM-COMANDO-ID", "El identificador del comando no tiene formato UUID válido.", TipoError.Funcional),
            };
        }

        if (!IntentarParsearGuidRequerido(request.PeriodoContableId, out var periodoId))
        {
            return new EmitirJuegoEstadosFinancierosRespuesta
            {
                Exito = false,
                Error = CrearError("E-REP-PERIODO", "El identificador del período contable no tiene formato UUID válido.", TipoError.Funcional),
            };
        }

        var res = await estadosFinancieros.EmitirJuegoCompleto(
            new EmitirJuegoEstadosFinancierosComando(comandoId, periodoId),
            context.CancellationToken).ConfigureAwait(false);

        if (res.EsFallo)
        {
            return new EmitirJuegoEstadosFinancierosRespuesta { Exito = false, Error = MapearError(res.Error) };
        }

        var d = res.Datos!;
        var salida = new EmitirJuegoEstadosFinancierosRespuesta
        {
            Exito = true,
            PeriodoContableId = d.PeriodoContableId.ToString("D", CultureInfo.InvariantCulture),
            FechaCorte = d.FechaCorte.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        };
        foreach (var est in d.Estados)
        {
            salida.Estados.Add(MapearEstado(est));
        }

        return salida;
    }

    /// <inheritdoc />
    public override async Task<EstadoFinancieroEmitidoRespuesta> FirmarEstadoFinanciero(
        FirmarEstadoFinancieroSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!IntentarParsearGuidRequerido(request.ComandoId?.Valor, out var comandoId))
        {
            return RechazarEstado("E-COM-COMANDO-ID", "El identificador del comando no tiene formato UUID válido.");
        }

        if (!IntentarParsearGuidRequerido(request.ReporteEmitidoId, out var reporteId))
        {
            return RechazarEstado("E-REP-ID", "El identificador del reporte emitido no tiene formato UUID válido.");
        }

        if (!IntentarParsearGuidRequerido(request.RepresentanteDignatarioId, out var representanteId))
        {
            return RechazarEstado("E-REP-FIRMANTES", "El identificador del representante legal no tiene formato UUID válido.");
        }

        if (!IntentarParsearGuidOpcional(request.ContadorUsuarioId, out var contadorId))
        {
            return RechazarEstado("E-REP-FIRMANTES", "El identificador del contador no tiene formato UUID válido.");
        }

        var res = await estadosFinancieros.Firmar(
            new FirmarEstadoFinancieroComando(comandoId, reporteId, representanteId, contadorId),
            context.CancellationToken).ConfigureAwait(false);

        return res.EsFallo
            ? new EstadoFinancieroEmitidoRespuesta { Exito = false, Error = MapearError(res.Error) }
            : new EstadoFinancieroEmitidoRespuesta { Exito = true, EstadoFinanciero = MapearEstado(res.Datos!) };
    }

    /// <inheritdoc />
    public override async Task<EstadoFinancieroEmitidoRespuesta> ReemplazarEstadoFinanciero(
        ReemplazarEstadoFinancieroSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!IntentarParsearGuidRequerido(request.ComandoId?.Valor, out var comandoId))
        {
            return RechazarEstado("E-COM-COMANDO-ID", "El identificador del comando no tiene formato UUID válido.");
        }

        if (!IntentarParsearGuidRequerido(request.EmisionAnteriorId, out var anteriorId))
        {
            return RechazarEstado("E-REP-ID", "El identificador de la emisión anterior no tiene formato UUID válido.");
        }

        if (!IntentarParsearGuidOpcional(request.ArchivoId, out var archivoId))
        {
            return RechazarEstado("E-REP-ARCHIVO", "El identificador del archivo digital no tiene formato UUID válido.");
        }

        var res = await estadosFinancieros.Reemplazar(
            new ReemplazarEstadoFinancieroComando(comandoId, anteriorId, archivoId),
            context.CancellationToken).ConfigureAwait(false);

        return res.EsFallo
            ? new EstadoFinancieroEmitidoRespuesta { Exito = false, Error = MapearError(res.Error) }
            : new EstadoFinancieroEmitidoRespuesta { Exito = true, EstadoFinanciero = MapearEstado(res.Datos!) };
    }

    /// <inheritdoc />
    public override async Task<ConfigurarEstructuraReporteRespuesta> ConfigurarEstructuraReporte(
        ConfigurarEstructuraReporteSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!IntentarParsearGuidRequerido(request.ComandoId?.Valor, out var comandoId))
        {
            return new ConfigurarEstructuraReporteRespuesta
            {
                Exito = false,
                Error = CrearError("E-COM-COMANDO-ID", "El identificador del comando no tiene formato UUID válido.", TipoError.Funcional),
            };
        }

        if (!IntentarParsearGuidRequerido(request.EnteId, out var enteId))
        {
            return new ConfigurarEstructuraReporteRespuesta
            {
                Exito = false,
                Error = CrearError("E-REP-EST-ENTE", "El ente regulador no tiene formato UUID válido.", TipoError.Funcional),
            };
        }

        if (!DateOnly.TryParseExact(request.VigenteDesde?.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var vigenteDesde))
        {
            return new ConfigurarEstructuraReporteRespuesta
            {
                Exito = false,
                Error = CrearError("E-REP-EST-VIGENCIA", "La fecha vigente_desde debe usar el formato AAAA-MM-DD.", TipoError.Funcional),
            };
        }

        if (!IntentarParsearFechaOpcional(request.VigenteHasta, out var vigenteHasta)
            || !IntentarParsearFechaOpcional(request.FechaCierreAnterior, out var fechaCierreAnterior))
        {
            return new ConfigurarEstructuraReporteRespuesta
            {
                Exito = false,
                Error = CrearError("E-REP-EST-VIGENCIA", "Las fechas de vigencia deben usar el formato AAAA-MM-DD.", TipoError.Funcional),
            };
        }

        if (!IntentarParsearGuidOpcional(request.RequiereEstructuraId, out var requiereId)
            || !IntentarParsearGuidOpcional(request.CerrarEstructuraAnteriorId, out var cerrarAnteriorId))
        {
            return new ConfigurarEstructuraReporteRespuesta
            {
                Exito = false,
                Error = CrearError("E-REP-EST-ID", "Los identificadores de estructura opcionales deben tener formato UUID válido.", TipoError.Funcional),
            };
        }

        var campos = new List<CampoEstructuraEntrada>(request.Campos.Count);
        foreach (var c in request.Campos)
        {
            if (!IntentarParsearGuidOpcional(c.CatalogoId, out var catalogoId))
            {
                return new ConfigurarEstructuraReporteRespuesta
                {
                    Exito = false,
                    Error = CrearError("E-REP-CAMPO-CATALOGO", "El catálogo externo del campo no tiene formato UUID válido.", TipoError.Funcional),
                };
            }

            campos.Add(new CampoEstructuraEntrada(c.Orden, c.Nombre, c.Dominio, c.Longitud, c.Obligatorio, c.Origen, catalogoId));
        }

        var reglas = new List<ReglaCuadreEntrada>(request.ReglasCuadre.Count);
        foreach (var r in request.ReglasCuadre)
        {
            if (!IntentarParsearGuidRequerido(r.CuentaContableId, out var cuentaId))
            {
                return new ConfigurarEstructuraReporteRespuesta
                {
                    Exito = false,
                    Error = CrearError("E-REP-REGLA-CUENTA", "La cuenta contable de la regla de cuadre no tiene formato UUID válido.", TipoError.Funcional),
                };
            }

            reglas.Add(new ReglaCuadreEntrada(r.Descripcion, cuentaId, r.Filtro, r.ToleranciaCentavos));
        }

        var res = await configurarEstructuras.ConfigurarEstructura(
            new ConfigurarEstructuraReporteComando(
                comandoId,
                enteId,
                request.Codigo,
                request.VersionManual,
                request.Formato,
                request.PatronNombre,
                request.Aplicabilidad,
                vigenteDesde,
                vigenteHasta,
                requiereId,
                cerrarAnteriorId,
                fechaCierreAnterior,
                campos,
                reglas),
            context.CancellationToken).ConfigureAwait(false);

        return res.EsFallo
            ? new ConfigurarEstructuraReporteRespuesta { Exito = false, Error = MapearError(res.Error) }
            : new ConfigurarEstructuraReporteRespuesta { Exito = true, Estructura = MapearEstructura(res.Datos!) };
    }

    /// <inheritdoc />
    public override async Task<ListarEstructurasReporteRespuesta> ListarEstructurasReporte(
        ListarEstructurasReporteSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!IntentarParsearFechaOpcional(request.FechaReferencia, out var fechaRef))
        {
            return new ListarEstructurasReporteRespuesta
            {
                Exito = false,
                Error = CrearError("E-REP-FECHA", "La fecha de referencia debe usar el formato AAAA-MM-DD.", TipoError.Funcional),
            };
        }

        var res = await configurarEstructuras.ListarEstructuras(
            string.IsNullOrWhiteSpace(request.CodigoFiltro) ? null : request.CodigoFiltro,
            request.SoloVigentes,
            fechaRef,
            context.CancellationToken).ConfigureAwait(false);

        if (res.EsFallo)
        {
            return new ListarEstructurasReporteRespuesta { Exito = false, Error = MapearError(res.Error) };
        }

        var salida = new ListarEstructurasReporteRespuesta { Exito = true };
        foreach (var est in res.Datos!)
        {
            salida.Estructuras.Add(MapearEstructura(est));
        }

        return salida;
    }

    /// <inheritdoc />
    public override async Task<PrepararEstructuraRespuesta> PrepararEstructura(
        PrepararEstructuraSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!IntentarParsearGuidRequerido(request.ComandoId?.Valor, out var comandoId))
        {
            return new PrepararEstructuraRespuesta
            {
                Exito = false,
                Error = CrearError("E-COM-COMANDO-ID", "El identificador del comando no tiene formato UUID válido.", TipoError.Funcional),
            };
        }

        if (!IntentarParsearGuidRequerido(request.PeriodoContableId, out var periodoId))
        {
            return new PrepararEstructuraRespuesta
            {
                Exito = false,
                Error = CrearError("E-REP-PERIODO", "El período contable no tiene formato UUID válido.", TipoError.Funcional),
            };
        }

        if (!IntentarParsearGuidOpcional(request.ReemplazaEmisionId, out var reemplazaId))
        {
            return new PrepararEstructuraRespuesta
            {
                Exito = false,
                Error = CrearError("E-REP-008", "El identificador de la emisión a reemplazar no tiene formato UUID válido.", TipoError.Funcional),
            };
        }

        Dictionary<Guid, long>? valoresOverride = null;
        if (request.ValoresReportadosPorRegla.Count > 0)
        {
            valoresOverride = [];
            foreach (var kv in request.ValoresReportadosPorRegla)
            {
                if (!IntentarParsearGuidRequerido(kv.Key, out var reglaId))
                {
                    return new PrepararEstructuraRespuesta
                    {
                        Exito = false,
                        Error = CrearError("E-REP-REGLA-ID", "Uno de los identificadores de regla de cuadre no tiene formato UUID válido.", TipoError.Funcional),
                    };
                }

                valoresOverride[reglaId] = kv.Value;
            }
        }

        var res = await envioEstructuras.PrepararEstructura(
            new PrepararEstructuraComando(
                comandoId,
                periodoId,
                request.CodigoEstructura,
                request.EsCargaInicial,
                reemplazaId,
                valoresOverride),
            context.CancellationToken).ConfigureAwait(false);

        if (res.EsFallo)
        {
            return new PrepararEstructuraRespuesta { Exito = false, Error = MapearError(res.Error) };
        }

        var d = res.Datos!;
        var datos = new EstructuraPreparadaDatos
        {
            ReporteEmitidoId = d.ReporteEmitidoId.ToString("D", CultureInfo.InvariantCulture),
            EstructuraId = d.EstructuraId.ToString("D", CultureInfo.InvariantCulture),
            CodigoEstructura = d.CodigoEstructura,
            VersionManual = d.VersionManual,
            PeriodoContableId = d.PeriodoContableId.ToString("D", CultureInfo.InvariantCulture),
            FechaCorte = d.FechaCorte.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            FechaLimite = d.FechaLimite?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty,
            Version = d.Version,
            ReemplazaEmisionId = d.ReemplazaEmisionId?.ToString("D", CultureInfo.InvariantCulture) ?? string.Empty,
            Estado = d.Estado,
            Validado = d.Validado,
            NombreArchivo = d.NombreArchivo ?? string.Empty,
            ContenidoBase64 = d.ContenidoBase64 ?? string.Empty,
            HuellaSha256 = d.HuellaSha256 ?? string.Empty,
        };
        foreach (var c in d.Cuadres)
        {
            datos.Cuadres.Add(MapearCuadre(c));
        }

        foreach (var dif in d.Diferencias)
        {
            datos.Diferencias.Add(MapearCuadre(dif));
        }

        return new PrepararEstructuraRespuesta { Exito = true, Resultado = datos };
    }

    /// <inheritdoc />
    public override async Task<EnvioEstructuraRespuesta> RegistrarEnvioEstructura(
        RegistrarEnvioEstructuraSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!IntentarParsearGuidRequerido(request.ComandoId?.Valor, out var comandoId))
        {
            return new EnvioEstructuraRespuesta
            {
                Exito = false,
                Error = CrearError("E-COM-COMANDO-ID", "El identificador del comando no tiene formato UUID válido.", TipoError.Funcional),
            };
        }

        if (!IntentarParsearGuidRequerido(request.ReporteEmitidoId, out var reporteId))
        {
            return new EnvioEstructuraRespuesta
            {
                Exito = false,
                Error = CrearError("E-REP-ID", "El identificador del reporte emitido no tiene formato UUID válido.", TipoError.Funcional),
            };
        }

        DateTimeOffset? fechaEnvio = null;
        if (!string.IsNullOrWhiteSpace(request.FechaEnvioUtc))
        {
            if (!DateTimeOffset.TryParse(request.FechaEnvioUtc.Trim(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed))
            {
                return new EnvioEstructuraRespuesta
                {
                    Exito = false,
                    Error = CrearError("E-REP-FECHA", "La fecha de envío debe usar formato ISO-8601 UTC.", TipoError.Funcional),
                };
            }

            fechaEnvio = parsed;
        }

        var res = await envioEstructuras.RegistrarEnvio(
            new RegistrarEnvioEstructuraComando(comandoId, reporteId, fechaEnvio),
            context.CancellationToken).ConfigureAwait(false);

        return res.EsFallo
            ? new EnvioEstructuraRespuesta { Exito = false, Error = MapearError(res.Error) }
            : new EnvioEstructuraRespuesta { Exito = true, Resultado = MapearEnvio(res.Datos!) };
    }

    /// <inheritdoc />
    public override async Task<EnvioEstructuraRespuesta> RegistrarAcuseEstructura(
        RegistrarAcuseEstructuraSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!IntentarParsearGuidRequerido(request.ComandoId?.Valor, out var comandoId))
        {
            return new EnvioEstructuraRespuesta
            {
                Exito = false,
                Error = CrearError("E-COM-COMANDO-ID", "El identificador del comando no tiene formato UUID válido.", TipoError.Funcional),
            };
        }

        if (!IntentarParsearGuidRequerido(request.ReporteEmitidoId, out var reporteId))
        {
            return new EnvioEstructuraRespuesta
            {
                Exito = false,
                Error = CrearError("E-REP-ID", "El identificador del reporte emitido no tiene formato UUID válido.", TipoError.Funcional),
            };
        }

        if (!IntentarParsearGuidOpcional(request.AcuseArchivoId, out var acuseArchivoId))
        {
            return new EnvioEstructuraRespuesta
            {
                Exito = false,
                Error = CrearError("E-REP-ARCHIVO", "El identificador del archivo de acuse no tiene formato UUID válido.", TipoError.Funcional),
            };
        }

        var res = await envioEstructuras.RegistrarAcuse(
            new RegistrarAcuseEstructuraComando(comandoId, reporteId, request.Aceptado, request.AcuseRecibo, acuseArchivoId),
            context.CancellationToken).ConfigureAwait(false);

        return res.EsFallo
            ? new EnvioEstructuraRespuesta { Exito = false, Error = MapearError(res.Error) }
            : new EnvioEstructuraRespuesta { Exito = true, Resultado = MapearEnvio(res.Datos!) };
    }

    private static TipoOtroReporteContable? ParsearTipoOtroReporte(string? texto) =>
        (texto?.Trim().ToUpperInvariant()) switch
        {
            "DIARIO_GENERAL" => TipoOtroReporteContable.DiarioGeneral,
            "SALDOS_AL_CORTE" => TipoOtroReporteContable.SaldosAlCorte,
            "FLUJO_EFECTIVO" => TipoOtroReporteContable.FlujoEfectivo,
            "PRESUPUESTO_CONTRA_REAL" => TipoOtroReporteContable.PresupuestoContraReal,
            "PLAN_DE_CUENTAS" => TipoOtroReporteContable.PlanDeCuentas,
            _ => null,
        };

    private static TipoReporteContableBasico? ParsearTipoReporteBasico(string? texto) =>
        (texto?.Trim().ToUpperInvariant()) switch
        {
            "BALANCE_GENERAL" => TipoReporteContableBasico.BalanceGeneral,
            "ESTADO_RESULTADOS" => TipoReporteContableBasico.EstadoResultados,
            "BALANCE_COMPROBACION" => TipoReporteContableBasico.BalanceComprobacion,
            "MAYOR_GENERAL" => TipoReporteContableBasico.MayorGeneral,
            _ => null,
        };

    private static bool IntentarParsearFormatoOpcional(string? texto, out FormatoSalida? formato)
    {
        formato = null;
        if (string.IsNullOrWhiteSpace(texto))
        {
            return true;
        }

        switch (texto.Trim().ToUpperInvariant())
        {
            case "PDF":
                formato = FormatoSalida.Pdf;
                return true;
            case "EXCEL":
                formato = FormatoSalida.Excel;
                return true;
            default:
                return false;
        }
    }

    private static bool IntentarParsearFechaOpcional(string? texto, out DateOnly? fecha)
    {
        fecha = null;
        if (string.IsNullOrWhiteSpace(texto))
        {
            return true;
        }

        if (!DateOnly.TryParseExact(texto.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var valor))
        {
            return false;
        }

        fecha = valor;
        return true;
    }

    private static bool IntentarParsearGuidRequerido(string? texto, out Guid id) =>
        Guid.TryParseExact(texto?.Trim(), "D", out id) && id != Guid.Empty;

    private static bool IntentarParsearGuidOpcional(string? texto, out Guid? id)
    {
        id = null;
        if (string.IsNullOrWhiteSpace(texto))
        {
            return true;
        }

        if (!Guid.TryParseExact(texto.Trim(), "D", out var valor) || valor == Guid.Empty)
        {
            return false;
        }

        id = valor;
        return true;
    }

    private static TablaReporteTabular MapearTabla(TablaReporte tabla)
    {
        var proto = new TablaReporteTabular
        {
            Titulo = tabla.Titulo,
            FechaCorte = tabla.FechaCorte.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            EsPreliminar = tabla.EsPreliminar,
        };
        foreach (var col in tabla.Columnas)
        {
            proto.Columnas.Add(new ColumnaReporteTabular { Nombre = col.Nombre, Etiqueta = col.Etiqueta });
        }

        foreach (var fila in tabla.Filas)
        {
            var filaProto = new FilaReporteTabular();
            foreach (var col in tabla.Columnas)
            {
                fila.TryGetValue(col.Nombre, out var val);
                filaProto.Celdas.Add(new CeldaReporteTabular
                {
                    Columna = col.Nombre,
                    Valor = PresentarReporte.FormatearCeldaTexto(val),
                });
            }

            proto.Filas.Add(filaProto);
        }

        return proto;
    }

    private static ArchivoExportadoReporte MapearArchivo(ArchivoSalida archivo) =>
        new()
        {
            NombreArchivo = archivo.NombreArchivo,
            TipoContenido = archivo.TipoContenido,
            Contenido = ByteString.CopyFrom(archivo.Contenido),
            HuellaSha256 = archivo.HuellaSha256,
        };

    private static EstadoFinancieroEmitidoDatos MapearEstado(EstadoFinancieroEmitidoDto d)
    {
        var proto = new EstadoFinancieroEmitidoDatos
        {
            ReporteEmitidoId = d.ReporteEmitidoId.ToString("D", CultureInfo.InvariantCulture),
            PeriodoContableId = d.PeriodoContableId.ToString("D", CultureInfo.InvariantCulture),
            FechaCorte = d.FechaCorte.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            TipoEstado = d.TipoEstado,
            Version = d.Version,
            ReemplazaEmisionId = d.ReemplazaEmisionId?.ToString("D", CultureInfo.InvariantCulture) ?? string.Empty,
            Estado = d.Estado,
            AprobadoPorAsamblea = d.AprobadoPorAsamblea,
            GeneradoUtc = d.GeneradoUtc.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
            ElaboradoPor = d.ElaboradoPor.ToString("D", CultureInfo.InvariantCulture),
            FirmadoContador = d.FirmadoContador?.ToString("D", CultureInfo.InvariantCulture) ?? string.Empty,
            FirmadoRepresentante = d.FirmadoRepresentante?.ToString("D", CultureInfo.InvariantCulture) ?? string.Empty,
            CantidadLineas = d.CantidadLineas,
        };
        foreach (var l in d.Lineas)
        {
            proto.Lineas.Add(new LineaEstadoFinancieroDatos
            {
                Linea = l.Linea,
                CuentaContableId = l.CuentaContableId.ToString("D", CultureInfo.InvariantCulture),
                ValorCentavos = l.ValorCentavos,
            });
        }

        return proto;
    }

    private static EstructuraReporteDatos MapearEstructura(EstructuraReporteConfiguradaDto d) =>
        new()
        {
            EstructuraId = d.EstructuraId.ToString("D", CultureInfo.InvariantCulture),
            EnteId = d.EnteId.ToString("D", CultureInfo.InvariantCulture),
            Codigo = d.Codigo,
            VersionManual = d.VersionManual,
            Formato = d.Formato,
            PatronNombre = d.PatronNombre,
            Aplicabilidad = d.Aplicabilidad,
            RequiereEstructuraId = d.RequiereEstructuraId?.ToString("D", CultureInfo.InvariantCulture) ?? string.Empty,
            VigenteDesde = d.VigenteDesde.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            VigenteHasta = d.VigenteHasta?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty,
            CantidadCampos = d.CantidadCampos,
            CantidadReglasCuadre = d.CantidadReglasCuadre,
        };

    private static ResultadoCuadreDatos MapearCuadre(ResultadoCuadreEstructuraDto c) =>
        new()
        {
            ReglaCuadreId = c.ReglaCuadreId.ToString("D", CultureInfo.InvariantCulture),
            Descripcion = c.Descripcion,
            ValorEstructuraCentavos = c.ValorEstructuraCentavos,
            ValorContableCentavos = c.ValorContableCentavos,
            DiferenciaCentavos = c.DiferenciaCentavos,
            ToleranciaCentavos = c.ToleranciaCentavos,
            Resultado = c.Resultado,
        };

    private static EnvioEstructuraDatos MapearEnvio(EnvioEstructuraDto d) =>
        new()
        {
            ReporteEmitidoId = d.ReporteEmitidoId.ToString("D", CultureInfo.InvariantCulture),
            EstructuraId = d.EstructuraId.ToString("D", CultureInfo.InvariantCulture),
            CodigoEstructura = d.CodigoEstructura,
            PeriodoContableId = d.PeriodoContableId.ToString("D", CultureInfo.InvariantCulture),
            FechaCorte = d.FechaCorte.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Version = d.Version,
            EstadoEmision = d.EstadoEmision,
            EstadoPeriodoContable = d.EstadoPeriodoContable,
            EnviadoUtc = d.EnviadoUtc?.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture) ?? string.Empty,
            AcuseRecibo = d.AcuseRecibo ?? string.Empty,
        };

    private static EstadoFinancieroEmitidoRespuesta RechazarEstado(string codigo, string mensaje) =>
        new() { Exito = false, Error = CrearError(codigo, mensaje, TipoError.Funcional) };

    private static Error MapearError(ErrorAplicacion error) =>
        CrearError(error.Codigo, error.Mensaje, error.EsTecnico ? TipoError.Tecnico : TipoError.Funcional);

    private static Error CrearError(string codigo, string mensaje, TipoError tipo) =>
        new() { Codigo = codigo, Mensaje = mensaje, Tipo = tipo };
}
