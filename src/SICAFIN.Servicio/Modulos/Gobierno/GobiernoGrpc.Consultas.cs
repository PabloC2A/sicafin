using System.Globalization;
using Grpc.Core;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Gobierno;
using SICAFIN.Contratos.D4;
using SICAFIN.Servicio.Modulos.Comun;

namespace SICAFIN.Servicio.Modulos.Gobierno;

public sealed partial class GobiernoGrpc
{
    private static readonly string[] RolesConsultaGobierno =
        ["REPRESENTANTE_LEGAL", "ADMINISTRADOR_SISTEMA", "AUDITOR"];

    private static readonly string[] PermisosConsultaGobierno =
    [
        ServicioRegistrarSesionYResoluciones.PermisoRegistrarSesionYResoluciones,
        ServicioPosesionarDignatario.PermisoPosesionarDignatario,
        "d4.verificar_requisitos_del_cargo",
        "d4.multar_socio",
    ];

    /// <summary>Consulta los órganos institucionales registrados en <c>gob_organo</c>.</summary>
    public override async Task<ConsultarOrganosRespuesta> ConsultarOrganos(
        ConsultarOrganosSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (ejecutorConsultas is not null)
        {
            var autorizacion = await ejecutorConsultas.AutorizarParaServicioAsync(
                EjecutorConsultaAutorizada.PoliticaAlgunoDe(
                    "No cuenta con autorización vigente para consultar órganos de gobierno.",
                    RolesConsultaGobierno,
                    PermisosConsultaGobierno),
                context.CancellationToken).ConfigureAwait(false);
            if (autorizacion.EsFallo)
            {
                return new ConsultarOrganosRespuesta
                {
                    Exito = false,
                    Error = CrearError(autorizacion.Error!.Codigo, autorizacion.Error.Mensaje, autorizacion.Error.EsTecnico),
                };
            }
        }

        string? tipoFiltro = null;
        if (request.Tipo != TipoOrganoContrato.TipoOrganoNoEspecificado)
        {
            tipoFiltro = MapearTipoOrganoATexto(request.Tipo);
            if (tipoFiltro is null)
            {
                return new ConsultarOrganosRespuesta
                {
                    Exito = false,
                    Error = CrearError("E-GOB-TIPO-ORGANO", "El tipo de órgano indicado para el filtro no es válido.", false),
                };
            }
        }

        var ejecutor = ConsultasGrpcComun.ResolverConsultas(consultas, context);
        if (ejecutor is null)
        {
            return new ConsultarOrganosRespuesta { Exito = true };
        }

        var patron = ConsultasGrpcComun.NormalizarFiltroLike(request.FiltroTexto);
        var filas = await ejecutor.Consultar<FilaOrgano>(
            """
            SELECT organo_id AS OrganoId,
                   tipo AS Tipo,
                   es_unipersonal AS EsUnipersonal,
                   modalidad_asamblea AS ModalidadAsamblea
            FROM gob_organo
            WHERE (@tipo IS NULL OR tipo = @tipo)
              AND (@patron IS NULL OR tipo LIKE @patron ESCAPE '\' OR modalidad_asamblea LIKE @patron ESCAPE '\')
            ORDER BY tipo ASC, modalidad_asamblea ASC, organo_id ASC
            LIMIT @limite;
            """,
            new
            {
                tipo = tipoFiltro,
                patron,
                limite = ConsultasGrpcComun.LimiteConsultaFilas,
            },
            context.CancellationToken).ConfigureAwait(false);

        var respuesta = new ConsultarOrganosRespuesta { Exito = true };
        respuesta.Organos.AddRange(filas.Select(f => new OrganoRegistradoContrato
        {
            OrganoId = f.OrganoId.ToString("D"),
            Tipo = MapearTipoOrganoAContrato(f.Tipo),
            EsUnipersonal = f.EsUnipersonal,
            ModalidadAsamblea = MapearModalidadAsambleaAContrato(f.ModalidadAsamblea),
        }));
        return respuesta;
    }

