using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Aplicacion.Puertos.GestionDocumental;
using SICAFIN.Dominio.Bitacora;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.GestionDocumental;

namespace SICAFIN.Aplicacion.GestionDocumental;

/// <summary>Comando idempotente para registrar una política institucional y su versión inicial.</summary>
public sealed record RegistrarPoliticaInstitucionalComando(
    Guid ComandoId,
    string Codigo,
    AmbitoPolitica Ambito,
    string Nombre,
    DateOnly VigenteDesde,
    DateOnly? VigenteHasta = null,
    Guid? AutorizacionId = null,
    Guid? ArchivoId = null,
    string? ResumenCambios = null);

/// <summary>Comando idempotente para registrar una nueva versión de una política institucional existente.</summary>
public sealed record RegistrarVersionPoliticaComando(
    Guid ComandoId,
    Guid PoliticaId,
    DateOnly VigenteDesde,
    DateOnly? VigenteHasta = null,
    Guid? AutorizacionId = null,
    Guid? ArchivoId = null,
    string? ResumenCambios = null);

/// <summary>Comando idempotente para archivar un documento financiero recibido o generado.</summary>
public sealed record RegistrarDocumentoFinancieroComando(
    Guid ComandoId,
    Guid ArchivoId,
    CategoriaDocumentoFinanciero Categoria,
    OrigenDocumentoFinanciero Origen,
    EstadoCicloDocumento EstadoCiclo,
    EntidadDocumentoFinanciero EntidadTipo,
    Guid EntidadId,
    string? NumeroDocumento = null,
    string? PlantillaVersion = null);

/// <summary>Comando idempotente para archivar la copia firmada de un documento financiero sin sobrescribir el original.</summary>
public sealed record RegistrarVersionFirmadaDocumentoComando(
    Guid ComandoId,
    Guid DocumentoOrigenId,
    Guid NuevoArchivoId);

public sealed record PoliticaInstitucionalDto(
    Guid PoliticaId,
    string Codigo,
    AmbitoPolitica Ambito,
    string Nombre,
    EstadoPoliticaInstitucional Estado,
    Guid? VersionInicialId = null,
    int? NumeroVersion = null);

public sealed record VersionPoliticaDto(
    Guid VersionPoliticaId,
    Guid PoliticaId,
    int NumeroVersion,
    DateOnly VigenteDesde,
    DateOnly? VigenteHasta,
    Guid? AutorizacionId,
    Guid? ArchivoId,
    string? ResumenCambios,
    Guid RegistradoPor,
    DateTimeOffset RegistradoEn);

public sealed record DocumentoFinancieroDto(
    Guid DocumentoId,
    Guid ArchivoId,
    CategoriaDocumentoFinanciero Categoria,
    OrigenDocumentoFinanciero Origen,
    EstadoCicloDocumento EstadoCiclo,
    Guid? DocumentoOrigenId,
    EntidadDocumentoFinanciero EntidadTipo,
    Guid EntidadId,
    string? NumeroDocumento,
    string? PlantillaVersion,
    Guid RegistradoPor,
    DateTimeOffset RegistradoEn);

public sealed record PoliticaInstitucionalServicioDto(
    Guid PoliticaId,
    string Codigo,
    string Ambito,
    string Nombre,
    string Estado,
    Guid? VersionInicialId,
    int? NumeroVersion);

public sealed record DocumentoFinancieroServicioDto(
    Guid DocumentoId,
    Guid ArchivoId,
    string Categoria,
    string Origen,
    string EstadoCiclo,
    Guid? DocumentoOrigenId,
    string EntidadTipo,
    Guid EntidadId,
    string? NumeroDocumento,
    string? PlantillaVersion,
    Guid RegistradoPor,
    DateTimeOffset RegistradoEn);

/// <summary>
/// Administra políticas institucionales fuera de PLA y el ciclo de vida documental financiero
/// inmutable (emitido/generado -> copia firmada vinculada sin sobrescribir originales).
/// </summary>
public sealed class ServicioPoliticasYDocumentosFinancieros
{
    private const string OperacionRegistrarPolitica = "documentos.registrar_politica";
    private const string OperacionRegistrarVersionPolitica = "documentos.registrar_version_politica";
    private const string OperacionRegistrarDocumento = "documentos.registrar_financiero";
    private const string OperacionRegistrarFirmado = "documentos.registrar_version_firmada";

