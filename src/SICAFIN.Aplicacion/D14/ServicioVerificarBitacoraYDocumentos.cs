using System.Data.Common;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.AuditoriaInterna;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Aplicacion.Puertos.TiposCompartidos;
using SICAFIN.Dominio.AuditoriaInterna;

using SICAFIN.Dominio.Comun;

using SICAFIN.Dominio.GestionDocumental;


namespace SICAFIN.Aplicacion.D14;

/// <summary>
/// Consulta de solo lectura para verificar la cadena SHA-256 de la bitácora, sus sellos y
/// la muestra de documentos digitales (<c>SCRUM-118 / CU-D14.4</c>).
/// </summary>
public sealed record VerificarBitacoraYDocumentosConsulta(
    long? EventoDesde = null,
    long? EventoHasta = null,
    IReadOnlyList<Guid>? ArchivoIds = null,
    long TamanoMuestraDocumentos = 25,
    bool VerificarSellos = true);

/// <summary>Detalle de una inconsistencia detectada en la cadena de bitácora (solo primitivos).</summary>
public sealed record EventoCadenaRotaDto(
    long EventoId,
    string Motivo);

/// <summary>Resultado determinista de verificación de un sello de bitácora (solo primitivos).</summary>
public sealed record SelloVerificadoDto(
    Guid SelloId,
    DateOnly Fecha,
    long EventoDesde,
    long EventoHasta,
    long CantidadEventos,
    string HashRaizEsperado,
    string? HashRaizCalculado,
    bool Integro,
    string? Motivo);

/// <summary>Resultado determinista de verificación SHA-256 de un respaldo digital en disco (solo primitivos).</summary>
public sealed record DocumentoVerificadoDto(
    Guid ArchivoId,
    string Nombre,
    string HuellaEsperada,
    string? HuellaCalculada,
    long TamanoEsperadoBytes,
    long? TamanoCalculadoBytes,
    bool ExisteEnDisco,
    bool Integro,
    string? Motivo);

/// <summary>
/// Dictamen consolidado de integridad de bitácora, sellos y documentos libre de tipos de
/// <c>SICAFIN.Dominio</c> (<c>ADR-034</c>, <c>SCRUM-118 / CU-D14.4</c>).
/// </summary>
public sealed record DictamenIntegridadBitacoraYDocumentosDto(
    bool EsIntegro,
    bool CadenaBitacoraIntegra,
    bool VistaCadenaRotaVacia,
    bool SellosIntegros,
    bool DocumentosIntegros,
    long CantidadEventosVerificados,
    long? PrimerEventoId,
    long? UltimoEventoId,
    string? UltimoHashActual,
    IReadOnlyList<long> EventosEnVistaCadenaRota,
    IReadOnlyList<EventoCadenaRotaDto> InconsistenciasCadena,
    long CantidadSellosVerificados,
    IReadOnlyList<SelloVerificadoDto> Sellos,
    long CantidadDocumentosVerificados,
    IReadOnlyList<DocumentoVerificadoDto> Documentos);

