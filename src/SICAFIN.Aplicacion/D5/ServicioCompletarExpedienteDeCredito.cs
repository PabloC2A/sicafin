using System.Data.Common;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.D13;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Credito;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Aplicacion.Puertos.TiposCompartidos;
using SICAFIN.Dominio.AuditoriaInterna;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.Credito;
using SICAFIN.Dominio.GestionDocumental;
using SICAFIN.Dominio.Productos;


namespace SICAFIN.Aplicacion.D5;

/// <summary>Proyección de un requisito documental de producto de crédito para fronteras de transporte.</summary>
public sealed record RequisitoDocumentalDto(
    Guid RequisitoDocumentalId,
    Guid ProductoId,
    string Documento,
    bool Obligatorio,
    bool AplicaGarante);

/// <summary>Proyección de un documento habilitante ya adjuntado al expediente.</summary>
public sealed record DocumentoExpedienteDto(
    Guid DocumentoCreditoId,
    Guid RequisitoDocumentalId,
    string TipoDocumento,
    Guid ArchivoId,
    string NombreArchivo,
    string HuellaSha256,
    long TamanoBytes,
    DateOnly Fecha);

/// <summary>Estado integral del expediente documental de una solicitud de crédito (<c>CU-D5.2</c>).</summary>
public sealed record EstadoExpedienteDto(
    Guid ExpedienteCreditoId,
    Guid SolicitudId,
    Guid ProductoId,
    string UbicacionFisica,
    string Estado,
    DateOnly? FechaCierre,
    IReadOnlyList<DocumentoExpedienteDto> DocumentosAdjuntos,
    IReadOnlyList<RequisitoDocumentalDto> RequisitosAplicables,
    IReadOnlyList<RequisitoDocumentalDto> DocumentosFaltantes);

/// <summary>Datos del archivo digital que respalda un documento habilitante de crédito (<c>CU-D5.2</c>).</summary>
public sealed record ArchivoDocumentoEntrada(
    string NombreArchivo,
    string Clasificacion,
    ReadOnlyMemory<byte> Contenido,
    Guid PoliticaRetencionId,
    string? HuellaSha256Esperada = null,
    long? TamanoBytesDeclarado = null,
    DateOnly? ConservarHasta = null);

/// <summary>Comando idempotente para adjuntar un documento habilitante al expediente (<c>CU-D5.2</c>).</summary>
public sealed record AdjuntarDocumentoComando(
    Guid ComandoId,
    Guid SolicitudId,
    Guid RequisitoDocumentalId,
    string TipoDocumento,
    ArchivoDocumentoEntrada Archivo);

/// <summary>Resultado persistido tras adjuntar el documento y recalcular los requisitos faltantes.</summary>
public sealed record DocumentoAdjuntadoDto(
    Guid DocumentoCreditoId,
    Guid ExpedienteCreditoId,
    Guid SolicitudId,
    Guid RequisitoDocumentalId,
    string TipoDocumento,
    DateOnly Fecha,
    Guid ArchivoId,
    string NombreArchivo,
    string TipoDocumentalArchivo,
    string ClasificacionArchivo,
    Guid PoliticaRetencionId,
    DateOnly? ConservarHasta,
    string HuellaSha256,
    long TamanoBytes,
    string EstadoExpediente,
    DateOnly? FechaCierreExpediente,
    IReadOnlyList<RequisitoDocumentalDto> DocumentosFaltantes);

