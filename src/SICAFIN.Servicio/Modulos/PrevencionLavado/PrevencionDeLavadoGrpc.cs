using System.Globalization;
using Grpc.Core;
using Microsoft.AspNetCore.RateLimiting;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.PrevencionLavado;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.PrevencionLavado;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Servicio.Host;

namespace SICAFIN.Servicio.Modulos.PrevencionLavado;

/// <summary>Adaptador gRPC de prevención de lavado de activos: traduce el mensaje de transporte y delega en la aplicación.</summary>
[EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
public sealed partial class PrevencionDeLavadoGrpc(
    ServicioMantenerListasFactoresYSenalesDeAlerta mantenimiento,
    ConsultaSql? consultas = null,
    ServicioAplicarDebidaDiligencia? debidaDiligencia = null,
    ServicioControlLavadoEnEfectivo? controlLavado = null,
    ServicioAnalizarAlerta? analizarAlerta = null,
    ServicioGenerarROSYRegistrarSuEnvioManual? generarRos = null,
    ServicioGenerarResuYRegistrarSuEnvioManual? generarResu = null,
    ServicioPlanificarYCapacitarEnPrevencion? planificarYCapacitar = null,
    EjecutorConsultaAutorizada? ejecutorConsultas = null)
    : ServicioPrevencionDeLavado.ServicioPrevencionDeLavadoBase
{
    public override async Task<MantenerElementoDeLavadoRespuesta> MantenerElementoDeLavado(
        MantenerElementoDeLavadoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        // An unreadable id travels as Guid.Empty and a missing element as null; the application rejects both.
        _ = Guid.TryParseExact(request.ComandoId?.Valor, "D", out var comandoId);

        var respuesta = await mantenimiento.MantenerParaServicio(
            new MantenerElementoDeLavadoComando(comandoId, Traducir(request)),
            context.CancellationToken).ConfigureAwait(false);

        return respuesta.EsFallo
            ? new MantenerElementoDeLavadoRespuesta
            {
                Error = MapearError(respuesta.Error),
            }
            : new MantenerElementoDeLavadoRespuesta
            {
                Exito = true,
                ElementoId = respuesta.Datos!.ElementoId.ToString("D"),
            };
    }

    public override async Task<IniciarDiligenciaRespuesta> IniciarDiligencia(
        IniciarDiligenciaSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        var servicio = ResolverDebidaDiligencia();
        _ = Guid.TryParseExact(request.ComandoId?.Valor, "D", out var comandoId);
        _ = Guid.TryParseExact(request.PersonaId, "D", out var personaId);

        var consultasEntrada = request.ConsultasListas.Count == 0
            ? null
            : request.ConsultasListas.Select(static c =>
            {
                _ = Guid.TryParseExact(c.ListaId, "D", out var listaId);
                Guid? archivoId = string.IsNullOrWhiteSpace(c.ArchivoId)
                    ? null
                    : Guid.TryParseExact(c.ArchivoId, "D", out var parsedArchivo)
                        ? parsedArchivo
                        : Guid.Empty;
                return new ConsultaListaEntrada(listaId, c.Coincidencia, archivoId);
            }).ToArray();

        var comando = new IniciarDiligenciaComando(
            comandoId,
            personaId,
            TraducirRol(request.TipoRol),
            TraducirTipoDiligencia(request.TipoDiligencia),
            request.Disparador,
            string.IsNullOrEmpty(request.Medidas) ? null : request.Medidas,
            request.DiasProrrogaUafe,
            request.FrecuenciaActualizacionMeses == 0 ? null : request.FrecuenciaActualizacionMeses,
            request.ExisteSospecha,
            consultasEntrada);

        var respuesta = await servicio.IniciarDiligenciaParaServicio(comando, context.CancellationToken).ConfigureAwait(false);
        if (respuesta.EsFallo)
        {
            return new IniciarDiligenciaRespuesta { Error = MapearError(respuesta.Error) };
        }

        var datos = respuesta.Datos!;
        var salida = new IniciarDiligenciaRespuesta
        {
            Exito = true,
            DdId = datos.DdId.ToString("D"),
            ContraparteId = datos.ContraparteId.ToString("D"),
            Etapa = datos.Etapa,
            Fecha = datos.Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            FechaLimiteVerificacion = datos.FechaLimiteVerificacion.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            BloqueaOperaciones = datos.BloqueaOperaciones,
            Resultado = datos.Resultado ?? string.Empty,
            SuspendidaPorCoincidencia = datos.SuspendidaPorCoincidencia,
            AvisoOficial = datos.AvisoOficial ?? string.Empty,
        };
        salida.ConsultasListas.AddRange(datos.ConsultasListas.Select(static c => new ConsultaListaRegistradaResumen
        {
            ConsultaListaId = c.ConsultaListaId.ToString("D"),
            ListaId = c.ListaId.ToString("D"),
            Fuente = c.Fuente,
            FechaLista = c.FechaLista.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            FechaConsultaUtc = c.FechaConsultaUtc.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
            Coincidencia = c.Coincidencia,
        }));
        return salida;
    }

    public override async Task<RegistrarConozcaRespuesta> RegistrarConozca(
        RegistrarConozcaSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        var servicio = ResolverDebidaDiligencia();
        _ = Guid.TryParseExact(request.ComandoId?.Valor, "D", out var comandoId);
        _ = Guid.TryParseExact(request.DdId, "D", out var ddId);

        Guid? archivoId = string.IsNullOrWhiteSpace(request.Formulario?.ArchivoId)
            ? null
            : Guid.TryParseExact(request.Formulario.ArchivoId, "D", out var parsedArchivo)
                ? parsedArchivo
                : Guid.Empty;

        var formulario = request.Formulario is null
            ? null
            : new FormularioConozca(
                request.Formulario.CiudadInicio,
                ParsearFecha(request.Formulario.FechaInicio),
                request.Formulario.CodigoCiiu,
                request.Formulario.ActividadEconomica,
                request.Formulario.IngresoMensual?.Centavos ?? -1,
                request.Formulario.Activos?.Centavos ?? -1,
                request.Formulario.Pasivos?.Centavos ?? -1,
                request.Formulario.Patrimonio?.Centavos ?? 0,
                request.Formulario.OrigenFondos,
                request.Formulario.BeneficiarioFinal,
                request.Formulario.EsPep,
                request.Formulario.AutorizaVerificacion,
                request.Formulario.DeclaracionVeracidad,
                request.Formulario.ConyugeOConviviente is { } conyuge
                    ? new ConyugeConozca(conyuge.NombresCompletos, conyuge.Identificacion)
                    : null);

        var pep = request.DeclaracionPep is null
            ? null
            : new DeclaracionPepEntrada(
                TraducirCategoriaPep(request.DeclaracionPep.Categoria),
                request.DeclaracionPep.Cargo,
                request.DeclaracionPep.Institucion,
                request.DeclaracionPep.OrigenPatrimonio,
                ParsearFecha(request.DeclaracionPep.Desde),
                string.IsNullOrWhiteSpace(request.DeclaracionPep.Hasta) ? null : ParsearFecha(request.DeclaracionPep.Hasta),
                request.DeclaracionPep.Relacionados);

        var calificaciones = request.CalificacionesFactores.Select(static c =>
        {
            _ = Guid.TryParseExact(c.FactorId, "D", out var factorId);
            return new CalificacionFactorEntrada(
                factorId,
                c.Probabilidad?.Millonesimas ?? -1,
                c.Impacto?.Millonesimas ?? -1);
        }).ToArray();

        var comando = new RegistrarConozcaComando(
            comandoId,
            ddId,
            formulario,
            request.Formulario?.VersionFormato,
            request.Formulario?.DeclaraConflictoInteres ?? false,
            archivoId,
            pep,
            calificaciones,
            request.MetodologiaVersion == 0 ? null : request.MetodologiaVersion,
            request.ConObservaciones);

        var respuesta = await servicio.RegistrarConozcaParaServicio(comando, context.CancellationToken).ConfigureAwait(false);
        if (respuesta.EsFallo)
        {
            return new RegistrarConozcaRespuesta { Error = MapearError(respuesta.Error) };
        }

        var datos = respuesta.Datos!;
        var salida = new RegistrarConozcaRespuesta
        {
            Exito = true,
            FormularioId = datos.FormularioId.ToString("D"),
            PepId = datos.PepId?.ToString("D") ?? string.Empty,
            PerfilRiesgoId = datos.PerfilRiesgoId.ToString("D"),
            ContraparteId = datos.ContraparteId.ToString("D"),
            DdId = datos.DiligenciaId.ToString("D"),
            Fecha = datos.Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            MetodologiaVersion = datos.MetodologiaVersion,
            PuntajeTotalMillonesimas = datos.PuntajeTotalMillonesimas,
            NivelRiesgo = datos.NivelRiesgo,
            EtapaDiligencia = datos.EtapaDiligencia,
            ResultadoDiligencia = datos.ResultadoDiligencia,
        };
        salida.Detalles.AddRange(datos.Detalles.Select(static d => new DetallePerfilRiesgoResumen
        {
            FactorId = d.FactorId.ToString("D"),
            Probabilidad = new Tasa { Millonesimas = d.ProbabilidadMillonesimas },
            Impacto = new Tasa { Millonesimas = d.ImpactoMillonesimas },
            ValorPonderado = new Tasa { Millonesimas = d.ValorPonderadoMillonesimas },
        }));
        return salida;
    }

    public override async Task<EvaluarControlEfectivoRespuesta> EvaluarControlEfectivo(
        EvaluarControlEfectivoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        var servicio = ResolverControlLavado();
        var comando = new EvaluarControlEfectivoComando(
            ParsearGuidOpcional(request.ComandoId?.Valor),
            ParsearGuidOpcional(request.SocioId),
            ParsearGuidOpcional(request.PersonaId),
            ParsearGuidOpcional(request.TipoTransaccionId),
            string.IsNullOrWhiteSpace(request.CodigoTipoTransaccion) ? null : request.CodigoTipoTransaccion,
            request.MontoOperacion?.Centavos ?? 0,
            string.IsNullOrWhiteSpace(request.DescripcionOperacion) ? null : request.DescripcionOperacion,
            ParsearGuidOpcional(request.CuentaAhorroId),
            request.EvaluarTopeResu);

        var respuesta = await servicio.EvaluarControlEfectivoParaServicio(comando, context.CancellationToken).ConfigureAwait(false);
        if (respuesta.EsFallo)
        {
            return new EvaluarControlEfectivoRespuesta { Error = MapearError(respuesta.Error) };
        }

        var datos = respuesta.Datos!;
        return new EvaluarControlEfectivoRespuesta
        {
            Exito = true,
            Permitida = datos.Permitida,
            RequiereFormularioLicitud = datos.RequiereFormularioLicitud,
            CodigoRechazo = datos.CodigoRechazo ?? string.Empty,
            CodigoSenalPla = datos.CodigoSenalPla ?? string.Empty,
            AlertaLavadoId = datos.AlertaLavadoId?.ToString("D") ?? string.Empty,
            AcumuladoVentanaEfectivo = new Dinero { Centavos = datos.EfectivoAcumuladoVentanaCentavos },
            AcumuladoMesEfectivo = new Dinero { Centavos = datos.EfectivoAcumuladoMesCentavos },
            EfectivoMaximoVigente = new Dinero { Centavos = datos.EfectivoMaximoVigenteCentavos },
            UmbralLicitudVigente = new Dinero { Centavos = datos.UmbralLicitudVigenteCentavos },
            DiasAcumuladoUmbral = datos.DiasAcumuladoUmbral,
            Mensaje = datos.Mensaje,
        };
    }

    public override async Task<RegistrarFormularioLicitudRespuesta> RegistrarFormularioLicitud(
        RegistrarFormularioLicitudSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        var servicio = ResolverControlLavado();
        _ = Guid.TryParseExact(request.ComandoId?.Valor, "D", out var comandoId);
        _ = Guid.TryParseExact(request.TransaccionId, "D", out var transaccionId);

        var formulario = request.Formulario is null
            ? null
            : new DatosFormularioLicitudEntrada(
                request.Formulario.BeneficiarioFinal,
                request.Formulario.OrigenFondos,
                request.Formulario.DestinoFondos,
                TraducirFormaLicitud(request.Formulario.Forma),
                ParsearGuidOpcional(request.Formulario.ArchivoId));

        var comando = new RegistrarFormularioLicitudComando(
            comandoId,
            transaccionId,
            ParsearGuidOpcional(request.ContraparteId),
            formulario);

        var respuesta = await servicio.RegistrarFormularioLicitudParaServicio(comando, context.CancellationToken).ConfigureAwait(false);
        if (respuesta.EsFallo)
        {
            return new RegistrarFormularioLicitudRespuesta { Error = MapearError(respuesta.Error) };
        }

        var datos = respuesta.Datos!;
        return new RegistrarFormularioLicitudRespuesta
        {
            Exito = true,
            LicitudId = datos.LicitudId.ToString("D"),
            TransaccionId = datos.TransaccionId.ToString("D"),
            ContraparteId = datos.ContraparteId.ToString("D"),
            Periodo = datos.Periodo,
            EfectivoAcumuladoMes = new Dinero { Centavos = datos.EfectivoAcumuladoMesCentavos },
            Forma = datos.Forma,
            FirmadoUtc = datos.FirmadoUtc.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
        };
    }

    public override async Task<AnalizarAlertaRespuesta> RevisarAlerta(
        RevisarAlertaSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        var servicio = ResolverAnalizarAlerta();
        _ = Guid.TryParseExact(request.ComandoId?.Valor, "D", out var comandoId);
        _ = Guid.TryParseExact(request.AlertaLavadoId, "D", out var alertaLavadoId);

        var respuesta = await servicio.RevisarAlertaParaServicio(
            new RevisarAlertaComando(comandoId, alertaLavadoId, request.Analisis),
            context.CancellationToken).ConfigureAwait(false);

        return MapearRespuestaAlerta(respuesta);
    }

    public override async Task<AnalizarAlertaRespuesta> CerrarAlerta(
        CerrarAlertaSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        var servicio = ResolverAnalizarAlerta();
        _ = Guid.TryParseExact(request.ComandoId?.Valor, "D", out var comandoId);
        _ = Guid.TryParseExact(request.AlertaLavadoId, "D", out var alertaLavadoId);

        var respuesta = await servicio.CerrarAlertaParaServicio(
            new CerrarAlertaComando(
                comandoId,
                alertaLavadoId,
                TraducirDecisionAlerta(request.Decision),
                string.IsNullOrWhiteSpace(request.Analisis) ? null : request.Analisis),
            context.CancellationToken).ConfigureAwait(false);

        return MapearRespuestaAlerta(respuesta);
    }

    public override async Task<ConsultarAlertasLavadoRespuesta> ConsultarAlertasLavado(
        ConsultarAlertasLavadoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        var servicio = ResolverAnalizarAlerta();
        var respuesta = await servicio.ConsultarAlertasParaServicio(
            new ConsultarAlertasConsulta(
                string.IsNullOrWhiteSpace(request.Estado) ? null : request.Estado,
                TraducirDecisionAlerta(request.Decision)),
            context.CancellationToken).ConfigureAwait(false);

        if (respuesta.EsFallo)
        {
            return new ConsultarAlertasLavadoRespuesta { Error = MapearError(respuesta.Error) };
        }

        var salida = new ConsultarAlertasLavadoRespuesta { Exito = true };
        salida.Alertas.AddRange(respuesta.Datos!.Select(static a => new AlertaLavadoResumenContrato
        {
            AlertaLavadoId = a.AlertaLavadoId.ToString("D"),
            ContraparteId = a.ContraparteId?.ToString("D") ?? string.Empty,
            SenalId = a.SenalId.ToString("D"),
            TransaccionId = a.TransaccionId?.ToString("D") ?? string.Empty,
            Fecha = a.Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Monto = new Dinero { Centavos = a.MontoCentavos },
            Motivo = a.Motivo,
            Estado = a.Estado,
            Analisis = a.Analisis ?? string.Empty,
            FechaRevision = a.FechaRevision?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty,
            Decision = a.Decision ?? string.Empty,
            OficialId = a.OficialId.ToString("D"),
        }));
        return salida;
    }

    public override async Task<ReporteRosRespuesta> ReportarRos(
        ReportarRosSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        var servicio = ResolverGenerarRos();
        _ = Guid.TryParseExact(request.ComandoId?.Valor, "D", out var comandoId);
        DateOnly? fechaConocimiento = string.IsNullOrWhiteSpace(request.FechaConocimiento)
            ? null
            : ParsearFecha(request.FechaConocimiento);

        var comando = new ReportarRosComando(
            comandoId,
            ParsearGuidOpcional(request.AlertaLavadoId),
            fechaConocimiento,
            ParsearGuidOpcional(request.SesionComiteId),
            ParsearGuidOpcional(request.ReporteEmitidoId),
            ParsearGuidOpcional(request.ContraparteId),
            ParsearGuidOpcional(request.SenalId),
            request.Monto?.Centavos ?? 0,
            string.IsNullOrWhiteSpace(request.MotivoManual) ? null : request.MotivoManual,
            string.IsNullOrWhiteSpace(request.AnalisisManual) ? null : request.AnalisisManual);

        var respuesta = await servicio.ReportarRosParaServicio(comando, context.CancellationToken).ConfigureAwait(false);
        return MapearRespuestaRos(respuesta);
    }

    public override async Task<ReporteRosRespuesta> RegistrarEnvioRos(
        RegistrarEnvioRosSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        var servicio = ResolverGenerarRos();
        _ = Guid.TryParseExact(request.ComandoId?.Valor, "D", out var comandoId);
        _ = Guid.TryParseExact(request.RosId, "D", out var rosId);

        var comando = new RegistrarEnvioRosComando(
            comandoId,
            rosId,
            ParsearFecha(request.FechaEnvio),
            request.NumeroUafe,
            ParsearGuidOpcional(request.SesionComiteId));

        var respuesta = await servicio.RegistrarEnvioRosParaServicio(comando, context.CancellationToken).ConfigureAwait(false);
        return MapearRespuestaRos(respuesta);
    }

    public override async Task<ConsultarReportesRosRespuesta> ConsultarReportesRos(
        ConsultarReportesRosSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        var servicio = ResolverGenerarRos();
        bool? soloPendientes = request.FiltroEnvio?.Trim().ToUpperInvariant() switch
        {
            "PENDIENTE" => true,
            "ENVIADO" => false,
            _ => null,
        };

        var respuesta = await servicio.ConsultarReportesRosParaServicio(
            new ConsultarReportesRosConsulta(soloPendientes),
            context.CancellationToken).ConfigureAwait(false);

        if (respuesta.EsFallo)
        {
            return new ConsultarReportesRosRespuesta { Error = MapearError(respuesta.Error) };
        }

        var salida = new ConsultarReportesRosRespuesta { Exito = true };
        salida.Reportes.AddRange(respuesta.Datos!.Select(static r => new ReporteRosResumenContrato
        {
            RosId = r.RosId.ToString("D"),
            AlertaLavadoId = r.AlertaLavadoId.ToString("D"),
            OficialId = r.OficialId.ToString("D"),
            FechaConocimiento = r.FechaConocimiento.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            FechaEnvio = r.FechaEnvio?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty,
            NumeroUafe = r.NumeroUafe ?? string.Empty,
            SesionComiteId = r.SesionComiteId?.ToString("D") ?? string.Empty,
            ReporteEmitidoId = r.ReporteEmitidoId?.ToString("D") ?? string.Empty,
            Enviado = r.Enviado,
            ModoEnvio = r.ModoEnvio,
        }));
        return salida;
    }

    public override async Task<ReporteResuRespuesta> GenerarResu(
        GenerarResuSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        var servicio = ResolverGenerarResu();
        _ = Guid.TryParseExact(request.ComandoId?.Valor, "D", out var comandoId);
        _ = Guid.TryParseExact(request.PeriodoContableId, "D", out var periodoContableId);

        var comando = new GenerarResuComando(
            comandoId,
            periodoContableId,
            ParsearGuidOpcional(request.ReemplazaEmisionId));

        var respuesta = await servicio.GenerarResuParaServicio(comando, context.CancellationToken).ConfigureAwait(false);
        return MapearRespuestaResu(respuesta);
    }

    public override async Task<ReporteResuRespuesta> RegistrarEnvioResu(
        RegistrarEnvioResuSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        var servicio = ResolverGenerarResu();
        _ = Guid.TryParseExact(request.ComandoId?.Valor, "D", out var comandoId);
        _ = Guid.TryParseExact(request.ReporteEmitidoId, "D", out var reporteEmitidoId);

        var comando = new RegistrarEnvioResuComando(
            comandoId,
            reporteEmitidoId,
            ParsearFecha(request.FechaEnvio),
            string.IsNullOrWhiteSpace(request.AcuseRecibo) ? null : request.AcuseRecibo,
            request.Rechazado,
            ParsearGuidOpcional(request.AcuseArchivoId));

        var respuesta = await servicio.RegistrarEnvioResuParaServicio(comando, context.CancellationToken).ConfigureAwait(false);
        return MapearRespuestaResu(respuesta);
    }

    public override async Task<ConsultarReportesResuRespuesta> ConsultarReportesResu(
        ConsultarReportesResuSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        var servicio = ResolverGenerarResu();
        var respuesta = await servicio.ConsultarReportesResuParaServicio(
            new ConsultarReportesResuConsulta(string.IsNullOrWhiteSpace(request.Estado) ? null : request.Estado),
            context.CancellationToken).ConfigureAwait(false);

        if (respuesta.EsFallo)
        {
            return new ConsultarReportesResuRespuesta { Error = MapearError(respuesta.Error) };
        }

        var salida = new ConsultarReportesResuRespuesta { Exito = true };
        salida.Reportes.AddRange(respuesta.Datos!.Select(static r => new ReporteResuResumenContrato
        {
            ReporteEmitidoId = r.ReporteEmitidoId.ToString("D"),
            PeriodoContableId = r.PeriodoContableId.ToString("D"),
            FechaCorte = r.FechaCorte.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Version = r.Version,
            ReemplazaEmisionId = r.ReemplazaEmisionId?.ToString("D") ?? string.Empty,
            EsNoResu = r.EsNoResu,
            Estado = r.Estado,
            Registros = r.Registros,
            EnviadoUtc = r.EnviadoUtc?.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture) ?? string.Empty,
            AcuseRecibo = r.AcuseRecibo ?? string.Empty,
            ModoEnvio = r.ModoEnvio,
        }));
        return salida;
    }

    public override async Task<RegistrarOficialCumplimientoRespuesta> RegistrarOficialCumplimiento(
        RegistrarOficialCumplimientoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        var servicio = ResolverPlanificarYCapacitar();
        _ = Guid.TryParseExact(request.ComandoId?.Valor, "D", out var comandoId);

        var comando = new RegistrarOficialCumplimientoComando(
            comandoId,
            TraducirOficialEntrada(request.Oficial)!);

        var respuesta = await servicio
            .RegistrarOficialParaServicio(comando, context.CancellationToken)
            .ConfigureAwait(false);
        if (respuesta.EsFallo)
        {
            return new RegistrarOficialCumplimientoRespuesta { Error = MapearError(respuesta.Error) };
        }

        var datos = respuesta.Datos!;
        return new RegistrarOficialCumplimientoRespuesta
        {
            Exito = true,
            OficialId = datos.OficialId.ToString("D"),
            ContraparteId = datos.ContraparteId.ToString("D"),
            Modalidad = datos.Modalidad,
            Calidad = datos.Calidad,
            ResolucionDesignacionId = datos.ResolucionDesignacionId.ToString("D"),
            NumeroCalificacionSeps = datos.NumeroCalificacionSeps,
            FechaCalificacion = datos.FechaCalificacion.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            VigenciaHasta = datos.VigenciaHasta.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            CodigoUafe = datos.CodigoUafe,
            HorasCapacitacionPla = datos.HorasCapacitacionPla,
            MesesVigenciaAplicados = datos.MesesVigenciaAplicados,
        };
    }

    public override async Task<PlanificarPrevencionRespuesta> PlanificarPrevencion(
        PlanificarPrevencionSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        var servicio = ResolverPlanificarYCapacitar();
        _ = Guid.TryParseExact(request.ComandoId?.Valor, "D", out var comandoId);

        var comando = new PlanificarAnioComando(
            comandoId,
            request.Anio,
            ParsearGuidOpcional(request.ResolucionAprobacionId),
            ParsearGuidOpcional(request.ArchivoInformeAnualId),
            TraducirOficialEntrada(request.OficialNuevo));

        var respuesta = await servicio
            .PlanificarParaServicio(comando, context.CancellationToken)
            .ConfigureAwait(false);
        if (respuesta.EsFallo)
        {
            return new PlanificarPrevencionRespuesta { Error = MapearError(respuesta.Error) };
        }

        var datos = respuesta.Datos!;
        return new PlanificarPrevencionRespuesta
        {
            Exito = true,
            PlanPlaId = datos.PlanPlaId.ToString("D"),
            Anio = datos.Anio,
            OficialId = datos.OficialId.ToString("D"),
            ResolucionAprobacionId = datos.ResolucionAprobacionId?.ToString("D") ?? string.Empty,
            ArchivoInformeAnualId = datos.ArchivoInformeAnualId?.ToString("D") ?? string.Empty,
            OficialRegistradoEnFlujo = datos.OficialRegistradoEnFlujo,
            VigenciaCalificacionHasta = datos.VigenciaCalificacionHasta?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty,
            FechaProximaRevisionManual = datos.FechaProximaRevisionManual?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty,
            RecordatorioNormativo = datos.RecordatorioNormativo ?? string.Empty,
        };
    }

    public override async Task<CapacitarPrevencionRespuesta> CapacitarPrevencion(
        CapacitarPrevencionSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        var servicio = ResolverPlanificarYCapacitar();
        _ = Guid.TryParseExact(request.ComandoId?.Valor, "D", out var comandoId);
        _ = Guid.TryParseExact(request.PlanPlaId, "D", out var planPlaId);

        var asistentes = request.Asistentes.Count == 0
            ? null
            : request.Asistentes.Select(static a =>
            {
                _ = Guid.TryParseExact(a.ContraparteId, "D", out var contraparteId);
                return new AsistenteCapacitacionEntrada(contraparteId, a.Aprobada);
            }).ToArray();

        var comando = new CapacitarPrevencionComando(
            comandoId,
            planPlaId,
            request.Tema,
            ParsearFecha(request.Fecha),
            request.Horas,
            asistentes);

        var respuesta = await servicio
            .CapacitarParaServicio(comando, context.CancellationToken)
            .ConfigureAwait(false);
        if (respuesta.EsFallo)
        {
            return new CapacitarPrevencionRespuesta { Error = MapearError(respuesta.Error) };
        }

        var datos = respuesta.Datos!;
        var salida = new CapacitarPrevencionRespuesta
        {
            Exito = true,
            CapacitacionId = datos.CapacitacionId.ToString("D"),
            PlanPlaId = datos.PlanPlaId.ToString("D"),
            Tema = datos.Tema,
            Fecha = datos.Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Horas = datos.Horas,
        };
        salida.Asistentes.AddRange(datos.Asistentes.Select(static a => new AsistenteCapacitacionContrato
        {
            ContraparteId = a.ContraparteId.ToString("D"),
            Aprobada = a.Aprobada,
        }));
        return salida;
    }

    public override async Task<ConsultarPlanesPrevencionRespuesta> ConsultarPlanesPrevencion(
        ConsultarPlanesPrevencionSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        var servicio = ResolverPlanificarYCapacitar();
        var consulta = new ConsultarPlanesPrevencionConsulta(
            request.Anio == 0 ? null : request.Anio,
            request.Limite <= 0 ? 100 : request.Limite);

        var respuesta = await servicio
            .ConsultarPlanesParaServicio(consulta, context.CancellationToken)
            .ConfigureAwait(false);
        if (respuesta.EsFallo)
        {
            return new ConsultarPlanesPrevencionRespuesta { Error = MapearError(respuesta.Error) };
        }

        var salida = new ConsultarPlanesPrevencionRespuesta { Exito = true };
        foreach (var plan in respuesta.Datos!)
        {
            var contratoPlan = new PlanPrevencionResumenContrato
            {
                PlanPlaId = plan.PlanPlaId.ToString("D"),
                Anio = plan.Anio,
                OficialId = plan.OficialId.ToString("D"),
                ResolucionAprobacionId = plan.ResolucionAprobacionId?.ToString("D") ?? string.Empty,
                ArchivoInformeAnualId = plan.ArchivoInformeAnualId?.ToString("D") ?? string.Empty,
            };
            contratoPlan.Capacitaciones.AddRange(plan.Capacitaciones.Select(static c => new CapacitacionPrevencionResumenContrato
            {
                CapacitacionId = c.CapacitacionId.ToString("D"),
                Tema = c.Tema,
                Fecha = c.Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                Horas = c.Horas,
                TotalAsistentes = c.TotalAsistentes,
                AsistentesAprobados = c.AsistentesAprobados,
            }));
            salida.Planes.Add(contratoPlan);
        }

        return salida;
    }

    private ServicioAplicarDebidaDiligencia ResolverDebidaDiligencia() =>
        debidaDiligencia ?? throw new InvalidOperationException(
            "El servicio de aplicación de debida diligencia no fue configurado en el adaptador gRPC.");

    private ServicioControlLavadoEnEfectivo ResolverControlLavado() =>
        controlLavado ?? throw new InvalidOperationException(
            "El servicio de aplicación de control de lavado en efectivo no fue configurado en el adaptador gRPC.");

    private ServicioAnalizarAlerta ResolverAnalizarAlerta() =>
        analizarAlerta ?? throw new InvalidOperationException(
            "El servicio de aplicación de análisis de alertas no fue configurado en el adaptador gRPC.");

    private ServicioGenerarROSYRegistrarSuEnvioManual ResolverGenerarRos() =>
        generarRos ?? throw new InvalidOperationException(
            "El servicio de aplicación de generación y registro manual de ROS no fue configurado en el adaptador gRPC.");

    private ServicioGenerarResuYRegistrarSuEnvioManual ResolverGenerarResu() =>
        generarResu ?? throw new InvalidOperationException(
            "El servicio de aplicación de generación y registro manual de RESU no fue configurado en el adaptador gRPC.");

    private ServicioPlanificarYCapacitarEnPrevencion ResolverPlanificarYCapacitar() =>
        planificarYCapacitar ?? throw new InvalidOperationException(
            "El servicio de aplicación de planificación y capacitación en prevención no fue configurado en el adaptador gRPC.");

    private static DatosOficialRegistroEntrada? TraducirOficialEntrada(DatosOficialCumplimientoEntrada? oficial)
    {
        if (oficial is null)
        {
            return null;
        }

        _ = Guid.TryParseExact(oficial.ResolucionDesignacionId, "D", out var resolucionId);
        return new DatosOficialRegistroEntrada(
            ParsearGuidOpcional(oficial.ContraparteId),
            ParsearGuidOpcional(oficial.PersonaId),
            oficial.Modalidad,
            oficial.Calidad,
            resolucionId,
            oficial.NumeroCalificacionSeps,
            ParsearFecha(oficial.FechaCalificacion),
            oficial.CodigoUafe,
            oficial.HorasCapacitacionPla,
            string.IsNullOrWhiteSpace(oficial.FechaVerificacionImpedimentos) ? null : ParsearFecha(oficial.FechaVerificacionImpedimentos),
            oficial.SepararOficialAnterior,
            string.IsNullOrWhiteSpace(oficial.FechaSeparacionAnterior) ? null : ParsearFecha(oficial.FechaSeparacionAnterior));
    }

    private static ReporteResuRespuesta MapearRespuestaResu(RespuestaAplicacion<ReporteResuDto> respuesta)
    {
        if (respuesta.EsFallo)
        {
            return new ReporteResuRespuesta { Error = MapearError(respuesta.Error) };
        }

        var datos = respuesta.Datos!;
        var salida = new ReporteResuRespuesta
        {
            Exito = true,
            ReporteEmitidoId = datos.ReporteEmitidoId.ToString("D"),
            PeriodoContableId = datos.PeriodoContableId.ToString("D"),
            Anio = datos.Anio,
            Mes = datos.Mes,
            FechaCorte = datos.FechaCorte.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Version = datos.Version,
            ReemplazaEmisionId = datos.ReemplazaEmisionId?.ToString("D") ?? string.Empty,
            EsNoResu = datos.EsNoResu,
            Estado = datos.Estado,
            Registros = datos.Registros,
            TotalReportado = new Dinero { Centavos = datos.TotalReportadoCentavos },
            UmbralResu = new Dinero { Centavos = datos.UmbralResuCentavos },
            DiasAcumuladoUmbral = datos.DiasAcumuladoUmbral,
            FechaLimitePresentacion = datos.FechaLimitePresentacion.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            FechaLimiteCorreccion = datos.FechaLimiteCorreccion?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty,
            FechaLimiteReemplazo = datos.FechaLimiteReemplazo?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty,
            EnviadoUtc = datos.EnviadoUtc?.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture) ?? string.Empty,
            AcuseRecibo = datos.AcuseRecibo ?? string.Empty,
            DentroDePlazo = datos.DentroDePlazo ?? false,
            ModoEnvio = datos.ModoEnvio,
            NombreArchivoSugerido = datos.NombreArchivoSugerido,
            Sha256Archivo = datos.Sha256Archivo,
            ContenidoArchivo = datos.ContenidoArchivo,
        };
        salida.Lineas.AddRange(datos.Lineas.Select(static l => new LineaResuContrato
        {
            Linea = l.Linea,
            TransaccionId = l.TransaccionId.ToString("D"),
            SocioId = l.SocioId.ToString("D"),
            Valor = new Dinero { Centavos = l.ValorCentavos },
            UmbralAplicado = new Dinero { Centavos = l.UmbralAplicadoCentavos },
        }));
        return salida;
    }

    private static ReporteRosRespuesta MapearRespuestaRos(RespuestaAplicacion<ReporteRosDto> respuesta)
    {
        if (respuesta.EsFallo)
        {
            return new ReporteRosRespuesta { Error = MapearError(respuesta.Error) };
        }

        var datos = respuesta.Datos!;
        return new ReporteRosRespuesta
        {
            Exito = true,
            RosId = datos.RosId.ToString("D"),
            AlertaLavadoId = datos.AlertaLavadoId.ToString("D"),
            OficialId = datos.OficialId.ToString("D"),
            FechaConocimiento = datos.FechaConocimiento.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            FechaLimiteEnvio = datos.FechaLimiteEnvio.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            PlazoRosDiasTermino = datos.PlazoRosDiasTermino,
            FechaEnvio = datos.FechaEnvio?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty,
            NumeroUafe = datos.NumeroUafe ?? string.Empty,
            SesionComiteId = datos.SesionComiteId?.ToString("D") ?? string.Empty,
            ReporteEmitidoId = datos.ReporteEmitidoId?.ToString("D") ?? string.Empty,
            Enviado = datos.Enviado,
            DentroDePlazo = datos.DentroDePlazo ?? false,
            ModoEnvio = datos.ModoEnvio,
            NombreArchivoSugerido = datos.NombreArchivoSugerido,
            Sha256Archivo = datos.Sha256Archivo,
            ContenidoExpediente = datos.ContenidoExpediente,
        };
    }

    private static AnalizarAlertaRespuesta MapearRespuestaAlerta(RespuestaAplicacion<AlertaAnalizadaDto> respuesta)
    {
        if (respuesta.EsFallo)
        {
            return new AnalizarAlertaRespuesta { Error = MapearError(respuesta.Error) };
        }

        var datos = respuesta.Datos!;
        return new AnalizarAlertaRespuesta
        {
            Exito = true,
            AlertaLavadoId = datos.AlertaLavadoId.ToString("D"),
            Estado = datos.Estado,
            Analisis = datos.Analisis,
            FechaRevision = datos.FechaRevision.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Decision = datos.Decision ?? string.Empty,
            OficialId = datos.OficialId.ToString("D"),
            PlazoRosDiasTermino = datos.PlazoRosDiasTermino ?? 0,
        };
    }

    private static string? TraducirDecisionAlerta(DecisionAlertaLavadoContrato decision) => decision switch
    {
        DecisionAlertaLavadoContrato.DecisionAlertaLavadoDescartar => "DESCARTAR",
        DecisionAlertaLavadoContrato.DecisionAlertaLavadoSeguimiento => "SEGUIMIENTO",
        DecisionAlertaLavadoContrato.DecisionAlertaLavadoReportar => "REPORTAR",
        _ => null,
    };

    private static Guid? ParsearGuidOpcional(string? texto) =>
        string.IsNullOrWhiteSpace(texto)
            ? null
            : Guid.TryParseExact(texto.Trim(), "D", out var parsed)
                ? parsed
                : Guid.Empty;

    private static string? TraducirFormaLicitud(FormaLicitudContrato forma) => forma switch
    {
        FormaLicitudContrato.FormaLicitudEfectivo => "EFECTIVO",
        FormaLicitudContrato.FormaLicitudTransferencia => "TRANSFERENCIA",
        _ => null,
    };

    private static Error MapearError(ErrorAplicacion error) => new()
    {
        Codigo = error.Codigo,
        Mensaje = error.Mensaje,
        Tipo = error.EsTecnico ? TipoError.Tecnico : TipoError.Funcional,
    };

    private static ElementoDeLavado? Traducir(MantenerElementoDeLavadoSolicitud solicitud) => solicitud.ElementoCase switch
    {
        MantenerElementoDeLavadoSolicitud.ElementoOneofCase.ListaControl => new ListaControlEntrada(
            solicitud.ListaControl.Fuente,
            ParsearFecha(solicitud.ListaControl.FechaVersion)),
        MantenerElementoDeLavadoSolicitud.ElementoOneofCase.FactorRiesgo => new FactorRiesgoEntrada(
            TraducirDimension(solicitud.FactorRiesgo.Dimension),
            solicitud.FactorRiesgo.Descripcion,
            solicitud.FactorRiesgo.Peso?.Millonesimas ?? 0,
            solicitud.FactorRiesgo.MetodologiaVersion),
        MantenerElementoDeLavadoSolicitud.ElementoOneofCase.SenalAlerta => new SenalAlertaEntrada(
            solicitud.SenalAlerta.Codigo,
            solicitud.SenalAlerta.Descripcion,
            solicitud.SenalAlerta.Tipologia),
        _ => null,
    };

    private static DateOnly ParsearFecha(string texto) =>
        DateOnly.TryParseExact(texto, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var fecha)
            ? fecha
            : default;

    private static string? TraducirDimension(DimensionFactorRiesgoContrato dimension) => dimension switch
    {
        DimensionFactorRiesgoContrato.DimensionFactorRiesgoContraparte => "CONTRAPARTE",
        DimensionFactorRiesgoContrato.DimensionFactorRiesgoProducto => "PRODUCTO",
        DimensionFactorRiesgoContrato.DimensionFactorRiesgoCanal => "CANAL",
        DimensionFactorRiesgoContrato.DimensionFactorRiesgoGeografia => "GEOGRAFIA",
        _ => null,
    };

    private static string? TraducirRol(TipoRolContraparteContrato rol) => rol switch
    {
        TipoRolContraparteContrato.TipoRolContraparteSocio => "SOCIO",
        TipoRolContraparteContrato.TipoRolContraparteDignatario => "DIGNATARIO",
        TipoRolContraparteContrato.TipoRolContraparteEmpleado => "EMPLEADO",
        TipoRolContraparteContrato.TipoRolContraparteProveedor => "PROVEEDOR",
        _ => null,
    };

    private static string? TraducirTipoDiligencia(TipoDiligenciaContrato tipo) => tipo switch
    {
        TipoDiligenciaContrato.TipoDiligenciaSimplificada => "SIMPLIFICADA",
        TipoDiligenciaContrato.TipoDiligenciaReforzada => "REFORZADA",
        _ => null,
    };

    private static string? TraducirCategoriaPep(CategoriaDeclaracionPepContrato categoria) => categoria switch
    {
        CategoriaDeclaracionPepContrato.CategoriaDeclaracionPepNacional => "PEP_NACIONAL",
        CategoriaDeclaracionPepContrato.CategoriaDeclaracionPepExtranjero => "PEP_EXTRANJERO",
        CategoriaDeclaracionPepContrato.CategoriaDeclaracionPepIntensificada => "INTENSIFICADA",
        _ => null,
    };
}