    private static readonly PoliticaAutorizacion PoliticaConfigurar =
        PoliticaAutorizacion.PermisoEfectivo(
            PermisosSistema.ConfigurarInstitucion,
            "No tiene permiso efectivo para administrar políticas institucionales.");

    private static readonly PoliticaAutorizacion PoliticaAdjuntar =
        PoliticaAutorizacion.PermisoEfectivo(
            PermisosSistema.DocumentosAdjuntar,
            "No tiene permiso efectivo para archivar documentos financieros.");

    private static readonly PoliticaAutorizacion PoliticaConsultar =
        PoliticaAutorizacion.PermisoEfectivo(
            PermisosSistema.DocumentosConsultar,
            "No tiene permiso efectivo para consultar expedientes documentales.",
            excluirAuditor: false);

    private readonly EjecutorComandoIdempotente _ejecutor;
    private readonly IUnidadDeTrabajo _unidadDeTrabajo;
    private readonly IPoliticaInstitucionalRepositorio _politicas;
    private readonly IDocumentoFinancieroRepositorio _documentos;
    private readonly IEventoOperacionRepositorio _historial;
    private readonly ISesionUsuarioRepositorio _sesiones;
    private readonly ISesion _sesion;
    private readonly TimeProvider _reloj;

    public ServicioPoliticasYDocumentosFinancieros(
        EjecutorComandoIdempotente ejecutor,
        IUnidadDeTrabajo unidadDeTrabajo,
        IPoliticaInstitucionalRepositorio politicas,
        IDocumentoFinancieroRepositorio documentos,
        IEventoOperacionRepositorio historial,
        ISesionUsuarioRepositorio sesiones,
        ISesion sesion,
        TimeProvider reloj)
    {
        ArgumentNullException.ThrowIfNull(ejecutor);
        ArgumentNullException.ThrowIfNull(unidadDeTrabajo);
        ArgumentNullException.ThrowIfNull(politicas);
        ArgumentNullException.ThrowIfNull(documentos);
        ArgumentNullException.ThrowIfNull(historial);
        ArgumentNullException.ThrowIfNull(sesiones);
        ArgumentNullException.ThrowIfNull(sesion);
        ArgumentNullException.ThrowIfNull(reloj);
        _ejecutor = ejecutor;
        _unidadDeTrabajo = unidadDeTrabajo;
        _politicas = politicas;
        _documentos = documentos;
        _historial = historial;
        _sesiones = sesiones;
        _sesion = sesion;
        _reloj = reloj;
    }

    public Task<Resultado<PoliticaInstitucionalDto>> RegistrarPolitica(
        RegistrarPoliticaInstitucionalComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);
        var validacion = ValidarSesionYComando(comando.ComandoId);
        if (validacion.EsFallo)
        {
            return Task.FromResult<Resultado<PoliticaInstitucionalDto>>(validacion.Error);
        }