    /// <summary>Consulta las sesiones y resoluciones adoptadas en los órganos institucionales.</summary>
    public override async Task<ConsultarSesionesYResolucionesRespuesta> ConsultarSesionesYResoluciones(
        ConsultarSesionesYResolucionesSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (ejecutorConsultas is not null)
        {
            var autorizacion = await ejecutorConsultas.AutorizarParaServicioAsync(
                EjecutorConsultaAutorizada.PoliticaAlgunoDe(
                    "No cuenta con autorización vigente para consultar sesiones y resoluciones de gobierno.",
                    RolesConsultaGobierno,
                    PermisosConsultaGobierno),
                context.CancellationToken).ConfigureAwait(false);
            if (autorizacion.EsFallo)
            {
                return new ConsultarSesionesYResolucionesRespuesta
                {
                    Exito = false,
                    Error = CrearError(autorizacion.Error!.Codigo, autorizacion.Error.Mensaje, autorizacion.Error.EsTecnico),
                };
            }
        }

        Guid? organoId = null;
        if (!string.IsNullOrWhiteSpace(request.OrganoId))
        {
            if (!IntentarParsearUuid(request.OrganoId, out var parseado))
            {
                return new ConsultarSesionesYResolucionesRespuesta
                {
                    Exito = false,
                    Error = CrearError("E-GOB-ORGANO-REQUERIDO", "El identificador del órgano no tiene el formato UUID requerido.", false),
                };
            }

            organoId = parseado;
        }

        DateOnly? fechaDesde = null;
        if (!string.IsNullOrWhiteSpace(request.FechaDesde))
        {
            if (!IntentarParsearFecha(request.FechaDesde, out var desde))
            {
                return new ConsultarSesionesYResolucionesRespuesta
                {
                    Exito = false,
                    Error = CrearError("E-GOB-FECHA-INVALIDA", "La fecha desde debe tener formato yyyy-MM-dd.", false),
                };
            }

            fechaDesde = desde;
        }

        DateOnly? fechaHasta = null;
        if (!string.IsNullOrWhiteSpace(request.FechaHasta))
        {
            if (!IntentarParsearFecha(request.FechaHasta, out var hasta))
            {
                return new ConsultarSesionesYResolucionesRespuesta
                {
                    Exito = false,
                    Error = CrearError("E-GOB-FECHA-INVALIDA", "La fecha hasta debe tener formato yyyy-MM-dd.", false),
                };
            }

            fechaHasta = hasta;
        }

        var ejecutor = ConsultasGrpcComun.ResolverConsultas(consultas, context);
        if (ejecutor is null)
        {
            return new ConsultarSesionesYResolucionesRespuesta { Exito = true };
        }

        var patron = ConsultasGrpcComun.NormalizarFiltroLike(request.FiltroTexto);
        var soloQuorum = request.SoloConQuorum ? 1 : 0;

        var sesiones = await ejecutor.Consultar<FilaSesion>(
            """
            SELECT s.sesion_id AS SesionId,
                   s.organo_id AS OrganoId,
                   o.tipo AS TipoOrgano,
                   s.clase AS Clase,
                   s.modalidad AS Modalidad,
                   s.inicio AS InicioUtc,
                   s.fin AS FinUtc,
                   s.socios_habilitados AS SociosHabilitados,
                   s.presentes AS Presentes,
                   s.quorum AS Quorum,
                   s.convocatoria_numero AS ConvocatoriaNumero
            FROM gob_sesion s
            JOIN gob_organo o ON o.organo_id = s.organo_id
            WHERE (@organoId IS NULL OR s.organo_id = @organoId)
              AND (@soloQuorum = 0 OR s.quorum = 1)
              AND (@fechaDesde IS NULL OR substr(s.inicio, 1, 10) >= @fechaDesde)
              AND (@fechaHasta IS NULL OR substr(s.inicio, 1, 10) <= @fechaHasta)
              AND (@patron IS NULL
                   OR o.tipo LIKE @patron ESCAPE '\'
                   OR s.clase LIKE @patron ESCAPE '\'
                   OR s.modalidad LIKE @patron ESCAPE '\')
            ORDER BY s.inicio DESC, s.sesion_id DESC
            LIMIT @limite;
            """,
            new
            {
                organoId,
                soloQuorum,
                fechaDesde,
                fechaHasta,
                patron,
                limite = ConsultasGrpcComun.LimiteConsultaFilas,
            },
            context.CancellationToken).ConfigureAwait(false);

        var resoluciones = await ejecutor.Consultar<FilaResolucion>(
            """
            SELECT r.resolucion_id AS ResolucionId,
                   r.sesion_id AS SesionId,
                   s.organo_id AS OrganoId,
                   o.tipo AS TipoOrgano,
                   s.inicio AS SesionInicioUtc,
                   r.numero AS Numero,
                   r.materia AS Materia,
                   r.texto AS Texto,
                   r.votos_favor AS VotosFavor,
                   r.votos_contra AS VotosContra,
                   r.abstenciones AS Abstenciones,
                   r.voto_secreto AS VotoSecreto,
                   r.archivo_id AS ArchivoId,
                   COALESCE(a.nombre, '') AS NombreArchivo,
                   COALESCE(a.huella, '') AS HuellaActaSha256,
                   COALESCE(a.tamano_bytes, 0) AS TamanoActaBytes
            FROM gob_resolucion_organo r
            JOIN gob_sesion s ON s.sesion_id = r.sesion_id
            JOIN gob_organo o ON o.organo_id = s.organo_id
            LEFT JOIN cmp_archivo_digital a ON a.archivo_id = r.archivo_id
            WHERE (@organoId IS NULL OR s.organo_id = @organoId)
              AND (@soloQuorum = 0 OR s.quorum = 1)
              AND (@fechaDesde IS NULL OR substr(s.inicio, 1, 10) >= @fechaDesde)
              AND (@fechaHasta IS NULL OR substr(s.inicio, 1, 10) <= @fechaHasta)
              AND (@patron IS NULL
                   OR r.numero LIKE @patron ESCAPE '\'
                   OR r.materia LIKE @patron ESCAPE '\'
                   OR r.texto LIKE @patron ESCAPE '\'
                   OR o.tipo LIKE @patron ESCAPE '\'
                   OR COALESCE(a.nombre, '') LIKE @patron ESCAPE '\')
            ORDER BY s.inicio DESC, r.numero ASC
            LIMIT @limite;
            """,
            new
            {
                organoId,
                soloQuorum,
                fechaDesde,
                fechaHasta,
                patron,
                limite = ConsultasGrpcComun.LimiteConsultaFilas,
            },
            context.CancellationToken).ConfigureAwait(false);

        var respuesta = new ConsultarSesionesYResolucionesRespuesta { Exito = true };
        respuesta.Sesiones.AddRange(sesiones.Select(s => new SesionConsultaResumen
        {
            SesionId = s.SesionId.ToString("D"),
            OrganoId = s.OrganoId.ToString("D"),
            TipoOrgano = MapearTipoOrganoAContrato(s.TipoOrgano),
            Clase = MapearClaseAContrato(s.Clase),
            Modalidad = MapearModalidadAContrato(s.Modalidad),
            InicioUtc = s.InicioUtc.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
            FinUtc = s.FinUtc?.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture) ?? string.Empty,
            SociosHabilitados = s.SociosHabilitados,
            Presentes = s.Presentes,
            Quorum = s.Quorum,
            ConvocatoriaNumero = s.ConvocatoriaNumero,
        }));
        respuesta.Resoluciones.AddRange(resoluciones.Select(r => new ResolucionConsultaResumen
        {
            ResolucionId = r.ResolucionId.ToString("D"),
            SesionId = r.SesionId.ToString("D"),
            OrganoId = r.OrganoId.ToString("D"),
            TipoOrgano = MapearTipoOrganoAContrato(r.TipoOrgano),
            SesionInicioUtc = r.SesionInicioUtc.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
            Numero = r.Numero,
            Materia = MapearMateriaAContrato(r.Materia),
            Texto = r.Texto,
            VotosFavor = r.VotosFavor,
            VotosContra = r.VotosContra,
            Abstenciones = r.Abstenciones,
            VotoSecreto = r.VotoSecreto,
            ArchivoId = r.ArchivoId?.ToString("D") ?? string.Empty,
            NombreArchivo = r.NombreArchivo,
            HuellaActaSha256 = r.HuellaActaSha256,
            TamanoActaBytes = r.TamanoActaBytes,
        }));
        return respuesta;
    }

    private sealed class FilaOrgano
    {
        public Guid OrganoId { get; init; }
        public string Tipo { get; init; } = string.Empty;
        public bool EsUnipersonal { get; init; }
        public string ModalidadAsamblea { get; init; } = string.Empty;
    }

    private sealed class FilaSesion
    {
        public Guid SesionId { get; init; }
        public Guid OrganoId { get; init; }
        public string TipoOrgano { get; init; } = string.Empty;
        public string Clase { get; init; } = string.Empty;
        public string Modalidad { get; init; } = string.Empty;
        public DateTimeOffset InicioUtc { get; init; }
        public DateTimeOffset? FinUtc { get; init; }
        public int SociosHabilitados { get; init; }
        public int Presentes { get; init; }
        public bool Quorum { get; init; }
        public int ConvocatoriaNumero { get; init; }
    }

    private sealed class FilaResolucion
    {
        public Guid ResolucionId { get; init; }
        public Guid SesionId { get; init; }
        public Guid OrganoId { get; init; }
        public string TipoOrgano { get; init; } = string.Empty;
        public DateTimeOffset SesionInicioUtc { get; init; }
        public string Numero { get; init; } = string.Empty;
        public string Materia { get; init; } = string.Empty;
        public string Texto { get; init; } = string.Empty;
        public int VotosFavor { get; init; }
        public int VotosContra { get; init; }
        public int Abstenciones { get; init; }
        public bool VotoSecreto { get; init; }
        public Guid? ArchivoId { get; init; }
        public string NombreArchivo { get; init; } = string.Empty;
        public string HuellaActaSha256 { get; init; } = string.Empty;
        public long TamanoActaBytes { get; init; }
    }
}
