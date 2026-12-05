using System.Globalization;
using Grpc.Core;
using Microsoft.AspNetCore.RateLimiting;
using SICAFIN.Aplicacion.D4;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.D4;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Servicio.Host;

namespace SICAFIN.Servicio.Modulos.D4;

/// <summary>
/// Adaptador gRPC del módulo D4 Gobierno (<c>SCRUM-43 / CU-D4.3</c>);
/// valida sintaxis estricta de transporte y delega la lógica transaccional en la capa de Aplicación.
/// </summary>
[EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
public sealed partial class GobiernoGrpc(
    ServicioRegistrarSesionYResoluciones servicio,
    ConsultaSql? consultas = null,
    ServicioVerificarRequisitosDelCargo? verificacionRequisitos = null)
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

    /// <summary>Registra un órgano institucional antes de su primera sesión (Flujo 1a / CA-11, DEC-101).</summary>
    public override async Task<RegistrarOrganoRespuesta> RegistrarOrgano(
        RegistrarOrganoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!IntentarParsearUuid(request.ComandoId?.Valor, out var comandoId))
        {
            return FalloOrgano("E-COM-COMANDO-ID", "El identificador del comando no tiene el formato UUID requerido.", false);
        }

        var tipo = MapearTipoOrganoATexto(request.Tipo);
        if (tipo is null)
        {
            return FalloOrgano("E-GOB-TIPO-ORGANO", "Debe especificar un tipo de órgano válido.", false);
        }

        var modalidad = MapearModalidadAsambleaATexto(request.ModalidadAsamblea);
        if (modalidad is null)
        {
            return FalloOrgano("E-GOB-MODALIDAD-ASAMBLEA", "Debe especificar una modalidad de asamblea válida.", false);
        }

        var respuesta = await servicio.RegistrarOrganoParaServicio(
            new RegistrarOrganoComando(comandoId, tipo, request.EsUnipersonal, modalidad),
            context.CancellationToken).ConfigureAwait(false);

        if (!respuesta.Exito || respuesta.Organo is null)
        {
            return FalloOrgano(
                respuesta.CodigoError ?? "E-GOB-ORGANO",
                respuesta.MensajeError ?? "No se pudo registrar el órgano institucional.",
                respuesta.EsErrorTecnico);
        }

        var organo = respuesta.Organo;
        return new RegistrarOrganoRespuesta
        {
            Exito = true,
            Organo = new OrganoRegistradoContrato
            {
                OrganoId = organo.OrganoId.ToString("D"),
                Tipo = MapearTipoOrganoAContrato(organo.Tipo),
                EsUnipersonal = organo.EsUnipersonal,
                ModalidadAsamblea = MapearModalidadAsambleaAContrato(organo.ModalidadAsamblea),
            },
        };
    }

    /// <summary>Registra una sesión de órgano institucional por conteos evaluando su quórum (CA-1, CA-2, CA-6, DEC-102).</summary>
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
                request.ConvocatoriaNumero),
            context.CancellationToken).ConfigureAwait(false);

        if (!respuesta.Exito || respuesta.Sesion is null)
        {
            return FalloSesion(
                respuesta.CodigoError ?? "E-GOB-SESION",
                respuesta.MensajeError ?? "No se pudo registrar la sesión del órgano.",
                respuesta.EsErrorTecnico);
        }

        var sesion = respuesta.Sesion;
        return new RegistrarSesionRespuesta
        {
            Exito = true,
            Sesion = new SesionRegistradaContrato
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
            },
        };
    }

    /// <summary>Adopta una resolución con acta digital firmada y efecto monetario opcional (CA-1, CA-5..CA-10).</summary>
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
                VotoDirimentePresidente = resolucion.VotoDirimentePresidente,
            },
        };
    }

    /// <summary>Consulta requisitos vigentes, pendientes y composición del órgano para un dignatario (<c>CU-D4.2</c>).</summary>
    public override async Task<ConsultarRequisitosDignatarioRespuesta> ConsultarRequisitosDignatario(
        ConsultarRequisitosDignatarioSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!IntentarParsearUuid(request.DignatarioId, out var dignatarioId))
        {
            return FalloConsultarRequisitos("E-GOB-DIGNATARIO", "El identificador del dignatario no tiene el formato UUID requerido.", false);
        }

        var servicioRequisitos = ResolverServicioRequisitos(context);
        if (servicioRequisitos is null)
        {
            return FalloConsultarRequisitos("E-GOB-SERVICIO-NO-DISPONIBLE", "El servicio de verificación de requisitos no está configurado.", true);
        }

        var respuesta = await servicioRequisitos.ConsultarRequisitosDignatarioParaServicio(
            dignatarioId,
            context.CancellationToken).ConfigureAwait(false);

        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return FalloConsultarRequisitos(
                respuesta.Error?.Codigo ?? "E-GOB-CONSULTA",
                respuesta.Error?.Mensaje ?? "No se pudieron consultar los requisitos del dignatario.",
                respuesta.Error?.EsTecnico ?? false);
        }

        var datos = respuesta.Datos;
        var salida = new ConsultarRequisitosDignatarioRespuesta
        {
            Exito = true,
            DignatarioId = datos.DignatarioId.ToString("D"),
            OrganoId = datos.OrganoId.ToString("D"),
            TipoOrgano = MapearTipoOrganoAContrato(datos.TipoOrgano),
            CargoDignatario = datos.CargoDignatario,
            GrupoId = datos.GrupoId.ToString("D"),
            CodigoGrupo = datos.CodigoGrupo,
            FechaOperativa = datos.FechaOperativa.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ComposicionOrgano = MapearComposicionAContrato(datos.ComposicionOrgano),
        };
        salida.RequisitosVigentes.AddRange(datos.RequisitosVigentes.Select(MapearRequisitoAContrato));
        salida.RequisitosPendientes.AddRange(datos.RequisitosPendientes.Select(MapearRequisitoAContrato));
        return salida;
    }

    /// <summary>Registra la verificación de un requisito de cargo con respaldo documental (<c>CU-D4.2</c>).</summary>
    public override async Task<VerificarRequisitoRespuesta> VerificarRequisito(
        VerificarRequisitoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!IntentarParsearUuid(request.ComandoId?.Valor, out var comandoId))
        {
            return FalloVerificarRequisito("E-COM-COMANDO-ID", "El identificador del comando no tiene el formato UUID requerido.", false);
        }

        if (!IntentarParsearUuid(request.DignatarioId, out var dignatarioId))
        {
            return FalloVerificarRequisito("E-GOB-DIGNATARIO", "El identificador del dignatario no tiene el formato UUID requerido.", false);
        }

        if (!IntentarParsearUuid(request.RequisitoId, out var requisitoId))
        {
            return FalloVerificarRequisito("E-GOB-VERIFICACION", "El identificador del requisito no tiene el formato UUID requerido.", false);
        }

        if (request.Respaldo is null)
        {
            return FalloVerificarRequisito("E-GOB-RESPALDO-REQUERIDO", "Debe adjuntar los datos del respaldo documental.", false);
        }

        var clasificacion = MapearClasificacionATexto(request.Respaldo.Clasificacion);
        if (clasificacion is null)
        {
            return FalloVerificarRequisito("E-CMP-CLASIFICACION", "Debe especificar una clasificación documental válida para el respaldo.", false);
        }

        if (!IntentarParsearUuid(request.Respaldo.PoliticaRetencionId, out var politicaId))
        {
            return FalloVerificarRequisito("E-CMP-POLITICA-RETENCION", "El identificador de la política de retención no tiene formato UUID válido.", false);
        }

        DateOnly? conservarHasta = null;
        if (!string.IsNullOrWhiteSpace(request.Respaldo.ConservarHasta))
        {
            if (!IntentarParsearFecha(request.Respaldo.ConservarHasta, out var fecha))
            {
                return FalloVerificarRequisito("E-CMP-FECHA-INVALIDA", "La fecha conservar_hasta del respaldo debe tener formato yyyy-MM-dd.", false);
            }

            conservarHasta = fecha;
        }

        long? tamanoDeclarado = null;
        if (request.Respaldo.HasTamanoBytesDeclarado)
        {
            if (request.Respaldo.TamanoBytesDeclarado < 0)
            {
                return FalloVerificarRequisito("E-CMP-TAMANO-INCONSISTENTE", "El tamaño declarado para el respaldo no puede ser negativo.", false);
            }

            tamanoDeclarado = request.Respaldo.TamanoBytesDeclarado;
        }

        var servicioRequisitos = ResolverServicioRequisitos(context);
        if (servicioRequisitos is null)
        {
            return FalloVerificarRequisito("E-GOB-SERVICIO-NO-DISPONIBLE", "El servicio de verificación de requisitos no está configurado.", true);
        }

        var comando = new VerificarRequisitoComando(
            comandoId,
            dignatarioId,
            requisitoId,
            request.Cumple,
            string.IsNullOrWhiteSpace(request.Observacion) ? null : request.Observacion,
            new RespaldoRequisitoEntrada(
                request.Respaldo.NombreArchivo,
                clasificacion,
                request.Respaldo.Contenido.Memory,
                politicaId,
                string.IsNullOrWhiteSpace(request.Respaldo.HuellaSha256Esperada) ? null : request.Respaldo.HuellaSha256Esperada,
                tamanoDeclarado,
                conservarHasta));

        var respuesta = await servicioRequisitos.VerificarRequisitoParaServicio(comando, context.CancellationToken)
            .ConfigureAwait(false);

        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return FalloVerificarRequisito(
                respuesta.Error?.Codigo ?? "E-GOB-VERIFICACION",
                respuesta.Error?.Mensaje ?? "No se pudo registrar la verificación del requisito.",
                respuesta.Error?.EsTecnico ?? false);
        }

        var datos = respuesta.Datos;
        var verificacion = new VerificacionRequisitoContrato
        {
            VerificacionId = datos.VerificacionId.ToString("D"),
            DignatarioId = datos.DignatarioId.ToString("D"),
            RequisitoId = datos.RequisitoId.ToString("D"),
            GrupoId = datos.GrupoId.ToString("D"),
            CodigoGrupo = datos.CodigoGrupo,
            Fecha = datos.Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Cumple = datos.Cumple,
            ArchivoId = datos.ArchivoId.ToString("D"),
            HuellaRespaldoSha256 = datos.HuellaRespaldoSha256,
            TamanoRespaldoBytes = datos.TamanoRespaldoBytes,
            ResponsableId = datos.ResponsableId.ToString("D"),
            Observacion = datos.Observacion ?? string.Empty,
            ComposicionOrgano = MapearComposicionAContrato(datos.ComposicionOrgano),
        };
        verificacion.RequisitosPendientes.AddRange(datos.RequisitosPendientes.Select(MapearRequisitoAContrato));

        return new VerificarRequisitoRespuesta
        {
            Exito = true,
            Verificacion = verificacion,
        };
    }

    private ServicioVerificarRequisitosDelCargo? ResolverServicioRequisitos(ServerCallContext context)
    {
        if (verificacionRequisitos is not null)
        {
            return verificacionRequisitos;
        }

        try
        {
            return context.GetHttpContext()?.RequestServices?.GetService<ServicioVerificarRequisitosDelCargo>();
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    private static RequisitoCargoContrato MapearRequisitoAContrato(RequisitoCargoDto r) =>
        new()
        {
            RequisitoId = r.RequisitoId.ToString("D"),
            CargoNormativo = r.CargoNormativo,
            Requisito = r.Requisito,
            VigenteDesde = r.VigenteDesde.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            VigenteHasta = r.VigenteHasta?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty,
        };

    private static ComposicionOrganoContrato MapearComposicionAContrato(ComposicionOrganoDto c) =>
        new()
        {
            Evaluable = c.Evaluable,
            Cumple = c.Cumple,
            Exigidos = c.Exigidos,
            Principales = c.Principales,
            Suplentes = c.Suplentes,
        };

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

    private static string? MapearTipoOrganoATexto(TipoOrganoContrato tipo) => tipo switch
    {
        TipoOrganoContrato.TipoOrganoGobierno => "GOBIERNO",
        TipoOrganoContrato.TipoOrganoDirectivo => "DIRECTIVO",
        TipoOrganoContrato.TipoOrganoControl => "CONTROL",
        TipoOrganoContrato.TipoOrganoComiteCredito => "COMITE_CREDITO",
        TipoOrganoContrato.TipoOrganoElectoral => "ELECTORAL",
        TipoOrganoContrato.TipoOrganoCumplimiento => "CUMPLIMIENTO",
        _ => null,
    };

    private static TipoOrganoContrato MapearTipoOrganoAContrato(string tipo) => tipo switch
    {
        "GOBIERNO" => TipoOrganoContrato.TipoOrganoGobierno,
        "DIRECTIVO" => TipoOrganoContrato.TipoOrganoDirectivo,
        "CONTROL" => TipoOrganoContrato.TipoOrganoControl,
        "COMITE_CREDITO" => TipoOrganoContrato.TipoOrganoComiteCredito,
        "ELECTORAL" => TipoOrganoContrato.TipoOrganoElectoral,
        "CUMPLIMIENTO" => TipoOrganoContrato.TipoOrganoCumplimiento,
        _ => TipoOrganoContrato.TipoOrganoNoEspecificado,
    };

    private static string? MapearModalidadAsambleaATexto(ModalidadAsambleaContrato modalidad) => modalidad switch
    {
        ModalidadAsambleaContrato.ModalidadAsambleaSocios => "SOCIOS",
        ModalidadAsambleaContrato.ModalidadAsambleaRepresentantes => "REPRESENTANTES",
        _ => null,
    };

    private static ModalidadAsambleaContrato MapearModalidadAsambleaAContrato(string modalidad) => modalidad switch
    {
        "SOCIOS" => ModalidadAsambleaContrato.ModalidadAsambleaSocios,
        "REPRESENTANTES" => ModalidadAsambleaContrato.ModalidadAsambleaRepresentantes,
        _ => ModalidadAsambleaContrato.ModalidadAsambleaNoEspecificada,
    };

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
        MateriaResolucionContrato.MateriaResolucionEleccion => "ELECCION",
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
        "ELECCION" => MateriaResolucionContrato.MateriaResolucionEleccion,
        "REGLAMENTO" => MateriaResolucionContrato.MateriaResolucionReglamento,
        "OTRA" => MateriaResolucionContrato.MateriaResolucionOtra,
        _ => MateriaResolucionContrato.MateriaResolucionNoEspecificada,
    };

    private static string? MapearClasificacionATexto(ClasificacionActaContrato clasificacion) => clasificacion switch
    {
        ClasificacionActaContrato.ClasificacionActaPublica => "PUBLICA",
        ClasificacionActaContrato.ClasificacionActaInterna => "INTERNA",
        ClasificacionActaContrato.ClasificacionActaConfidencial => "CONFIDENCIAL",
        _ => null,
    };

    private static RegistrarOrganoRespuesta FalloOrgano(string codigo, string mensaje, bool esTecnico) =>
        new()
        {
            Exito = false,
            Error = CrearError(codigo, mensaje, esTecnico),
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

    private static ConsultarRequisitosDignatarioRespuesta FalloConsultarRequisitos(string codigo, string mensaje, bool esTecnico) =>
        new()
        {
            Exito = false,
            Error = CrearError(codigo, mensaje, esTecnico),
        };

    private static VerificarRequisitoRespuesta FalloVerificarRequisito(string codigo, string mensaje, bool esTecnico) =>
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