        return _ejecutor.Ejecutar(
            new EstrategiaRegistrarPolitica(this, comando, validacion.Valor.ActorId, validacion.Valor.SesionId),
            ct);
    }

    public Task<Resultado<VersionPoliticaDto>> RegistrarVersionPolitica(
        RegistrarVersionPoliticaComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);
        var validacion = ValidarSesionYComando(comando.ComandoId);
        if (validacion.EsFallo)
        {
            return Task.FromResult<Resultado<VersionPoliticaDto>>(validacion.Error);
        }

        return _ejecutor.Ejecutar(
            new EstrategiaRegistrarVersionPolitica(this, comando, validacion.Valor.ActorId, validacion.Valor.SesionId),
            ct);
    }

    public Task<Resultado<DocumentoFinancieroDto>> RegistrarDocumentoFinanciero(
        RegistrarDocumentoFinancieroComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);
        var validacion = ValidarSesionYComando(comando.ComandoId);
        if (validacion.EsFallo)
        {
            return Task.FromResult<Resultado<DocumentoFinancieroDto>>(validacion.Error);
        }

        return _ejecutor.Ejecutar(
            new EstrategiaRegistrarDocumento(this, comando, validacion.Valor.ActorId, validacion.Valor.SesionId),
            ct);
    }

    public Task<Resultado<DocumentoFinancieroDto>> RegistrarVersionFirmada(
        RegistrarVersionFirmadaDocumentoComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);
        var validacion = ValidarSesionYComando(comando.ComandoId);
        if (validacion.EsFallo)
        {
            return Task.FromResult<Resultado<DocumentoFinancieroDto>>(validacion.Error);
        }

        return _ejecutor.Ejecutar(
            new EstrategiaRegistrarVersionFirmada(this, comando, validacion.Valor.ActorId, validacion.Valor.SesionId),
            ct);
    }

    public async Task<Resultado<IReadOnlyList<DocumentoFinancieroDto>>> ListarExpediente(
        EntidadDocumentoFinanciero entidadTipo,
        Guid entidadId,
        CancellationToken ct = default)
    {
        if (!_sesion.Autenticada || _sesion.EsSistema || _sesion.UsuarioId is not { } actorId || actorId == Guid.Empty)
        {
            return Error.Funcional("E-SEG-SESION", "Debe iniciar sesión para consultar expedientes documentales.");
        }

        await using var tx = await _unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
        var roles = await _sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        await tx.Deshacer(ct).ConfigureAwait(false);
        var auth = PoliticaConsultar.Evaluar(roles);
        if (auth.EsFallo)
        {
            return auth.Error;
        }

        var docs = await _documentos.ListarPorEntidad(entidadTipo, entidadId, ct).ConfigureAwait(false);
        return docs.Select(MapearDocumento).ToList();
    }

    public async Task<RespuestaAplicacion<PoliticaInstitucionalServicioDto>> RegistrarPoliticaParaServicio(
        Guid comandoId,
        string codigo,
        string ambitoTexto,
        string nombre,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta,
        Guid? autorizacionId,
        Guid? archivoId,
        string? resumenCambios,
        CancellationToken ct = default)
    {
        AmbitoPolitica ambito;
        try
        {
            ambito = PoliticaInstitucional.AmbitoDesdeSql(ambitoTexto.Trim().ToUpperInvariant());
        }
        catch (ArgumentOutOfRangeException)
        {
            return RespuestaAplicacion<PoliticaInstitucionalServicioDto>.CrearFallo(
                ErrorAplicacion.Funcional("E-DOC-POL-AMBITO", "El ámbito de política indicado no es válido."));
        }

        var res = await RegistrarPolitica(
            new RegistrarPoliticaInstitucionalComando(
                comandoId, codigo, ambito, nombre, vigenteDesde, vigenteHasta, autorizacionId, archivoId, resumenCambios),
            ct).ConfigureAwait(false);
        return res.EsExito
            ? RespuestaAplicacion<PoliticaInstitucionalServicioDto>.CrearExito(MapearPoliticaServicio(res.Valor))
            : RespuestaAplicacion.Desde<PoliticaInstitucionalServicioDto>(res.Error);
    }

    public async Task<RespuestaAplicacion<VersionPoliticaDto>> RegistrarVersionPoliticaParaServicio(
        RegistrarVersionPoliticaComando comando,
        CancellationToken ct = default) =>
        RespuestaAplicacion.Desde(await RegistrarVersionPolitica(comando, ct).ConfigureAwait(false));

    public async Task<RespuestaAplicacion<DocumentoFinancieroServicioDto>> RegistrarDocumentoParaServicio(
        Guid comandoId,
        Guid archivoId,
        string categoriaTexto,
        string origenTexto,
        string estadoCicloTexto,
        string entidadTipoTexto,
        Guid entidadId,
        string? numeroDocumento,
        string? plantillaVersion,
        CancellationToken ct = default)
    {
        CategoriaDocumentoFinanciero categoria;
        OrigenDocumentoFinanciero origen;
        EstadoCicloDocumento estadoCiclo;
        EntidadDocumentoFinanciero entidadTipo;
        try
        {
            categoria = DocumentoFinanciero.CategoriaDesdeSql(categoriaTexto.Trim().ToUpperInvariant());
            origen = DocumentoFinanciero.OrigenDesdeSql(origenTexto.Trim().ToUpperInvariant());
            estadoCiclo = DocumentoFinanciero.EstadoCicloDesdeSql(estadoCicloTexto.Trim().ToUpperInvariant());
            entidadTipo = DocumentoFinanciero.EntidadDesdeSql(entidadTipoTexto.Trim().ToUpperInvariant());
        }
        catch (ArgumentOutOfRangeException)
        {
            return RespuestaAplicacion<DocumentoFinancieroServicioDto>.CrearFallo(
                ErrorAplicacion.Funcional("E-DOC-FIN-CLASIF", "La clasificación, origen, estado o entidad documental no es válida."));
        }

        var res = await RegistrarDocumentoFinanciero(
            new RegistrarDocumentoFinancieroComando(
                comandoId, archivoId, categoria, origen, estadoCiclo, entidadTipo, entidadId, numeroDocumento, plantillaVersion),
            ct).ConfigureAwait(false);
        return res.EsExito
            ? RespuestaAplicacion<DocumentoFinancieroServicioDto>.CrearExito(MapearDocumentoServicio(res.Valor))
            : RespuestaAplicacion.Desde<DocumentoFinancieroServicioDto>(res.Error);
    }

    public async Task<RespuestaAplicacion<DocumentoFinancieroServicioDto>> RegistrarVersionFirmadaParaServicio(
        RegistrarVersionFirmadaDocumentoComando comando,
        CancellationToken ct = default)
    {
        var res = await RegistrarVersionFirmada(comando, ct).ConfigureAwait(false);
        return res.EsExito
            ? RespuestaAplicacion<DocumentoFinancieroServicioDto>.CrearExito(MapearDocumentoServicio(res.Valor))
            : RespuestaAplicacion.Desde<DocumentoFinancieroServicioDto>(res.Error);
    }

    public async Task<RespuestaAplicacion<IReadOnlyList<DocumentoFinancieroServicioDto>>> ListarExpedienteParaServicio(
        string entidadTipoTexto,
        Guid entidadId,
        CancellationToken ct = default)
    {
        EntidadDocumentoFinanciero entidadTipo;
        try
        {
            entidadTipo = DocumentoFinanciero.EntidadDesdeSql(entidadTipoTexto.Trim().ToUpperInvariant());
        }
        catch (ArgumentOutOfRangeException)
        {
            return RespuestaAplicacion<IReadOnlyList<DocumentoFinancieroServicioDto>>.CrearFallo(
                ErrorAplicacion.Funcional("E-DOC-FIN-ENT", "El tipo de entidad documental no es válido."));
        }

        var res = await ListarExpediente(entidadTipo, entidadId, ct).ConfigureAwait(false);
        if (res.EsFallo)
        {
            return RespuestaAplicacion.Desde<IReadOnlyList<DocumentoFinancieroServicioDto>>(res.Error);
        }

        IReadOnlyList<DocumentoFinancieroServicioDto> lista = [.. res.Valor.Select(MapearDocumentoServicio)];
        return RespuestaAplicacion<IReadOnlyList<DocumentoFinancieroServicioDto>>.CrearExito(lista);
    }

    private static PoliticaInstitucionalServicioDto MapearPoliticaServicio(PoliticaInstitucionalDto d) => new(
        d.PoliticaId,
        d.Codigo,
        PoliticaInstitucional.AmbitoASql(d.Ambito),
        d.Nombre,
        PoliticaInstitucional.EstadoASql(d.Estado),
        d.VersionInicialId,
        d.NumeroVersion);

    private static DocumentoFinancieroServicioDto MapearDocumentoServicio(DocumentoFinancieroDto d) => new(
        d.DocumentoId,
        d.ArchivoId,
        DocumentoFinanciero.CategoriaASql(d.Categoria),
        DocumentoFinanciero.OrigenASql(d.Origen),
        DocumentoFinanciero.EstadoCicloASql(d.EstadoCiclo),
        d.DocumentoOrigenId,
        DocumentoFinanciero.EntidadASql(d.EntidadTipo),
        d.EntidadId,
        d.NumeroDocumento,
        d.PlantillaVersion,
        d.RegistradoPor,
        d.RegistradoEn);

    private Resultado<(Guid ActorId, Guid SesionId)> ValidarSesionYComando(Guid comandoId)
    {
        if (comandoId == Guid.Empty)
        {
            return Error.Funcional("E-COM-COMANDO-INVALIDO", "El identificador del comando es obligatorio.");
        }

        if (!_sesion.Autenticada || _sesion.EsSistema
            || _sesion.UsuarioId is not { } actorId || actorId == Guid.Empty
            || _sesion.SesionId is not { } sesionId || sesionId == Guid.Empty)
        {
            return Error.Funcional("E-SEG-SESION", "Debe iniciar sesión para ejecutar esta operación documental.");
        }

        return (actorId, sesionId);
    }

    private sealed class EstrategiaRegistrarPolitica(
        ServicioPoliticasYDocumentosFinancieros servicio,
        RegistrarPoliticaInstitucionalComando comando,
        Guid actorId,
        Guid sesionId) : IEstrategiaComandoIdempotente<PoliticaInstitucionalDto>
    {
        public Guid ComandoId => comando.ComandoId;
        public string Operacion => OperacionRegistrarPolitica;
        public string EntidadTabla => "doc_politica_institucional";

        public async Task<Resultado<SalidaComando<PoliticaInstitucionalDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default)
        {
            var ahora = servicio._reloj.GetUtcNow();
            var roles = await servicio._sesiones
                .ObtenerRolesYPermisos(transaccion, actorId, ct)
                .ConfigureAwait(false);
            var auth = PoliticaConfigurar.Evaluar(roles);
            if (auth.EsFallo)
            {
                return auth.Error;
            }

            var politicaId = Guid.CreateVersion7();
            var polRes = PoliticaInstitucional.Crear(politicaId, comando.Codigo, comando.Ambito, comando.Nombre);
            if (polRes.EsFallo)
            {
                return polRes.Error;
            }

            var versionId = Guid.CreateVersion7();
            var verRes = VersionPoliticaInstitucional.Crear(
                versionId,
                politicaId,
                1,
                comando.VigenteDesde,
                comando.VigenteHasta,
                comando.AutorizacionId,
                comando.ArchivoId,
                comando.ResumenCambios,
                actorId,
                ahora);
            if (verRes.EsFallo)
            {
                return verRes.Error;
            }

            await servicio._politicas.InsertarPolitica(transaccion, polRes.Valor, ct).ConfigureAwait(false);
            await servicio._politicas.InsertarVersion(transaccion, verRes.Valor, ct).ConfigureAwait(false);

            var evento = EventoOperacionAuditoria.Crear(
                Guid.CreateVersion7(),
                sesionId,
                actorId,
                comando.ComandoId,
                ahora,
                "DOCUMENTOS",
                OperacionRegistrarPolitica,
                EntidadTabla,
                politicaId.ToString("D"),
                ResultadoEventoOperacion.Exito,
                autorizacionId: comando.AutorizacionId,
                detalleResumen: $"Política {polRes.Valor.Codigo} ({polRes.Valor.Ambito}) v1 registrada");
            if (evento.EsExito)
            {
                await servicio._historial.Insertar(transaccion, evento.Valor, ct).ConfigureAwait(false);
            }

            var dto = new PoliticaInstitucionalDto(
                polRes.Valor.PoliticaId,
                polRes.Valor.Codigo,
                polRes.Valor.Ambito,
                polRes.Valor.Nombre,
                polRes.Valor.Estado,
                versionId,
                1);
            return new SalidaComando<PoliticaInstitucionalDto>(politicaId.ToString("D"), dto);
        }
    }

    private sealed class EstrategiaRegistrarVersionPolitica(
        ServicioPoliticasYDocumentosFinancieros servicio,
        RegistrarVersionPoliticaComando comando,
        Guid actorId,
        Guid sesionId) : IEstrategiaComandoIdempotente<VersionPoliticaDto>
    {
        public Guid ComandoId => comando.ComandoId;
        public string Operacion => OperacionRegistrarVersionPolitica;
        public string EntidadTabla => "doc_version_politica";

        public async Task<Resultado<SalidaComando<VersionPoliticaDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default)
        {
            var ahora = servicio._reloj.GetUtcNow();
            var roles = await servicio._sesiones
                .ObtenerRolesYPermisos(transaccion, actorId, ct)
                .ConfigureAwait(false);
            var auth = PoliticaConfigurar.Evaluar(roles);
            if (auth.EsFallo)
            {
                return auth.Error;
            }

            var politica = await servicio._politicas.ObtenerPoliticaPorId(transaccion, comando.PoliticaId, ct)
                .ConfigureAwait(false);
            if (politica is null)
            {
                return Error.Funcional("E-DOC-POL-NO-EXISTE", "La política institucional indicada no existe.");
            }

            var ultimaVersion = await servicio._politicas.ObtenerUltimoNumeroVersion(transaccion, comando.PoliticaId, ct)
                .ConfigureAwait(false);
            var versionId = Guid.CreateVersion7();
            var verRes = VersionPoliticaInstitucional.Crear(
                versionId,
                comando.PoliticaId,
                ultimaVersion + 1,
                comando.VigenteDesde,
                comando.VigenteHasta,
                comando.AutorizacionId,
                comando.ArchivoId,
                comando.ResumenCambios,
                actorId,
                ahora);
            if (verRes.EsFallo)
            {
                return verRes.Error;
            }

            await servicio._politicas.InsertarVersion(transaccion, verRes.Valor, ct).ConfigureAwait(false);

            var evento = EventoOperacionAuditoria.Crear(
                Guid.CreateVersion7(),
                sesionId,
                actorId,
                comando.ComandoId,
                ahora,
                "DOCUMENTOS",
                OperacionRegistrarVersionPolitica,
                EntidadTabla,
                versionId.ToString("D"),
                ResultadoEventoOperacion.Exito,
                autorizacionId: comando.AutorizacionId,
                detalleResumen: $"Política {politica.Codigo} versión {verRes.Valor.NumeroVersion} registrada");
            if (evento.EsExito)
            {
                await servicio._historial.Insertar(transaccion, evento.Valor, ct).ConfigureAwait(false);
            }

            var dto = MapearVersion(verRes.Valor);
            return new SalidaComando<VersionPoliticaDto>(versionId.ToString("D"), dto);
        }
    }

    private sealed class EstrategiaRegistrarDocumento(
        ServicioPoliticasYDocumentosFinancieros servicio,
        RegistrarDocumentoFinancieroComando comando,
        Guid actorId,
        Guid sesionId) : IEstrategiaComandoIdempotente<DocumentoFinancieroDto>
    {
        public Guid ComandoId => comando.ComandoId;
        public string Operacion => OperacionRegistrarDocumento;
        public string EntidadTabla => "doc_documento_financiero";

        public async Task<Resultado<SalidaComando<DocumentoFinancieroDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default)
        {
            var ahora = servicio._reloj.GetUtcNow();
            var roles = await servicio._sesiones
                .ObtenerRolesYPermisos(transaccion, actorId, ct)
                .ConfigureAwait(false);
            var auth = PoliticaAdjuntar.Evaluar(roles);
            if (auth.EsFallo)
            {
                return auth.Error;
            }

            var id = Guid.CreateVersion7();
            var docRes = DocumentoFinanciero.Crear(
                id,
                comando.ArchivoId,
                comando.Categoria,
                comando.Origen,
                comando.EstadoCiclo,
                null,
                comando.EntidadTipo,
                comando.EntidadId,
                comando.NumeroDocumento,
                comando.PlantillaVersion,
                actorId,
                ahora);
            if (docRes.EsFallo)
            {
                return docRes.Error;
            }

            await servicio._documentos.Insertar(transaccion, docRes.Valor, ct).ConfigureAwait(false);

            var evento = EventoOperacionAuditoria.Crear(
                Guid.CreateVersion7(),
                sesionId,
                actorId,
                comando.ComandoId,
                ahora,
                "DOCUMENTOS",
                OperacionRegistrarDocumento,
                EntidadTabla,
                id.ToString("D"),
                ResultadoEventoOperacion.Exito,
                detalleResumen: $"Documento {docRes.Valor.Categoria} ({docRes.Valor.EstadoCiclo}) archivado para {docRes.Valor.EntidadTipo}");
            if (evento.EsExito)
            {
                await servicio._historial.Insertar(transaccion, evento.Valor, ct).ConfigureAwait(false);
            }

            var dto = MapearDocumento(docRes.Valor);
            return new SalidaComando<DocumentoFinancieroDto>(id.ToString("D"), dto);
        }
    }

    private sealed class EstrategiaRegistrarVersionFirmada(
        ServicioPoliticasYDocumentosFinancieros servicio,
        RegistrarVersionFirmadaDocumentoComando comando,
        Guid actorId,
        Guid sesionId) : IEstrategiaComandoIdempotente<DocumentoFinancieroDto>
    {
        public Guid ComandoId => comando.ComandoId;
        public string Operacion => OperacionRegistrarFirmado;
        public string EntidadTabla => "doc_documento_financiero";

        public async Task<Resultado<SalidaComando<DocumentoFinancieroDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default)
        {
            var ahora = servicio._reloj.GetUtcNow();
            var roles = await servicio._sesiones
                .ObtenerRolesYPermisos(transaccion, actorId, ct)
                .ConfigureAwait(false);
            var auth = PoliticaAdjuntar.Evaluar(roles);
            if (auth.EsFallo)
            {
                return auth.Error;
            }

            var original = await servicio._documentos.ObtenerPorId(transaccion, comando.DocumentoOrigenId, ct)
                .ConfigureAwait(false);
            if (original is null)
            {
                return Error.Funcional("E-DOC-FIN-NO-EXISTE", "El documento de origen no existe.");
            }

            var idFirmado = Guid.CreateVersion7();
            var firmadoRes = original.CrearVersionFirmada(idFirmado, comando.NuevoArchivoId, actorId, ahora);
            if (firmadoRes.EsFallo)
            {
                return firmadoRes.Error;
            }

            await servicio._documentos.Insertar(transaccion, firmadoRes.Valor, ct).ConfigureAwait(false);

            var evento = EventoOperacionAuditoria.Crear(
                Guid.CreateVersion7(),
                sesionId,
                actorId,
                comando.ComandoId,
                ahora,
                "DOCUMENTOS",
                OperacionRegistrarFirmado,
                EntidadTabla,
                idFirmado.ToString("D"),
                ResultadoEventoOperacion.Exito,
                detalleResumen: $"Versión firmada de {original.Categoria} vinculada a origen {original.DocumentoId:D}");
            if (evento.EsExito)
            {
                await servicio._historial.Insertar(transaccion, evento.Valor, ct).ConfigureAwait(false);
            }

            var dto = MapearDocumento(firmadoRes.Valor);
            return new SalidaComando<DocumentoFinancieroDto>(idFirmado.ToString("D"), dto);
        }
    }

    private static VersionPoliticaDto MapearVersion(VersionPoliticaInstitucional v) => new(
        v.VersionPoliticaId,
        v.PoliticaId,
        v.NumeroVersion,
        v.VigenteDesde,
        v.VigenteHasta,
        v.AutorizacionId,
        v.ArchivoId,
        v.ResumenCambios,
        v.RegistradoPor,
        v.RegistradoEn);

    private static DocumentoFinancieroDto MapearDocumento(DocumentoFinanciero d) => new(
        d.DocumentoId,
        d.ArchivoId,
        d.Categoria,
        d.Origen,
        d.EstadoCiclo,
        d.DocumentoOrigenId,
        d.EntidadTipo,
        d.EntidadId,
        d.NumeroDocumento,
        d.PlantillaVersion,
        d.RegistradoPor,
        d.RegistradoEn);
}