/// <summary>
/// Caso de uso <c>CU-D5.2 Completar expediente de crédito</c> (<c>SCRUM-68</c>):
/// consulta el expediente y su lista de documentos faltantes, archiva cada documento habilitante con
/// su huella SHA-256, lo agrega al expediente y actualiza su estado de completitud.
/// </summary>
public sealed class ServicioCompletarExpedienteDeCredito(
    EjecutorComandoIdempotente ejecutor,
    IUnidadDeTrabajo unidadDeTrabajo,
    ITraductorErrores traductorErrores,
    ISolicitudCreditoRepositorio solicitudes,
    IExpedienteCreditoRepositorio expedientes,
    IDocumentoCreditoRepositorio documentos,
    IArchivoDigitalRepositorio archivos,
    IAlmacenArchivoDigital? almacen,
    IUsuarioAccesoRepositorio usuarios,
    ISesionUsuarioRepositorio sesiones,
    ISesion sesion,
    TimeProvider reloj)
{
    /// <summary>Permiso RBAC requerido en <c>aud_rol_permiso</c> para ejecutar <c>CU-D5.2</c>.</summary>
    public const string PermisoCompletarExpedienteDeCredito = "d5.completar_expediente_de_credito";

    private const string OperacionAdjuntarDocumento = "D5.AdjuntarDocumentoExpediente";
    private const string TablaDocumentoCredito = "cre_documento_credito";
    private const string RolOficialCredito = "OFICIAL_CREDITO";
    private const string RolAuditor = "AUDITOR";

    private readonly EjecutorComandoIdempotente _ejecutor =
        ejecutor ?? throw new ArgumentNullException(nameof(ejecutor));

    private readonly IUnidadDeTrabajo _unidadDeTrabajo =
        unidadDeTrabajo ?? throw new ArgumentNullException(nameof(unidadDeTrabajo));

    private readonly ITraductorErrores _traductorErrores =
        traductorErrores ?? throw new ArgumentNullException(nameof(traductorErrores));

    private readonly ISolicitudCreditoRepositorio _solicitudes =
        solicitudes ?? throw new ArgumentNullException(nameof(solicitudes));

    private readonly IExpedienteCreditoRepositorio _expedientes =
        expedientes ?? throw new ArgumentNullException(nameof(expedientes));

    private readonly IDocumentoCreditoRepositorio _documentos =
        documentos ?? throw new ArgumentNullException(nameof(documentos));

    private readonly IArchivoDigitalRepositorio _archivos =
        archivos ?? throw new ArgumentNullException(nameof(archivos));

    private readonly IAlmacenArchivoDigital? _almacen = almacen;

    private readonly IUsuarioAccesoRepositorio _usuarios =
        usuarios ?? throw new ArgumentNullException(nameof(usuarios));

    private readonly ISesionUsuarioRepositorio _sesiones =
        sesiones ?? throw new ArgumentNullException(nameof(sesiones));

    private readonly ISesion _sesion =
        sesion ?? throw new ArgumentNullException(nameof(sesion));

    private readonly TimeProvider _reloj =
        reloj ?? throw new ArgumentNullException(nameof(reloj));

    /// <summary>Consulta el estado actual del expediente, sus documentos y los requisitos faltantes.</summary>
    public async Task<RespuestaAplicacion<EstadoExpedienteDto>> ConsultarExpedienteParaServicio(
        Guid solicitudId,
        CancellationToken ct = default) =>
        RespuestaAplicacion.Desde(await ConsultarExpediente(solicitudId, ct).ConfigureAwait(false));

    /// <summary>Consulta el estado actual del expediente devolviendo <see cref="Resultado{T}"/>.</summary>
    public async Task<Resultado<EstadoExpedienteDto>> ConsultarExpediente(
        Guid solicitudId,
        CancellationToken ct = default)
    {
        var actor = ValidarSesionActiva();
        if (actor.EsFallo)
        {
            return actor.Error;
        }

        if (solicitudId == Guid.Empty)
        {
            return Error.Funcional(
                "E-CRE-SOLICITUD-ID",
                "El identificador de la solicitud de crédito es obligatorio.");
        }

        try
        {
            await using var tx = await _unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);

            var permiso = await AutorizarActorEnTransaccionAsync(tx, actor.Valor, ct).ConfigureAwait(false);
            if (permiso.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return permiso.Error;
            }

            var solicitud = await _solicitudes.ObtenerPorId(tx, solicitudId, ct).ConfigureAwait(false);
            if (solicitud is null)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional(
                    "E-CRE-SOLICITUD-NO-ENCONTRADA",
                    "La solicitud de crédito indicada no existe.");
            }

            var garantesRequeridos = await _solicitudes.ObtenerGarantesRequeridosProducto(tx, solicitud.ProductoId, ct)
                .ConfigureAwait(false);
            var requisitosProducto = await _solicitudes.ListarRequisitosDocumentalesProducto(tx, solicitud.ProductoId, ct)
                .ConfigureAwait(false);

            var expediente = await _expedientes.ObtenerPorSolicitudId(
                tx,
                solicitud.SolicitudId,
                requisitosProducto,
                (garantesRequeridos ?? 0) > 0,
                ct).ConfigureAwait(false);

            if (expediente is null)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional(
                    "E-CRE-EXPEDIENTE-NO-ENCONTRADO",
                    "La solicitud de crédito no tiene un expediente documental creado.");
            }

            var adjuntos = await _documentos.ListarDetallePorExpedienteId(tx, expediente.ExpedienteCreditoId, ct)
                .ConfigureAwait(false);

            await tx.Deshacer(ct).ConfigureAwait(false);

            return new EstadoExpedienteDto(
                expediente.ExpedienteCreditoId,
                solicitud.SolicitudId,
                solicitud.ProductoId,
                expediente.UbicacionFisica,
                expediente.EstadoComoTexto(),
                expediente.FechaCierre,
                adjuntos.Select(d => new DocumentoExpedienteDto(
                    d.DocumentoCreditoId,
                    d.RequisitoDocumentalId,
                    d.TipoDocumento,
                    d.ArchivoId,
                    d.NombreArchivo,
                    d.HuellaSha256,
                    d.TamanoBytes,
                    d.Fecha)).ToArray(),
                MapearRequisitos(expediente.RequisitosAplicables()),
                MapearRequisitos(expediente.Faltantes()));
        }
        catch (DbException ex)
        {
            return _traductorErrores.Traducir(ex);
        }
    }

    /// <summary>
    /// Archiva el documento habilitante, lo agrega al expediente de la solicitud y devuelve los
    /// requisitos faltantes actualizados en formato <see cref="RespuestaAplicacion{T}"/>.
    /// </summary>
    public async Task<RespuestaAplicacion<DocumentoAdjuntadoDto>> AdjuntarDocumentoParaServicio(
        AdjuntarDocumentoComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionActiva();
        if (actor.EsFallo)
        {
            return RespuestaAplicacion.Fallo<DocumentoAdjuntadoDto>(
                actor.Error.Codigo,
                actor.Error.Mensaje,
                actor.Error.Tipo == TipoError.Tecnico);
        }

        var estrategia = new EstrategiaAdjuntarDocumento(this, comando, actor.Valor);

        RespuestaAplicacion<DocumentoAdjuntadoDto> respuesta;
        try
        {
            respuesta = await _ejecutor.EjecutarParaServicio(estrategia, ct).ConfigureAwait(false);
        }
        catch (Exception)
        {
            await LimpiarArchivoHuerfanoAsync(estrategia.ArchivoGuardadoId).ConfigureAwait(false);
            throw;
        }

        if (respuesta.EsFallo && estrategia.ArchivoGuardadoId is { } archivoHuerfanoId)
        {
            await LimpiarArchivoHuerfanoAsync(archivoHuerfanoId).ConfigureAwait(false);
        }

        return respuesta;
    }

    /// <summary>
    /// Archiva el documento habilitante y lo agrega al expediente devolviendo <see cref="Resultado{T}"/>
    /// (<c>ServicioCompletarExpedienteDeCredito.adjuntarDocumento</c>; <c>SCRUM-68</c>).
    /// </summary>
    public async Task<Resultado<DocumentoAdjuntadoDto>> AdjuntarDocumento(
        AdjuntarDocumentoComando comando,
        CancellationToken ct = default)
    {
        var respuesta = await AdjuntarDocumentoParaServicio(comando, ct).ConfigureAwait(false);
        if (respuesta.Exito)
        {
            return respuesta.Datos!;
        }

        return respuesta.Error.EsTecnico
            ? Error.Tecnico(respuesta.Error.Codigo, respuesta.Error.Mensaje)
            : Error.Funcional(respuesta.Error.Codigo, respuesta.Error.Mensaje);
    }

    private Resultado<Guid> ValidarSesionActiva() =>
        _sesion.Autenticada
        && !_sesion.EsSistema
        && _sesion.UsuarioId is { } actorId
        && actorId != Guid.Empty
        && _sesion.SesionId is { } sesionId
        && sesionId != Guid.Empty
            ? actorId
            : Error.Funcional(
                "E-SEG-SESION",
                "Debe iniciar sesión con un usuario válido para completar el expediente de crédito.");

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
                "El usuario de la sesión no se encuentra activo para completar expedientes de crédito.");
        }

        var rolesYPermisos = await _sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        if (rolesYPermisos.Roles.Contains(RolAuditor, StringComparer.Ordinal)
            && !rolesYPermisos.Roles.Contains(RolOficialCredito, StringComparer.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-AUDITOR-SOLO-LECTURA",
                "El rol Auditor tiene acceso de solo lectura y no puede adjuntar documentos al expediente.");
        }

        if (!rolesYPermisos.Roles.Contains(RolOficialCredito, StringComparer.Ordinal)
            || !rolesYPermisos.Permisos.Contains(PermisoCompletarExpedienteDeCredito, StringComparer.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-PERMISO-DENEGADO",
                "Solo un Oficial de crédito vigente con el permiso d5.completar_expediente_de_credito puede ejecutar esta acción.");
        }

        return Resultado.Exito();
    }

    private async Task<Resultado<SalidaComando<DocumentoAdjuntadoDto>>> PersistirDocumentoAsync(
        ITransaccionUnidadDeTrabajo tx,
        AdjuntarDocumentoComando comando,
        Guid actorId,
        Action<Guid> registrarArchivoGuardado,
        CancellationToken ct)
    {
        if (comando.SolicitudId == Guid.Empty || comando.RequisitoDocumentalId == Guid.Empty)
        {
            return Error.Funcional(
                "E-CRE-EXPEDIENTE",
                "El identificador de la solicitud y del requisito documental son obligatorios.");
        }

        var tipoParsed = DocumentoCredito.ParsearTipo(comando.TipoDocumento);
        if (tipoParsed.EsFallo)
        {
            return tipoParsed.Error;
        }

        if (comando.Archivo is null)
        {
            return Error.Funcional(
                "E-CRE-ARCHIVO-REQUERIDO",
                "Debe adjuntar el archivo digital del documento habilitante.");
        }

        if (_almacen is null)
        {
            return Error.Tecnico(
                "E-CMP-ALMACEN-NO-CONFIGURADO",
                "El almacén binario de archivos digitales no está configurado en el servicio.");
        }

        var ahoraUtc = _reloj.GetUtcNow().ToUniversalTime();
        var archivoRes = ConstruirArchivoDigital(
            Guid.CreateVersion7(),
            tipoParsed.Valor,
            comando.Archivo,
            ahoraUtc,
            actorId);

        if (archivoRes.EsFallo)
        {
            return archivoRes.Error;
        }

        var fechaOperativa = await _usuarios.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
        if (!fechaOperativa.HasValue)
        {
            return Error.Funcional(
                CodigosError.Reg013,
                "No existe una fecha operativa abierta para adjuntar documentos al expediente.");
        }

        if (!await _expedientes.PoliticaRetencionExiste(tx, comando.Archivo.PoliticaRetencionId, ct).ConfigureAwait(false))
        {
            return Error.Funcional(
                "E-CMP-POLITICA-NO-ENCONTRADA",
                "La política de retención documental indicada no existe.");
        }

        var solicitud = await _solicitudes.ObtenerPorId(tx, comando.SolicitudId, ct).ConfigureAwait(false);
        if (solicitud is null)
        {
            return Error.Funcional(
                "E-CRE-SOLICITUD-NO-ENCONTRADA",
                "La solicitud de crédito indicada no existe.");
        }

        var garantesRequeridos = await _solicitudes.ObtenerGarantesRequeridosProducto(tx, solicitud.ProductoId, ct)
            .ConfigureAwait(false);
        var requisitosProducto = await _solicitudes.ListarRequisitosDocumentalesProducto(tx, solicitud.ProductoId, ct)
            .ConfigureAwait(false);

        var expediente = await _expedientes.ObtenerPorSolicitudId(
            tx,
            solicitud.SolicitudId,
            requisitosProducto,
            (garantesRequeridos ?? 0) > 0,
            ct).ConfigureAwait(false);

        if (expediente is null)
        {
            return Error.Funcional(
                "E-CRE-EXPEDIENTE-NO-ENCONTRADO",
                "La solicitud de crédito no tiene un expediente documental asociado.");
        }

        var asociacion = solicitud.AsociarExpediente(expediente);
        if (asociacion.EsFallo)
        {
            return asociacion.Error;
        }

        var requisito = await _solicitudes.ObtenerRequisitoDocumentalPorId(tx, comando.RequisitoDocumentalId, ct)
            .ConfigureAwait(false);
        if (requisito is null)
        {
            return Error.Funcional(
                "E-CRE-REQUISITO-NO-ENCONTRADO",
                "El requisito documental indicado no existe.");
        }

        var estadoPrevio = expediente.Estado;
        var fechaCierrePrevia = expediente.FechaCierre;
        var archivo = archivoRes.Valor;

        var adjuncion = solicitud.AdjuntarDocumento(
            Guid.CreateVersion7(),
            requisito,
            tipoParsed.Valor,
            archivo,
            fechaOperativa.Value);

        if (adjuncion.EsFallo)
        {
            return adjuncion.Error;
        }

        var documento = adjuncion.Valor;

        await _archivos.Insertar(tx, archivo, ct).ConfigureAwait(false);
        await _documentos.Insertar(tx, documento, ct).ConfigureAwait(false);

        if (expediente.Estado != estadoPrevio || expediente.FechaCierre != fechaCierrePrevia)
        {
            await _expedientes.ActualizarEstado(tx, expediente, ct).ConfigureAwait(false);
        }

        await _almacen.Guardar(archivo.ArchivoId, comando.Archivo.Contenido, ct).ConfigureAwait(false);
        registrarArchivoGuardado(archivo.ArchivoId);

        var dto = new DocumentoAdjuntadoDto(
            documento.DocumentoCreditoId,
            expediente.ExpedienteCreditoId,
            solicitud.SolicitudId,
            documento.RequisitoDocumentalId,
            documento.TipoComoTexto(),
            documento.Fecha,
            archivo.ArchivoId,
            archivo.Nombre,
            archivo.TipoDocumentalComoTexto(),
            archivo.ClasificacionComoTexto(),
            archivo.PoliticaRetencionId,
            archivo.ConservarHasta,
            archivo.Huella,
            archivo.TamanoBytes,
            expediente.EstadoComoTexto(),
            expediente.FechaCierre,
            MapearRequisitos(expediente.Faltantes()));

        return new SalidaComando<DocumentoAdjuntadoDto>(documento.DocumentoCreditoId.ToString("D"), dto);
    }

    private static Resultado<ArchivoDigital> ConstruirArchivoDigital(
        Guid archivoId,
        TipoDocumentoCredito tipoDocumento,
        ArchivoDocumentoEntrada entrada,
        DateTimeOffset ahoraUtc,
        Guid actorId)
    {
        var clasificacion = ArchivoDigital.ParsearClasificacion(entrada.Clasificacion);
        if (clasificacion.EsFallo)
        {
            return clasificacion.Error;
        }

        return ArchivoDigital.RegistrarDocumento(
            archivoId,
            entrada.NombreArchivo,
            DocumentoCredito.MapearATipoDocumental(tipoDocumento),
            clasificacion.Valor,
            entrada.Contenido.Span,
            ahoraUtc,
            actorId,
            entrada.PoliticaRetencionId,
            entrada.ConservarHasta,
            entrada.HuellaSha256Esperada,
            entrada.TamanoBytesDeclarado);
    }

    private Resultado<DocumentoAdjuntadoDto> ResolverIdempotenciaDocumento(
        ComandoProcesado existente,
        AdjuntarDocumentoComando comando,
        Guid actorId)
    {
        var previo = existente.Como<DocumentoAdjuntadoDto>();
        var tipoParsed = DocumentoCredito.ParsearTipo(comando.TipoDocumento);

        if (tipoParsed.EsFallo
            || previo.SolicitudId != comando.SolicitudId
            || previo.RequisitoDocumentalId != comando.RequisitoDocumentalId
            || !string.Equals(previo.TipoDocumento, DocumentoCredito.TipoComoTexto(tipoParsed.Valor), StringComparison.Ordinal)
            || comando.Archivo is null)
        {
            return Error.Funcional(
                "E-COM-IDEMPOTENCIA-CONFLICTO",
                "El identificador del comando ya fue utilizado con parámetros de documento distintos.");
        }

        var archivoSolicitado = ConstruirArchivoDigital(
            Guid.CreateVersion7(),
            tipoParsed.Valor,
            comando.Archivo,
            _reloj.GetUtcNow().ToUniversalTime(),
            actorId);

        if (archivoSolicitado.EsFallo)
        {
            return Error.Funcional(
                "E-COM-IDEMPOTENCIA-CONFLICTO",
                "El identificador del comando ya fue utilizado con un respaldo documental distinto.");
        }

        var actual = archivoSolicitado.Valor;
        if (!string.Equals(previo.NombreArchivo, actual.Nombre, StringComparison.Ordinal)
            || !string.Equals(previo.ClasificacionArchivo, actual.ClasificacionComoTexto(), StringComparison.Ordinal)
            || previo.PoliticaRetencionId != actual.PoliticaRetencionId
            || previo.ConservarHasta != actual.ConservarHasta
            || !string.Equals(previo.HuellaSha256, actual.Huella, StringComparison.Ordinal)
            || previo.TamanoBytes != actual.TamanoBytes)
        {
            return Error.Funcional(
                "E-COM-IDEMPOTENCIA-CONFLICTO",
                "El identificador del comando ya fue utilizado con un archivo digital distinto.");
        }

        return previo;
    }

    private async Task LimpiarArchivoHuerfanoAsync(Guid? archivoId)
    {
        if (archivoId is not { } id || _almacen is null)
        {
            return;
        }

        try
        {
            await _almacen.EliminarSiExiste(id, CancellationToken.None).ConfigureAwait(false);
        }
        catch (IOException)
        {
            // No ocultar el error previo de persistencia si falla la limpieza del temporal en disco.
        }
    }

    private static RequisitoDocumentalDto[] MapearRequisitos(IReadOnlyList<RequisitoDocumental> requisitos) =>
        requisitos.Select(r => new RequisitoDocumentalDto(
            r.RequisitoDocumentalId,
            r.ProductoId,
            r.Documento,
            r.Obligatorio,
            r.AplicaGarante)).ToArray();

    private sealed class EstrategiaAdjuntarDocumento(
        ServicioCompletarExpedienteDeCredito servicio,
        AdjuntarDocumentoComando comando,
        Guid actorId) : IEstrategiaComandoIdempotente<DocumentoAdjuntadoDto>
    {
        public Guid? ArchivoGuardadoId { get; private set; }

        public Guid ComandoId => comando.ComandoId;

        public string Operacion => OperacionAdjuntarDocumento;

        public string EntidadTabla => TablaDocumentoCredito;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarActorEnTransaccionAsync(tx, actorId, ct);

        public Task<Resultado<SalidaComando<DocumentoAdjuntadoDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.PersistirDocumentoAsync(
                transaccion,
                comando,
                actorId,
                id => ArchivoGuardadoId = id,
                ct);

        public Resultado<DocumentoAdjuntadoDto> ResolverIdempotencia(ComandoProcesado existente) =>
            servicio.ResolverIdempotenciaDocumento(existente, comando, actorId);
    }
}
