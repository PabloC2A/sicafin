using System.Globalization;
using Grpc.Core;
using Microsoft.AspNetCore.RateLimiting;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.D11;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.D11;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Servicio.Host;

namespace SICAFIN.Servicio.Modulos.D11;

/// <summary>gRPC adapter of D11: translates the transport message and delegates to the application.</summary>
[EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
public sealed partial class PrevencionDeLavadoGrpc(
    ServicioMantenerListasFactoresYSenalesDeAlerta mantenimiento,
    ConsultaSql? consultas = null,
    ServicioAplicarDebidaDiligencia? debidaDiligencia = null)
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

    private ServicioAplicarDebidaDiligencia ResolverDebidaDiligencia() =>
        debidaDiligencia ?? throw new InvalidOperationException(
            "El servicio de aplicación de debida diligencia no fue configurado en el adaptador gRPC.");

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