/// <summary>
/// Caso de uso <c>CU-D14.4 Verificar bitácora y documentos</c> (<c>SD-D14.4</c>, <c>SCRUM-118</c>):
/// consulta en solo lectura dentro de <c>IUnidadDeTrabajo</c> (<c>BEGIN IMMEDIATE</c>) sin mutar filas
/// ni invocar <c>YaProcesado</c>, recalculando la cadena SHA-256 de <c>aud_bitacora_auditoria</c>,
/// comprobando <c>v_aud_cadena_rota</c>, verificando los sellos de <c>aud_sello_bitacora</c> y
/// contrastando las huellas SHA-256 de los archivos digitales en disco (<c>SEPS-2025-0174 Art. 53</c>).
/// </summary>
public sealed class ServicioVerificarBitacoraYDocumentos(
    IUnidadDeTrabajo unidadDeTrabajo,
    IVerificacionBitacoraYDocumentosRepositorio verificacionRepositorio,
    IEventoBitacoraRepositorio eventosRepositorio,
    IAlmacenArchivoDigital almacenArchivos,
    ISesionUsuarioRepositorio sesiones,
    ISesion sesion,
    ITraductorErrores traductorErrores)
{
    public const string RolAuditor = Auditor.RolAuditor;
    public const string PermisoVerificarBitacoraYDocumentos = "d14.verificar_bitacora_y_documentos";
    public const long LimiteMuestraDocumentos = 500;

    public const string CodigoErrorSesion = "E-SEG-SESION";
    public const string CodigoErrorPermiso = "E-SEG-PERMISO";
    public const string CodigoErrorRangoBitacora = "E-AUD-BITACORA-RANGO";
    public const string CodigoErrorMuestraInvalida = "E-AUD-MUESTRA-INVALIDA";
    public const string CodigoErrorArchivoDatos = "E-AUD-DATOS-EVIDENCIA";
    public const string CodigoErrorArchivoNoEncontrado = "E-AUD-ARCHIVO-NO-ENCONTRADO";

    /// <summary>Ejecuta la verificación determinista de solo lectura de bitácora, sellos y documentos.</summary>
    public async Task<Resultado<DictamenIntegridadBitacoraYDocumentosDto>> Verificar(
        VerificarBitacoraYDocumentosConsulta? consulta = null,
        CancellationToken ct = default)
    {
        var parametros = consulta ?? new VerificarBitacoraYDocumentosConsulta();
        var actor = ValidarSesion();
        if (actor.EsFallo)
        {
            return actor.Error;
        }

        var validacion = ValidarParametros(parametros, out var archivoIdsUnicos);
        if (validacion.EsFallo)
        {
            return validacion.Error;
        }

        try
        {
            await using var tx = await unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            var autorizacion = await AutorizarAuditor(tx, actor.Valor, ct).ConfigureAwait(false);
            if (autorizacion.EsFallo)
            {
                return autorizacion.Error;
            }

            var cadenaVistaIntegra = await eventosRepositorio.CadenaEstaIntegra(tx, ct).ConfigureAwait(false);
            var eventosVistaRota = cadenaVistaIntegra
                ? []
                : await verificacionRepositorio.ListarEventosEnVistaCadenaRota(tx, ct).ConfigureAwait(false);

            var eventos = await verificacionRepositorio
                .ListarEventosCadena(tx, parametros.EventoDesde, parametros.EventoHasta, ct)
                .ConfigureAwait(false);

            string? hashAnteriorBase = null;
            if (eventos.Count > 0 && eventos[0].EventoId > 1)
            {
                hashAnteriorBase = await verificacionRepositorio
                    .ObtenerHashAnteriorBase(tx, eventos[0].EventoId, ct)
                    .ConfigureAwait(false);
            }

            var resultadoCadena = VerificadorIntegridadAuditoria.VerificarCadena(eventos, hashAnteriorBase);

            var resultadosSellos = new List<ResultadoVerificacionSello>();
            if (parametros.VerificarSellos)
            {
                var sellos = await verificacionRepositorio
                    .ListarSellos(tx, parametros.EventoDesde, parametros.EventoHasta, ct)
                    .ConfigureAwait(false);

                foreach (var sello in sellos)
                {
                    var hasta = sello.EventoHasta ?? sello.EventoDesde;
                    var eventosSello = await eventosRepositorio
                        .ListarPorRango(tx, sello.EventoDesde, hasta, ct)
                        .ConfigureAwait(false);

                    resultadosSellos.Add(VerificadorIntegridadAuditoria.VerificarSello(sello, eventosSello));
                }
            }

            var archivosRes = await ObtenerMuestraArchivosAsync(
                tx,
                archivoIdsUnicos,
                parametros.TamanoMuestraDocumentos,
                ct).ConfigureAwait(false);
            if (archivosRes.EsFallo)
            {
                return archivosRes.Error;
            }

            var resultadosDocumentos = new List<ResultadoVerificacionDocumento>(archivosRes.Valor.Count);
            foreach (var archivo in archivosRes.Valor)
            {
                var contenido = await almacenArchivos.Leer(archivo.ArchivoId, ct).ConfigureAwait(false);
                resultadosDocumentos.Add(VerificadorIntegridadAuditoria.VerificarDocumento(
                    archivo,
                    contenido ?? [],
                    contenido is not null));
            }

            var dictamen = VerificadorIntegridadAuditoria.ConsolidarDictamen(
                resultadoCadena,
                eventosVistaRota,
                resultadosSellos,
                resultadosDocumentos);

            return MapearDto(dictamen);
        }
        catch (DbException ex)
        {
            return traductorErrores.Traducir(ex);
        }
    }

    /// <summary>Versión adaptada para el servicio gRPC sin tipos de dominio en la respuesta (<c>ADR-034</c>).</summary>
    public async Task<RespuestaAplicacion<DictamenIntegridadBitacoraYDocumentosDto>> VerificarParaServicio(
        VerificarBitacoraYDocumentosConsulta? consulta = null,
        CancellationToken ct = default) =>
        RespuestaAplicacion.Desde(await Verificar(consulta, ct).ConfigureAwait(false));

    private Resultado<Guid> ValidarSesion()
    {
        if (!sesion.Autenticada || sesion.EsSistema || sesion.UsuarioId is not { Version: 7 } actorId)
        {
            return Error.Funcional(CodigoErrorSesion, "Se requiere una sesión de usuario autenticada.");
        }

        return actorId;
    }

    private static Resultado ValidarParametros(
        VerificarBitacoraYDocumentosConsulta parametros,
        out Guid[] archivoIdsUnicos)
    {
        archivoIdsUnicos = [];

        if (parametros.EventoDesde is <= 0 || parametros.EventoHasta is <= 0)
        {
            return Error.Funcional(
                CodigoErrorRangoBitacora,
                "Los identificadores de evento del rango de bitácora deben ser positivos.");
        }

        if (parametros.EventoDesde.HasValue
            && parametros.EventoHasta.HasValue
            && parametros.EventoHasta.Value < parametros.EventoDesde.Value)
        {
            return Error.Funcional(
                CodigoErrorRangoBitacora,
                "El evento final del rango debe ser mayor o igual al evento inicial.");
        }

        if (parametros.TamanoMuestraDocumentos < 0 || parametros.TamanoMuestraDocumentos > LimiteMuestraDocumentos)
        {
            return Error.Funcional(
                CodigoErrorMuestraInvalida,
                "El tamaño de muestra documental debe estar entre 0 y 500 archivos.");
        }

        if (parametros.ArchivoIds is { Count: > 0 })
        {
            if (parametros.ArchivoIds.Count > LimiteMuestraDocumentos)
            {
                return Error.Funcional(
                    CodigoErrorMuestraInvalida,
                    "La muestra explícita no puede superar los 500 archivos.");
            }

            foreach (var id in parametros.ArchivoIds)
            {
                if (id == Guid.Empty)
                {
                    return Error.Funcional(
                        CodigoErrorArchivoDatos,
                        "Ningún identificador de archivo digital en la muestra puede ser vacío.");
                }
            }

            archivoIdsUnicos = parametros.ArchivoIds.Distinct().ToArray();
        }

        return Resultado.Exito();
    }

    private async Task<Resultado> AutorizarAuditor(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        CancellationToken ct)
    {
        var rolesYPermisos = await sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        if (!rolesYPermisos.Roles.Contains(RolAuditor, StringComparer.Ordinal))
        {
            return Error.Funcional(
                CodigoErrorPermiso,
                "Se requiere el rol Auditor para verificar la bitácora y los documentos.");
        }

        var independencia = Auditor.ValidarIndependencia(rolesYPermisos.Roles);
        if (independencia.EsFallo)
        {
            return independencia.Error;
        }

        if (!rolesYPermisos.Permisos.Contains(PermisoVerificarBitacoraYDocumentos, StringComparer.Ordinal))
        {
            return Error.Funcional(
                CodigoErrorPermiso,
                "El usuario no posee el permiso d14.verificar_bitacora_y_documentos.");
        }

        return Resultado.Exito();
    }

    private async Task<Resultado<IReadOnlyList<ArchivoDigital>>> ObtenerMuestraArchivosAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid[] archivoIdsUnicos,
        long tamanoMuestraDocumentos,
        CancellationToken ct)
    {
        if (archivoIdsUnicos.Length > 0)
        {
            var encontrados = await verificacionRepositorio
                .ListarArchivosPorIds(tx, archivoIdsUnicos, ct)
                .ConfigureAwait(false);

            var mapa = encontrados.ToDictionary(static a => a.ArchivoId);
            var ordenados = new ArchivoDigital[archivoIdsUnicos.Length];
            for (var i = 0; i < archivoIdsUnicos.Length; i++)
            {
                if (!mapa.TryGetValue(archivoIdsUnicos[i], out var archivo))
                {
                    return Error.Funcional(
                        CodigoErrorArchivoNoEncontrado,
                        "Uno o más archivos digitales solicitados para la muestra no existen.");
                }

                ordenados[i] = archivo;
            }

            return ordenados;
        }

        if (tamanoMuestraDocumentos == 0)
        {
            return Array.Empty<ArchivoDigital>();
        }

        var muestra = await verificacionRepositorio
            .ListarMuestraArchivos(tx, (int)tamanoMuestraDocumentos, ct)
            .ConfigureAwait(false);
        return muestra is ArchivoDigital[] arr ? arr : muestra.ToArray();
    }

    private static DictamenIntegridadBitacoraYDocumentosDto MapearDto(DictamenIntegridadAuditoria dictamen)
    {
        var inconsistencias = dictamen.Cadena.Inconsistencias
            .Select(static i => new EventoCadenaRotaDto(i.EventoId, i.Motivo))
            .ToArray();

        var sellos = dictamen.Sellos
            .Select(static s => new SelloVerificadoDto(
                s.SelloId,
                s.Fecha,
                s.EventoDesde,
                s.EventoHasta,
                s.CantidadEventos,
                s.HashRaizEsperado,
                s.HashRaizCalculado,
                s.Integro,
                s.Motivo))
            .ToArray();

        var documentos = dictamen.Documentos
            .Select(static d => new DocumentoVerificadoDto(
                d.ArchivoId,
                d.Nombre,
                d.HuellaEsperada,
                d.HuellaCalculada,
                d.TamanoEsperadoBytes,
                d.TamanoCalculadoBytes,
                d.ExisteEnDisco,
                d.Integro,
                d.Motivo))
            .ToArray();

        return new DictamenIntegridadBitacoraYDocumentosDto(
            dictamen.EsIntegro,
            dictamen.CadenaBitacoraIntegra,
            dictamen.VistaCadenaRotaVacia,
            dictamen.SellosIntegros,
            dictamen.DocumentosIntegros,
            dictamen.Cadena.CantidadEventosVerificados,
            dictamen.Cadena.PrimerEventoId,
            dictamen.Cadena.UltimoEventoId,
            dictamen.Cadena.UltimoHashActual,
            dictamen.EventosEnVistaCadenaRota,
            inconsistencias,
            sellos.LongLength,
            sellos,
            documentos.LongLength,
            documentos);
    }
}
