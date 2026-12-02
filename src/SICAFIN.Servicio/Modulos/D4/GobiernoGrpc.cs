using System.Globalization;
using Grpc.Core;
using Microsoft.AspNetCore.RateLimiting;
using SICAFIN.Aplicacion.D4;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.D4;
using SICAFIN.Servicio.Host;

namespace SICAFIN.Servicio.Modulos.D4;

/// <summary>
/// Adaptador gRPC del módulo D4 Gobierno (<c>SCRUM-43 / CU-D4.3</c>);
/// valida sintaxis estricta de transporte y delega la lógica transaccional en la capa de Aplicación.
/// </summary>
[EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
public sealed class GobiernoGrpc(ServicioRegistrarSesionYResoluciones servicio)
    : ServicioGobierno.ServicioGobiernoBase
{
    private static readonly string[] FormatosFechaHoraUtcZ =
    [
        "yyyy-MM-dd'T'HH:mm:ss'Z'",
        "yyyy-MM-dd'T'HH:mm:ss.f'Z'",
        "yyyy-MM-dd'T'HH:mm:ss.ff'Z'",
        "yyyy-MM-dd'T'HH:mm:ss.fff'Z'",
        "yyyy-MM-dd'T'HH:mm:ss.ffff'Z'",
        "yyyy-MM-dd'T'HH:mm:ss.fffff'Z'",
        "yyyy-MM-dd'T'HH:mm:ss.ffffff'Z'",
        "yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'",
    ];

    private static readonly string[] FormatosFechaHoraUtcOffset =
    [
        "yyyy-MM-dd'T'HH:mm:sszzz",
        "yyyy-MM-dd'T'HH:mm:ss.fzzz",
        "yyyy-MM-dd'T'HH:mm:ss.ffzzz",
        "yyyy-MM-dd'T'HH:mm:ss.fffzzz",
        "yyyy-MM-dd'T'HH:mm:ss.ffffzzz",
        "yyyy-MM-dd'T'HH:mm:ss.fffffzzz",
        "yyyy-MM-dd'T'HH:mm:ss.ffffffzzz",
        "yyyy-MM-dd'T'HH:mm:ss.fffffffzzz",
    ];

    /// <summary>Registra una sesión de órgano institucional evaluando su quórum (CA-1, CA-2).</summary>
    public override async Task<RegistrarSesionRespuesta> RegistrarSesion(
        RegistrarSesionSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!IntentarParsearUuid(request.ComandoId?.Valor, out var comandoId))
        {
            return FalloSesion("E-COM-COMANDO-ID", "El identificador del comando no tiene el formato UUID requerido.", false);
        }

        if (!IntentarParsearUuid(request.OrganoId, out var organoId))
        {
            return FalloSesion("E-GOB-ORGANO-REQUERIDO", "El identificador del órgano no tiene el formato UUID requerido.", false);
        }

        var clase = MapearClaseATexto(request.Clase);
        if (clase is null)
        {
            return FalloSesion("E-GOB-CLASE-SESION", "Debe especificar una clase de sesión válida.", false);
        }

        var modalidad = MapearModalidadATexto(request.Modalidad);
        if (modalidad is null)
        {
            return FalloSesion("E-GOB-MODALIDAD-SESION", "Debe especificar una modalidad de sesión válida.", false);
        }

        if (!IntentarParsearFechaHoraUtc(request.InicioUtc, out var inicioUtc))
        {
            return FalloSesion("E-GOB-INICIO-INVALIDO", "La fecha de inicio debe tener formato ISO-8601 UTC válido.", false);
        }

        DateTimeOffset? finUtc = null;
        if (!string.IsNullOrWhiteSpace(request.FinUtc))
        {
            if (!IntentarParsearFechaHoraUtc(request.FinUtc, out var finParsed))
            {
                return FalloSesion("E-GOB-FIN-INVALIDO", "La fecha de fin debe tener formato ISO-8601 UTC válido.", false);
            }

            finUtc = finParsed;
        }

        var asistentesIds = new List<Guid>(request.AsistentesHabilitadosIds.Count);
        foreach (var asistenteTexto in request.AsistentesHabilitadosIds)
        {
            if (!IntentarParsearUuid(asistenteTexto, out var asistenteId))
            {
                return FalloSesion("E-GOB-ASISTENTE-ID", "Cada asistente habilitado debe tener un identificador UUID válido.", false);
            }

            asistentesIds.Add(asistenteId);
        }

        var respuesta = await servicio.RegistrarSesionParaServicio(
            new RegistrarSesionComando(
                comandoId,
                organoId,
                clase,
                modalidad,
                inicioUtc,
                finUtc,
                request.SociosHabilitados,
                request.Presentes,
                request.ConvocatoriaNumero,
                asistentesIds),
            context.CancellationToken).ConfigureAwait(false);

        if (!respuesta.Exito || respuesta.Sesion is null)
        {
            return FalloSesion(
                respuesta.CodigoError ?? "E-GOB-SESION",
                respuesta.MensajeError ?? "No se pudo registrar la sesión del órgano.",
                respuesta.EsErrorTecnico);
        }

        var sesion = respuesta.Sesion;
        var sesionContrato = new SesionRegistradaContrato
        {
            SesionId = sesion.SesionId.ToString("D"),
            OrganoId = sesion.OrganoId.ToString("D"),
            Clase = MapearClaseAContrato(sesion.Clase),
            Modalidad = MapearModalidadAContrato(sesion.Modalidad),
            InicioUtc = sesion.InicioUtc.ToString("O", CultureInfo.InvariantCulture),
            FinUtc = sesion.FinUtc?.ToString("O", CultureInfo.InvariantCulture) ?? string.Empty,
            SociosHabilitados = sesion.SociosHabilitados,
            Presentes = sesion.Presentes,
            Quorum = sesion.Quorum,
            ConvocatoriaNumero = sesion.ConvocatoriaNumero,
            FuentePadron = sesion.FuentePadron,
        };
        sesionContrato.AsistentesHabilitadosIds.AddRange(sesion.AsistentesHabilitadosIds.Select(static id => id.ToString("D")));

        return new RegistrarSesionRespuesta
        {
            Exito = true,
            Sesion = sesionContrato,
        };
    }

    /// <summary>Adopta una resolución con acta digital firmada y efecto monetario opcional (CA-1..CA-4).</summary>
    public override async Task<AdoptarResolucionRespuesta> AdoptarResolucion(
        AdoptarResolucionSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!IntentarParsearUuid(request.ComandoId?.Valor, out var comandoId))
        {
            return FalloResolucion("E-COM-COMANDO-ID", "El identificador del comando no tiene el formato UUID requerido.", false);
        }

        if (!IntentarParsearUuid(request.SesionId, out var sesionId))
        {
            return FalloResolucion("E-GOB-SESION-ID", "El identificador de la sesión no tiene el formato UUID requerido.", false);
        }

        var materia = MapearMateriaATexto(request.Materia);
        if (materia is null)
        {
            return FalloResolucion("E-GOB-MATERIA-RESOLUCION", "Debe especificar una materia de resolución válida.", false);
        }

        var tipoMayoria = MapearTipoMayoriaATexto(request.TipoMayoria);
        if (tipoMayoria is null)
        {
            return FalloResolucion("E-GOB-TIPO-MAYORIA", "Debe especificar explícitamente un tipo de mayoría de resolución válido.", false);
        }

        var clasificacionDecision = MapearClasificacionDecisionATexto(request.ClasificacionDecision);
        if (clasificacionDecision is null)
        {
            return FalloResolucion("E-GOB-CLASIFICACION-DECISION", "Debe especificar explícitamente una clasificación normativa válida para la decisión.", false);
        }

        if (request.Acta is null)
        {
            return FalloResolucion("E-GOB-ACTA-REQUERIDA", "Debe adjuntar los datos del acta digital firmada.", false);
        }

        var clasificacion = MapearClasificacionATexto(request.Acta.Clasificacion);
        if (clasificacion is null)
        {
            return FalloResolucion("E-CMP-CLASIFICACION", "Debe especificar una clasificación documental válida para el acta.", false);
        }

        if (!IntentarParsearUuid(request.Acta.PoliticaRetencionId, out var politicaId))
        {
            return FalloResolucion("E-CMP-POLITICA-RETENCION", "El identificador de la política de retención no tiene formato UUID válido.", false);
        }

        DateOnly? conservarHasta = null;
        if (!string.IsNullOrWhiteSpace(request.Acta.ConservarHasta))
        {
            if (!IntentarParsearFecha(request.Acta.ConservarHasta, out var fecha))
            {
                return FalloResolucion("E-CMP-FECHA-INVALIDA", "La fecha conservar_hasta del acta debe tener formato yyyy-MM-dd.", false);
            }

            conservarHasta = fecha;
        }

        var tipoEfecto = request.TipoEfecto switch
        {
            TipoEfectoMonetarioResolucionContrato.TipoEfectoMonetarioNinguno => TipoEfectoMonetarioResolucion.Ninguno,
            TipoEfectoMonetarioResolucionContrato.TipoEfectoMonetarioCrearConceptoCargo => TipoEfectoMonetarioResolucion.CrearConceptoCargo,
            TipoEfectoMonetarioResolucionContrato.TipoEfectoMonetarioCondonarCargoSocio => TipoEfectoMonetarioResolucion.CondonarCargoSocio,
            _ => (TipoEfectoMonetarioResolucion?)null,
        };

        if (!tipoEfecto.HasValue)
        {
            return FalloResolucion("E-GOB-EFECTO-INVALIDO", "El tipo de efecto monetario indicado no es válido.", false);
        }

        DatosConceptoCargoEntrada? conceptoEntrada = null;
        Guid? cargoSocioId = null;

        if (tipoEfecto.Value == TipoEfectoMonetarioResolucion.CrearConceptoCargo)
        {
            if (request.ConceptoCargo is null || !string.IsNullOrWhiteSpace(request.CargoSocioId))
            {
                return FalloResolucion(
                    "E-GOB-EFECTO-INCONSISTENTE",
                    "Debe especificar los datos del concepto de cargo a crear y omitir el cargo a condonar.",
                    false);
            }

            var tipoValor = request.ConceptoCargo.TipoValor switch
            {
                TipoValorCargoContrato.TipoValorCargoFijo => "FIJO",
                TipoValorCargoContrato.TipoValorCargoPorcentaje => "PORCENTAJE",
                _ => null,
            };

            if (tipoValor is null)
            {
                return FalloResolucion("E-GOB-TIPO-VALOR-CARGO", "Debe especificar si el concepto de cargo es fijo o porcentual.", false);
            }

            DateOnly? vigenteDesde = null;
            if (!string.IsNullOrWhiteSpace(request.ConceptoCargo.VigenteDesde))
            {
                if (!IntentarParsearFecha(request.ConceptoCargo.VigenteDesde, out var desde))
                {
                    return FalloResolucion("E-GOB-FECHA-INVALIDA", "La fecha vigente_desde debe tener formato yyyy-MM-dd.", false);
                }

                vigenteDesde = desde;
            }

            DateOnly? vigenteHasta = null;
            if (!string.IsNullOrWhiteSpace(request.ConceptoCargo.VigenteHasta))
            {
                if (!IntentarParsearFecha(request.ConceptoCargo.VigenteHasta, out var hasta))
                {
                    return FalloResolucion("E-GOB-FECHA-INVALIDA", "La fecha vigente_hasta debe tener formato yyyy-MM-dd.", false);
                }

                vigenteHasta = hasta;
            }

            conceptoEntrada = new DatosConceptoCargoEntrada(
                request.ConceptoCargo.Codigo,
                tipoValor,
                request.ConceptoCargo.Valor,
                vigenteDesde,
                vigenteHasta);
        }
        else if (tipoEfecto.Value == TipoEfectoMonetarioResolucion.CondonarCargoSocio)
        {
            if (request.ConceptoCargo is not null || !IntentarParsearUuid(request.CargoSocioId, out var cargoId))
            {
                return FalloResolucion(
                    "E-GOB-EFECTO-INCONSISTENTE",
                    "Debe especificar el identificador UUID del cargo al socio a condonar y omitir conceptos nuevos.",
                    false);
            }

            cargoSocioId = cargoId;
        }
        else if (request.ConceptoCargo is not null || !string.IsNullOrWhiteSpace(request.CargoSocioId))
        {
            return FalloResolucion(
                "E-GOB-EFECTO-INCONSISTENTE",
                "Una resolución sin efecto monetario no debe adjuntar concepto de cargo ni cargo a condonar.",
                false);
        }

        long? tamanoBytesDeclarado = null;
        if (request.Acta.HasTamanoBytesDeclarado)
        {
            if (request.Acta.TamanoBytesDeclarado < 0)
            {
                return FalloResolucion("E-CMP-TAMANO-INCONSISTENTE", "El tamaño declarado para el acta no puede ser negativo.", false);
            }

            tamanoBytesDeclarado = request.Acta.TamanoBytesDeclarado;
        }

        var comando = new AdoptarResolucionComando(
            comandoId,
            sesionId,
            request.Numero,
            materia,
            request.Texto,
            request.VotosFavor,
            request.VotosContra,
            request.Abstenciones,
            request.VotoSecreto,
            new ActaResolucionEntrada(
                request.Acta.NombreArchivo,
                clasificacion,
                request.Acta.Contenido.Memory,
                politicaId,
                string.IsNullOrWhiteSpace(request.Acta.HuellaSha256Esperada) ? null : request.Acta.HuellaSha256Esperada,
                tamanoBytesDeclarado,
                conservarHasta),
            tipoMayoria,
            clasificacionDecision,
            tipoEfecto.Value,
            conceptoEntrada,
            cargoSocioId,
            request.VotoDirimentePresidente);

        var respuesta = await servicio.AdoptarResolucionParaServicio(comando, context.CancellationToken)
            .ConfigureAwait(false);

        if (!respuesta.Exito || respuesta.Resolucion is null)
        {
            return FalloResolucion(
                respuesta.CodigoError ?? "E-GOB-RESOLUCION",
                respuesta.MensajeError ?? "No se pudo adoptar la resolución de gobierno.",
                respuesta.EsErrorTecnico);
        }

        var resolucion = respuesta.Resolucion;
        return new AdoptarResolucionRespuesta
        {
            Exito = true,
            Resolucion = new ResolucionAdoptadaContrato
            {
                ResolucionId = resolucion.ResolucionId.ToString("D"),
                SesionId = resolucion.SesionId.ToString("D"),
                Numero = resolucion.Numero,
                Materia = MapearMateriaAContrato(resolucion.Materia),
                Texto = resolucion.Texto,
                VotosFavor = resolucion.VotosFavor,
                VotosContra = resolucion.VotosContra,
                Abstenciones = resolucion.Abstenciones,
                VotoSecreto = resolucion.VotoSecreto,
                ArchivoId = resolucion.ArchivoId.ToString("D"),
                HuellaActaSha256 = resolucion.HuellaActaSha256,
                TamanoActaBytes = resolucion.TamanoActaBytes,
                TipoEfecto = resolucion.TipoEfecto switch
                {
                    TipoEfectoMonetarioResolucion.CrearConceptoCargo => TipoEfectoMonetarioResolucionContrato.TipoEfectoMonetarioCrearConceptoCargo,
                    TipoEfectoMonetarioResolucion.CondonarCargoSocio => TipoEfectoMonetarioResolucionContrato.TipoEfectoMonetarioCondonarCargoSocio,
                    _ => TipoEfectoMonetarioResolucionContrato.TipoEfectoMonetarioNinguno,
                },
                ConceptoCargoId = resolucion.ConceptoCargoId?.ToString("D") ?? string.Empty,
                CargoSocioCondonadoId = resolucion.CargoSocioCondonadoId?.ToString("D") ?? string.Empty,
                TipoMayoria = MapearTipoMayoriaAContrato(resolucion.TipoMayoria),
                VotoDirimentePresidente = resolucion.VotoDirimentePresidente,
                ClasificacionDecision = MapearClasificacionDecisionAContrato(resolucion.ClasificacionDecision),
            },
        };
    }

    private static bool IntentarParsearUuid(string? texto, out Guid valor)
    {
        if (Guid.TryParseExact(texto?.Trim(), "D", out var parsed) && parsed != Guid.Empty)
        {
            valor = parsed;
            return true;
        }

        valor = Guid.Empty;
        return false;
    }

    private static bool IntentarParsearFechaHoraUtc(string? texto, out DateTimeOffset valor)
    {
        var limpio = texto?.Trim();
        if (!string.IsNullOrEmpty(limpio)
            && (DateTimeOffset.TryParseExact(
                    limpio,
                    FormatosFechaHoraUtcZ,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal,
                    out var parsed)
                || DateTimeOffset.TryParseExact(
                    limpio,
                    FormatosFechaHoraUtcOffset,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out parsed))
            && parsed.Offset == TimeSpan.Zero)
        {
            valor = parsed;
            return true;
        }

        valor = default;
        return false;
    }

    private static bool IntentarParsearFecha(string? texto, out DateOnly valor) =>
        DateOnly.TryParseExact(texto?.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out valor);

    private static string? MapearClaseATexto(ClaseSesionContrato clase) => clase switch
    {
        ClaseSesionContrato.ClaseSesionOrdinaria => "ORDINARIA",
        ClaseSesionContrato.ClaseSesionExtraordinaria => "EXTRAORDINARIA",
        ClaseSesionContrato.ClaseSesionInformativa => "INFORMATIVA",
        _ => null,
    };

    private static ClaseSesionContrato MapearClaseAContrato(string clase) => clase switch
    {
        "ORDINARIA" => ClaseSesionContrato.ClaseSesionOrdinaria,
        "EXTRAORDINARIA" => ClaseSesionContrato.ClaseSesionExtraordinaria,
        "INFORMATIVA" => ClaseSesionContrato.ClaseSesionInformativa,
        _ => ClaseSesionContrato.ClaseSesionNoEspecificada,
    };

    private static string? MapearModalidadATexto(ModalidadSesionContrato modalidad) => modalidad switch
    {
        ModalidadSesionContrato.ModalidadSesionPresencial => "PRESENCIAL",
        ModalidadSesionContrato.ModalidadSesionVirtual => "VIRTUAL",
        _ => null,
    };

    private static ModalidadSesionContrato MapearModalidadAContrato(string modalidad) => modalidad switch
    {
        "PRESENCIAL" => ModalidadSesionContrato.ModalidadSesionPresencial,
        "VIRTUAL" => ModalidadSesionContrato.ModalidadSesionVirtual,
        _ => ModalidadSesionContrato.ModalidadSesionNoEspecificada,
    };

    private static string? MapearMateriaATexto(MateriaResolucionContrato materia) => materia switch
    {
        MateriaResolucionContrato.MateriaResolucionAprobacionEeff => "APROBACION_EEFF",
        MateriaResolucionContrato.MateriaResolucionCredito => "CREDITO",
        MateriaResolucionContrato.MateriaResolucionTasas => "TASAS",
        MateriaResolucionContrato.MateriaResolucionExcedentes => "EXCEDENTES",
        MateriaResolucionContrato.MateriaResolucionAuditor => "AUDITOR",
        MateriaResolucionContrato.MateriaResolucionExclusion => "EXCLUSION",
        MateriaResolucionContrato.MateriaResolucionReglamento => "REGLAMENTO",
        MateriaResolucionContrato.MateriaResolucionOtra => "OTRA",
        _ => null,
    };

    private static MateriaResolucionContrato MapearMateriaAContrato(string materia) => materia switch
    {
        "APROBACION_EEFF" => MateriaResolucionContrato.MateriaResolucionAprobacionEeff,
        "CREDITO" => MateriaResolucionContrato.MateriaResolucionCredito,
        "TASAS" => MateriaResolucionContrato.MateriaResolucionTasas,
        "EXCEDENTES" => MateriaResolucionContrato.MateriaResolucionExcedentes,
        "AUDITOR" => MateriaResolucionContrato.MateriaResolucionAuditor,
        "EXCLUSION" => MateriaResolucionContrato.MateriaResolucionExclusion,
        "REGLAMENTO" => MateriaResolucionContrato.MateriaResolucionReglamento,
        "OTRA" => MateriaResolucionContrato.MateriaResolucionOtra,
        _ => MateriaResolucionContrato.MateriaResolucionNoEspecificada,
    };

    private static string? MapearTipoMayoriaATexto(TipoMayoriaResolucionContrato tipoMayoria) => tipoMayoria switch
    {
        TipoMayoriaResolucionContrato.TipoMayoriaSimple => "MAYORIA_SIMPLE",
        TipoMayoriaResolucionContrato.TipoMayoriaCalificadaDosTerciosAsistentes => "MAYORIA_CALIFICADA_DOS_TERCIOS_ASISTENTES",
        TipoMayoriaResolucionContrato.TipoMayoriaCalificadaDosTerciosHabilitados => "MAYORIA_CALIFICADA_DOS_TERCIOS_HABILITADOS",
        _ => null,
    };

    private static TipoMayoriaResolucionContrato MapearTipoMayoriaAContrato(string tipoMayoria) => tipoMayoria switch
    {
        "MAYORIA_SIMPLE" => TipoMayoriaResolucionContrato.TipoMayoriaSimple,
        "MAYORIA_CALIFICADA_DOS_TERCIOS_ASISTENTES" => TipoMayoriaResolucionContrato.TipoMayoriaCalificadaDosTerciosAsistentes,
        "MAYORIA_CALIFICADA_DOS_TERCIOS_HABILITADOS" => TipoMayoriaResolucionContrato.TipoMayoriaCalificadaDosTerciosHabilitados,
        _ => TipoMayoriaResolucionContrato.TipoMayoriaNoEspecificada,
    };

    private static string? MapearClasificacionDecisionATexto(ClasificacionDecisionResolucionContrato clasificacion) => clasificacion switch
    {
        ClasificacionDecisionResolucionContrato.ClasificacionDecisionOrdinaria => "ORDINARIA",
        ClasificacionDecisionResolucionContrato.ClasificacionDecisionEleccionORemocionDignatario => "ELECCION_O_REMOCION_DIGNATARIO",
        ClasificacionDecisionResolucionContrato.ClasificacionDecisionExclusionSocio => "EXCLUSION_SOCIO",
        ClasificacionDecisionResolucionContrato.ClasificacionDecisionDisolucionVoluntaria => "DISOLUCION_VOLUNTARIA",
        _ => null,
    };

    private static ClasificacionDecisionResolucionContrato MapearClasificacionDecisionAContrato(string clasificacion) => clasificacion switch
    {
        "ORDINARIA" => ClasificacionDecisionResolucionContrato.ClasificacionDecisionOrdinaria,
        "ELECCION_O_REMOCION_DIGNATARIO" => ClasificacionDecisionResolucionContrato.ClasificacionDecisionEleccionORemocionDignatario,
        "EXCLUSION_SOCIO" => ClasificacionDecisionResolucionContrato.ClasificacionDecisionExclusionSocio,
        "DISOLUCION_VOLUNTARIA" => ClasificacionDecisionResolucionContrato.ClasificacionDecisionDisolucionVoluntaria,
        _ => ClasificacionDecisionResolucionContrato.ClasificacionDecisionNoEspecificada,
    };

    private static string? MapearClasificacionATexto(ClasificacionActaContrato clasificacion) => clasificacion switch
    {
        ClasificacionActaContrato.ClasificacionActaPublica => "PUBLICA",
        ClasificacionActaContrato.ClasificacionActaInterna => "INTERNA",
        ClasificacionActaContrato.ClasificacionActaConfidencial => "CONFIDENCIAL",
        _ => null,
    };

    private static RegistrarSesionRespuesta FalloSesion(string codigo, string mensaje, bool esTecnico) =>
        new()
        {
            Exito = false,
            Error = CrearError(codigo, mensaje, esTecnico),
        };

    private static AdoptarResolucionRespuesta FalloResolucion(string codigo, string mensaje, bool esTecnico) =>
        new()
        {
            Exito = false,
            Error = CrearError(codigo, mensaje, esTecnico),
        };

    private static Contratos.Comun.Error CrearError(string codigo, string mensaje, bool esTecnico) =>
        new()
        {
            Codigo = codigo,
            Mensaje = mensaje,
            Tipo = esTecnico ? TipoError.Tecnico : TipoError.Funcional,
        };
}
