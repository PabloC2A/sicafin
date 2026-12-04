using System.Data.Common;
using System.Security.Cryptography;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.PersonasSociosYOrganos;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Aplicacion.Puertos.TiposCompartidos;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.PersonasSociosYOrganos;
using SICAFIN.Dominio.TiposCompartidos;

namespace SICAFIN.Aplicacion.D3;

/// <summary>Metadatos y contenido opcional del respaldo digital firmado que acompaña un registro de consentimiento.</summary>
public sealed record DatosArchivoRespaldo(
    string Nombre,
    string TipoDocumental,
    string Clasificacion,
    string Huella,
    long TamanoBytes,
    Guid PoliticaRetencionId,
    DateOnly? ConservarHasta = null,
    ReadOnlyMemory<byte>? Contenido = null);

/// <summary>Comando para otorgar consentimiento de datos por finalidad (CU-D3.2 CA-1).</summary>
public sealed record OtorgarConsentimientoComando(
    Guid ComandoId,
    Guid PersonaId,
    string Finalidad,
    DatosArchivoRespaldo? Respaldo);

/// <summary>Comando para revocar sin borrado un consentimiento vigente (CU-D3.2 CA-2).</summary>
public sealed record RevocarConsentimientoComando(
    Guid ComandoId,
    Guid PersonaId,
    string Finalidad,
    DatosArchivoRespaldo? Respaldo = null);

/// <summary>Resultado persistido del registro de consentimiento o revocatoria.</summary>
public sealed record ConsentimientoRegistrado(
    Guid ConsentimientoId,
    Guid PersonaId,
    string Finalidad,
    bool Otorgado,
    DateTimeOffset FechaUtc,
    Guid? ArchivoId);

/// <summary>Elemento del historial de consentimientos de una persona con metadatos del archivo vinculado.</summary>
public sealed record ConsentimientoConsultado(
    Guid ConsentimientoId,
    Guid PersonaId,
    string Finalidad,
    bool Otorgado,
    DateTimeOffset FechaUtc,
    Guid? ArchivoId,
    string? NombreArchivo,
    string? Huella,
    long? TamanoBytes);

/// <summary>Respaldo firmado recuperado y verificado criptográficamente contra <c>cmp_archivo_digital</c>.</summary>
public sealed record RespaldoConsentimiento(
    Guid ArchivoId,
    string Nombre,
    string TipoDocumental,
    string Clasificacion,
    string Huella,
    long TamanoBytes,
    byte[] Contenido);

/// <summary>Respuesta libre de tipos de dominio para adaptadores de transporte (ADR-034).</summary>
public sealed record RespuestaConsentimientoDatos(
    bool Exito,
    ConsentimientoRegistrado? Registro,
    string? CodigoError,
    string? MensajeError,
    bool EsErrorTecnico);

/// <summary>Respuesta libre de dominio para consulta de historial de consentimientos.</summary>
public sealed record RespuestaListaConsentimientos(
    bool Exito,
    IReadOnlyList<ConsentimientoConsultado> Consentimientos,
    string? CodigoError,
    string? MensajeError,
    bool EsErrorTecnico);

/// <summary>Respuesta libre de dominio para recuperación de respaldo digital firmado.</summary>
public sealed record RespuestaRespaldoConsentimiento(
    bool Exito,
    RespaldoConsentimiento? Respaldo,
    string? CodigoError,
    string? MensajeError,
    bool EsErrorTecnico);

/// <summary>
/// Caso de uso <c>CU-D3.2 Registrar consentimiento de datos</c> (<c>SD-D3.2</c>, <c>SCRUM-40</c>):
/// archiva el respaldo digital con su huella y registra de forma inmutable el otorgamiento o
/// revocatoria por finalidad conforme a la LOPDP Arts. 8 y 12.
/// </summary>
public sealed class ServicioRegistrarConsentimientoDeDatos
{
    /// <summary>Permiso funcional requerido para otorgar o revocar consentimientos LOPDP (SCRUM-40, #19).</summary>
    public const string PermisoRegistrarConsentimiento = "d3.registrar_consentimiento_de_datos";

    private const string OperacionOtorgar = "D3.OtorgarConsentimiento";
    private const string OperacionRevocar = "D3.RevocarConsentimiento";
    private const string EntidadTabla = "per_consentimiento_datos";

    private readonly IUnidadDeTrabajo _unidadDeTrabajo;
    private readonly IPersonaRepositorio _personas;
    private readonly IConsentimientoDatosRepositorio _consentimientos;
    private readonly IArchivoDigitalRepositorio _archivos;
    private readonly ISesionUsuarioRepositorio _sesiones;
    private readonly ISesion _sesion;
    private readonly ITraductorErrores _traductorErrores;
    private readonly TimeProvider _reloj;
    private readonly IAlmacenArchivoDigital? _almacen;

    /// <summary>Inicializa el servicio de registro de consentimientos LOPDP.</summary>
    public ServicioRegistrarConsentimientoDeDatos(
        IUnidadDeTrabajo unidadDeTrabajo,
        IPersonaRepositorio personas,
        IConsentimientoDatosRepositorio consentimientos,
        IArchivoDigitalRepositorio archivos,
        ISesionUsuarioRepositorio sesiones,
        ISesion sesion,
        ITraductorErrores traductorErrores,
        TimeProvider reloj,
        IAlmacenArchivoDigital? almacen = null)
    {
        ArgumentNullException.ThrowIfNull(unidadDeTrabajo);
        ArgumentNullException.ThrowIfNull(personas);
        ArgumentNullException.ThrowIfNull(consentimientos);
        ArgumentNullException.ThrowIfNull(archivos);
        ArgumentNullException.ThrowIfNull(sesiones);
        ArgumentNullException.ThrowIfNull(sesion);
        ArgumentNullException.ThrowIfNull(traductorErrores);
        ArgumentNullException.ThrowIfNull(reloj);

        _unidadDeTrabajo = unidadDeTrabajo;
        _personas = personas;
        _consentimientos = consentimientos;
        _archivos = archivos;
        _sesiones = sesiones;
        _sesion = sesion;
        _traductorErrores = traductorErrores;
        _reloj = reloj;
        _almacen = almacen;
    }

    /// <summary>Ejecuta el otorgamiento devolviendo un DTO desacoplado de tipos de dominio.</summary>
    public async Task<RespuestaConsentimientoDatos> OtorgarConsentimientoParaServicio(
        OtorgarConsentimientoComando comando,
        CancellationToken ct = default) =>
        MapearParaServicio(await OtorgarConsentimiento(comando, ct).ConfigureAwait(false));

    /// <summary>Ejecuta la revocatoria devolviendo un DTO desacoplado de tipos de dominio.</summary>
    public async Task<RespuestaConsentimientoDatos> RevocarConsentimientoParaServicio(
        RevocarConsentimientoComando comando,
        CancellationToken ct = default) =>
        MapearParaServicio(await RevocarConsentimiento(comando, ct).ConfigureAwait(false));

    /// <summary>Consulta el historial de consentimientos de una persona en un DTO desacoplado de dominio.</summary>
    public async Task<RespuestaListaConsentimientos> ConsultarConsentimientosPorPersonaParaServicio(
        Guid personaId,
        CancellationToken ct = default)
    {
        var resultado = await ConsultarConsentimientosPorPersona(personaId, ct).ConfigureAwait(false);
        return resultado.EsExito
            ? new RespuestaListaConsentimientos(true, resultado.Valor, null, null, false)
            : new RespuestaListaConsentimientos(
                false,
                [],
                resultado.Error.Codigo,
                resultado.Error.Mensaje,
                resultado.Error.Tipo == TipoError.Tecnico);
    }

    /// <summary>Recupera y verifica el respaldo digital firmado asociado a un consentimiento.</summary>
    public async Task<RespuestaRespaldoConsentimiento> ObtenerRespaldoConsentimientoParaServicio(
        Guid consentimientoId,
        CancellationToken ct = default)
    {
        var resultado = await ObtenerRespaldoConsentimiento(consentimientoId, ct).ConfigureAwait(false);
        return resultado.EsExito
            ? new RespuestaRespaldoConsentimiento(true, resultado.Valor, null, null, false)
            : new RespuestaRespaldoConsentimiento(
                false,
                null,
                resultado.Error.Codigo,
                resultado.Error.Mensaje,
                resultado.Error.Tipo == TipoError.Tecnico);
    }

    /// <summary>
    /// Lista el historial de consentimientos registrados para una persona junto con los metadatos del
    /// respaldo digital vinculado (CA-1, CA-2).
    /// </summary>
    public async Task<Resultado<IReadOnlyList<ConsentimientoConsultado>>> ConsultarConsentimientosPorPersona(
        Guid personaId,
        CancellationToken ct = default)
    {
        if (personaId == Guid.Empty)
        {
            return Error.Funcional("E-PER-PERSONA-REQUERIDA", "El identificador de la persona es obligatorio.");
        }

        var sesionActiva = ValidarSesionActiva();
        if (sesionActiva.EsFallo)
        {
            return sesionActiva.Error;
        }

        try
        {
            await using var tx = await _unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            var permiso = await ValidarPermisoEnTransaccionAsync(tx, sesionActiva.Valor, ct).ConfigureAwait(false);
            if (permiso.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return permiso.Error;
            }

            var persona = await _personas.ObtenerPorId(tx, personaId, ct).ConfigureAwait(false);
            if (persona is null)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional("E-PER-NO-ENCONTRADA", "La persona indicada no existe en el registro institucional.");
            }

            var archivosPorId = new Dictionary<Guid, ArchivoDigital?>();
            var lista = new List<ConsentimientoConsultado>(persona.Consentimientos.Count);
            foreach (var c in persona.Consentimientos)
            {
                ArchivoDigital? archivo = null;
                if (c.ArchivoId is { } archivoId && !archivosPorId.TryGetValue(archivoId, out archivo))
                {
                    archivo = await _archivos.ObtenerPorId(tx, archivoId, ct).ConfigureAwait(false);
                    archivosPorId[archivoId] = archivo;
                }

                lista.Add(new ConsentimientoConsultado(
                    c.ConsentimientoId,
                    c.PersonaId,
                    c.Finalidad,
                    c.Otorgado,
                    c.FechaUtc,
                    c.ArchivoId,
                    archivo?.Nombre,
                    archivo?.Huella,
                    archivo?.TamanoBytes));
            }

            await tx.Deshacer(ct).ConfigureAwait(false);
            return Resultado<IReadOnlyList<ConsentimientoConsultado>>.Exito(lista);
        }
        catch (DbException ex)
        {
            return _traductorErrores.Traducir(ex);
        }
    }

    /// <summary>
    /// Recupera el archivo binario firmado asociado a un consentimiento y valida su integridad SHA-256
    /// contra los metadatos archivados en <c>cmp_archivo_digital</c>.
    /// </summary>
    public async Task<Resultado<RespaldoConsentimiento>> ObtenerRespaldoConsentimiento(
        Guid consentimientoId,
        CancellationToken ct = default)
    {
        if (consentimientoId == Guid.Empty)
        {
            return Error.Funcional("E-PER-CONSENTIMIENTO-ID", "El identificador del consentimiento es obligatorio.");
        }

        var sesionActiva = ValidarSesionActiva();
        if (sesionActiva.EsFallo)
        {
            return sesionActiva.Error;
        }

        ArchivoDigital? archivo;
        try
        {
            await using var tx = await _unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            var permiso = await ValidarPermisoEnTransaccionAsync(tx, sesionActiva.Valor, ct).ConfigureAwait(false);
            if (permiso.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return permiso.Error;
            }

            var consentimiento = await _consentimientos.ObtenerPorId(tx, consentimientoId, ct).ConfigureAwait(false);
            if (consentimiento is null)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional("E-PER-CONSENTIMIENTO-NO-ENCONTRADO", "El consentimiento indicado no existe.");
            }

            if (consentimiento.ArchivoId is not { } archivoId)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional(
                    "E-CMP-RESPALDO-NO-DISPONIBLE",
                    "El registro de consentimiento no tiene un respaldo digital asociado.");
            }

            archivo = await _archivos.ObtenerPorId(tx, archivoId, ct).ConfigureAwait(false);
            await tx.Deshacer(ct).ConfigureAwait(false);

            if (archivo is null)
            {
                return Error.Funcional(
                    "E-CMP-RESPALDO-NO-DISPONIBLE",
                    "Los metadatos del respaldo digital no se encuentran disponibles.");
            }
        }
        catch (DbException ex)
        {
            return _traductorErrores.Traducir(ex);
        }

        if (_almacen is null)
        {
            return Error.Funcional(
                "E-CMP-RESPALDO-NO-DISPONIBLE",
                "El almacén binario de respaldos digitales no está disponible.");
        }

        var contenido = await _almacen.Leer(archivo.ArchivoId, ct).ConfigureAwait(false);
        if (contenido is null)
        {
            return Error.Funcional(
                "E-CMP-RESPALDO-NO-DISPONIBLE",
                "El archivo binario del respaldo firmado no se encuentra disponible en el almacenamiento.");
        }

        var huellaCalculada = Convert.ToHexStringLower(SHA256.HashData(contenido));
        if (!string.Equals(huellaCalculada, archivo.Huella, StringComparison.Ordinal)
            || contenido.LongLength != archivo.TamanoBytes)
        {
            return Error.Tecnico(
                "E-CMP-INTEGRIDAD-RESPALDO",
                "El archivo binario almacenado no coincide con la huella SHA-256 registrada.");
        }

        return new RespaldoConsentimiento(
            archivo.ArchivoId,
            archivo.Nombre,
            archivo.TipoDocumentalComoTexto(),
            archivo.ClasificacionComoTexto(),
            archivo.Huella,
            archivo.TamanoBytes,
            contenido);
    }

    /// <summary>
    /// Registra un nuevo consentimiento vigente con respaldo digital archivado
    /// (<c>ServicioRegistrarConsentimientoDeDatos.otorgarConsentimiento</c>; CA-1).
    /// </summary>
    public Task<Resultado<ConsentimientoRegistrado>> OtorgarConsentimiento(
        OtorgarConsentimientoComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        return EjecutarRegistroAsync(
            new SolicitudRegistro(
                comando.ComandoId,
                comando.PersonaId,
                comando.Finalidad,
                comando.Respaldo,
                OperacionOtorgar,
                RequiereRespaldo: true,
                static (persona, consentimientoId, finalidad, ahoraUtc, archivoId) =>
                    persona.OtorgarConsentimiento(consentimientoId, finalidad, ahoraUtc, archivoId ?? Guid.Empty)),
            ct);
    }

    /// <summary>
    /// Registra una revocatoria inmutable sin eliminar otorgamientos previos
    /// (<c>ServicioRegistrarConsentimientoDeDatos.revocarConsentimiento</c>; CA-2).
    /// </summary>
    public Task<Resultado<ConsentimientoRegistrado>> RevocarConsentimiento(
        RevocarConsentimientoComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        return EjecutarRegistroAsync(
            new SolicitudRegistro(
                comando.ComandoId,
                comando.PersonaId,
                comando.Finalidad,
                comando.Respaldo,
                OperacionRevocar,
                RequiereRespaldo: false,
                static (persona, consentimientoId, finalidad, ahoraUtc, archivoId) =>
                    persona.RevocarConsentimiento(consentimientoId, finalidad, ahoraUtc, archivoId)),
            ct);
    }

    private async Task<Resultado<ConsentimientoRegistrado>> EjecutarRegistroAsync(
        SolicitudRegistro solicitud,
        CancellationToken ct)
    {
        var contexto = PrepararContextoRegistro(solicitud);
        if (contexto.EsFallo)
        {
            return contexto.Error;
        }

        var estadoArchivo = new EstadoRespaldoGuardado();
        try
        {
            await using var tx = await _unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            return await EjecutarRegistroEnTransaccionAsync(tx, solicitud, contexto.Valor, estadoArchivo, ct).ConfigureAwait(false);
        }
        catch (DbException ex)
        {
            await LimpiarArchivoHuerfanoAsync(estadoArchivo.ArchivoId).ConfigureAwait(false);
            return _traductorErrores.Traducir(ex);
        }
        catch
        {
            await LimpiarArchivoHuerfanoAsync(estadoArchivo.ArchivoId).ConfigureAwait(false);
            throw;
        }
    }

    private Resultado<ContextoRegistro> PrepararContextoRegistro(SolicitudRegistro solicitud)
    {
        if (solicitud.ComandoId == Guid.Empty)
        {
            return Error.Funcional("E-COM-COMANDO-ID", "El identificador del comando es obligatorio.");
        }

        if (solicitud.PersonaId == Guid.Empty)
        {
            return Error.Funcional("E-PER-PERSONA-REQUERIDA", "El identificador de la persona es obligatorio.");
        }

        var sesionActiva = ValidarSesionActiva();
        if (sesionActiva.EsFallo)
        {
            return sesionActiva.Error;
        }

        var ahoraUtc = _reloj.GetUtcNow().ToUniversalTime();
        var faltaRespaldoFirmado = solicitud.RequiereRespaldo && solicitud.Respaldo?.Contenido is not { IsEmpty: false };
        var respaldoPreparado = faltaRespaldoFirmado || solicitud.Respaldo is null
            ? Resultado<RespaldoPreparado?>.Exito(null)
            : ConstruirRespaldo(solicitud.Respaldo, ahoraUtc, sesionActiva.Valor);

        return respaldoPreparado.EsFallo
            ? respaldoPreparado.Error
            : new ContextoRegistro(sesionActiva.Valor, ahoraUtc, faltaRespaldoFirmado, respaldoPreparado.Valor);
    }

    private async Task<Resultado<ConsentimientoRegistrado>> EjecutarRegistroEnTransaccionAsync(
        ITransaccionUnidadDeTrabajo tx,
        SolicitudRegistro solicitud,
        ContextoRegistro contexto,
        EstadoRespaldoGuardado estadoArchivo,
        CancellationToken ct)
    {
        var precondicion = await ValidarPrecondicionesTransaccionAsync(tx, contexto, ct).ConfigureAwait(false);
        if (precondicion.EsFallo)
        {
            await tx.Deshacer(ct).ConfigureAwait(false);
            return precondicion.Error;
        }

        var previo = await VerificarIdempotenciaAsync(tx, solicitud, contexto.RespaldoPreparado, ct).ConfigureAwait(false);
        if (previo.EsFallo)
        {
            return previo.Error;
        }

        if (previo.Valor is { } existente)
        {
            return existente;
        }

        return await PersistirYConfirmarConsentimientoAsync(tx, solicitud, contexto, estadoArchivo, ct).ConfigureAwait(false);
    }

    private async Task<Resultado> ValidarPrecondicionesTransaccionAsync(
        ITransaccionUnidadDeTrabajo tx,
        ContextoRegistro contexto,
        CancellationToken ct)
    {
        var permiso = await ValidarPermisoEnTransaccionAsync(tx, contexto.ActorId, ct).ConfigureAwait(false);
        if (permiso.EsFallo)
        {
            return permiso.Error;
        }

        return contexto.FaltaRespaldoFirmado
            ? Error.Funcional(
                "E-CMP-RESPALDO-REQUERIDO",
                "Debe adjuntar el respaldo digital firmado del consentimiento.")
            : Resultado.Exito();
    }

    private async Task<Resultado<ConsentimientoRegistrado?>> VerificarIdempotenciaAsync(
        ITransaccionUnidadDeTrabajo tx,
        SolicitudRegistro solicitud,
        RespaldoPreparado? respaldoSolicitado,
        CancellationToken ct)
    {
        var previo = await tx.YaProcesado(solicitud.ComandoId, solicitud.Operacion, EntidadTabla, ct).ConfigureAwait(false);
        if (previo.EsFallo)
        {
            await tx.Deshacer(ct).ConfigureAwait(false);
            return previo.Error;
        }

        if (previo.Valor is not { } existente)
        {
            return Resultado<ConsentimientoRegistrado?>.Exito(null);
        }

        var resultadoPrevio = ResolverIdempotencia(existente, solicitud.PersonaId, solicitud.Finalidad);
        if (resultadoPrevio.EsFallo)
        {
            await tx.Deshacer(ct).ConfigureAwait(false);
            return resultadoPrevio.Error;
        }

        return await ValidarRespaldoIdempotenteAsync(tx, resultadoPrevio.Valor, respaldoSolicitado, ct).ConfigureAwait(false);
    }

    private async Task<Resultado<ConsentimientoRegistrado?>> ValidarRespaldoIdempotenteAsync(
        ITransaccionUnidadDeTrabajo tx,
        ConsentimientoRegistrado resultadoPrevio,
        RespaldoPreparado? respaldoSolicitado,
        CancellationToken ct)
    {
        var archivoPrevio = resultadoPrevio.ArchivoId is { } idPrevio
            ? await _archivos.ObtenerPorId(tx, idPrevio, ct).ConfigureAwait(false)
            : null;
        await tx.Deshacer(ct).ConfigureAwait(false);

        if (resultadoPrevio.ArchivoId is not null && archivoPrevio is null)
        {
            return Error.Tecnico(
                "E-CMP-RESPALDO-NO-DISPONIBLE",
                "Los metadatos del respaldo digital no se encuentran disponibles.");
        }

        if (!RespaldosCoinciden(archivoPrevio, respaldoSolicitado?.Archivo))
        {
            return Error.Funcional(
                "E-COM-IDEMPOTENCIA-CONFLICTO",
                "El identificador del comando ya fue utilizado con un respaldo distinto.");
        }

        return resultadoPrevio;
    }

    private async Task<Resultado<ConsentimientoRegistrado>> PersistirYConfirmarConsentimientoAsync(
        ITransaccionUnidadDeTrabajo tx,
        SolicitudRegistro solicitud,
        ContextoRegistro contexto,
        EstadoRespaldoGuardado estadoArchivo,
        CancellationToken ct)
    {
        var persona = await _personas.ObtenerPorId(tx, solicitud.PersonaId, ct).ConfigureAwait(false);
        if (persona is null)
        {
            await tx.Deshacer(ct).ConfigureAwait(false);
            return Error.Funcional("E-PER-NO-ENCONTRADA", "La persona indicada no existe en el registro institucional.");
        }

        var consentimientoId = Guid.CreateVersion7();
        var archivoId = contexto.RespaldoPreparado?.Archivo.ArchivoId;
        var operacionDominio = solicitud.AccionDominio(persona, consentimientoId, solicitud.Finalidad, contexto.AhoraUtc, archivoId);
        if (operacionDominio.EsFallo)
        {
            await tx.Deshacer(ct).ConfigureAwait(false);
            return operacionDominio.Error;
        }

        var respaldoGuardado = await PersistirRespaldoAsync(tx, contexto.RespaldoPreparado, estadoArchivo, ct).ConfigureAwait(false);
        if (respaldoGuardado.EsFallo)
        {
            await tx.Deshacer(ct).ConfigureAwait(false);
            return respaldoGuardado.Error;
        }

        return await InsertarYConfirmarConsentimientoAsync(tx, solicitud, operacionDominio.Valor, estadoArchivo, ct).ConfigureAwait(false);
    }

    private async Task<Resultado> PersistirRespaldoAsync(
        ITransaccionUnidadDeTrabajo tx,
        RespaldoPreparado? preparado,
        EstadoRespaldoGuardado estadoArchivo,
        CancellationToken ct)
    {
        if (preparado is null)
        {
            return Resultado.Exito();
        }

        await _archivos.Insertar(tx, preparado.Archivo, ct).ConfigureAwait(false);
        if (preparado.Contenido is not { } bytes)
        {
            return Resultado.Exito();
        }

        if (_almacen is null)
        {
            return Error.Tecnico(
                "E-CMP-ALMACEN-NO-CONFIGURADO",
                "El almacén binario de archivos digitales no está configurado en el servicio.");
        }

        await _almacen.Guardar(preparado.Archivo.ArchivoId, bytes, ct).ConfigureAwait(false);
        estadoArchivo.ArchivoId = preparado.Archivo.ArchivoId;
        return Resultado.Exito();
    }

    private async Task<Resultado<ConsentimientoRegistrado>> InsertarYConfirmarConsentimientoAsync(
        ITransaccionUnidadDeTrabajo tx,
        SolicitudRegistro solicitud,
        ConsentimientoDatos registro,
        EstadoRespaldoGuardado estadoArchivo,
        CancellationToken ct)
    {
        await _consentimientos.Insertar(tx, registro, ct).ConfigureAwait(false);

        var salida = new ConsentimientoRegistrado(
            registro.ConsentimientoId,
            registro.PersonaId,
            registro.Finalidad,
            registro.Otorgado,
            registro.FechaUtc,
            registro.ArchivoId);

        var confirmacion = await tx.Confirmar(
            solicitud.ComandoId,
            solicitud.Operacion,
            EntidadTabla,
            registro.ConsentimientoId.ToString("D"),
            salida,
            ct).ConfigureAwait(false);

        if (confirmacion.EsFallo)
        {
            await LimpiarArchivoHuerfanoAsync(estadoArchivo.ArchivoId).ConfigureAwait(false);
        }

        return confirmacion;
    }

    private async Task LimpiarArchivoHuerfanoAsync(Guid? archivoGuardadoId)
    {
        if (archivoGuardadoId is { } idHuerfano && _almacen is not null)
        {
            await _almacen.EliminarSiExiste(idHuerfano, CancellationToken.None).ConfigureAwait(false);
        }
    }

    private sealed record SolicitudRegistro(
        Guid ComandoId,
        Guid PersonaId,
        string Finalidad,
        DatosArchivoRespaldo? Respaldo,
        string Operacion,
        bool RequiereRespaldo,
        Func<Persona, Guid, string, DateTimeOffset, Guid?, Resultado<ConsentimientoDatos>> AccionDominio);

    private sealed record ContextoRegistro(
        Guid ActorId,
        DateTimeOffset AhoraUtc,
        bool FaltaRespaldoFirmado,
        RespaldoPreparado? RespaldoPreparado);

    private sealed class EstadoRespaldoGuardado
    {
        public Guid? ArchivoId { get; set; }
    }

    private Resultado<Guid> ValidarSesionActiva() =>
        !_sesion.Autenticada || _sesion.EsSistema || _sesion.UsuarioId is not { } actorId || actorId == Guid.Empty
            ? Error.Funcional(
                "E-SEG-SESION",
                "Se requiere una sesión de usuario autenticada para registrar o consultar consentimientos.")
            : actorId;

    private async Task<Resultado> ValidarPermisoEnTransaccionAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        CancellationToken ct)
    {
        var rolesYPermisos = await _sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        return rolesYPermisos.Permisos.Contains(PermisoRegistrarConsentimiento, StringComparer.Ordinal)
            ? Resultado.Exito()
            : Error.Funcional(
                "E-SEG-PERMISO-DENEGADO",
                "Solo un usuario autorizado con el permiso d3.registrar_consentimiento_de_datos puede registrar, revocar o consultar consentimientos.");
    }

    private Resultado<RespaldoPreparado?> ConstruirRespaldo(
        DatosArchivoRespaldo respaldo,
        DateTimeOffset ahoraUtc,
        Guid actorId)
    {
        var huella = respaldo.Huella;
        var tamanoBytes = respaldo.TamanoBytes;
        if (respaldo.Contenido is { } bytes)
        {
            if (bytes.Length == 0)
            {
                return Error.Funcional(
                    "E-CMP-RESPALDO-VACIO",
                    "El contenido binario del respaldo digital firmado no puede estar vacío.");
            }

            if (_almacen is null)
            {
                return Error.Tecnico(
                    "E-CMP-ALMACEN-NO-CONFIGURADO",
                    "El almacén binario de archivos digitales no está configurado en el servicio.");
            }

            var huellaServidor = Convert.ToHexStringLower(SHA256.HashData(bytes.Span));
            if (!string.IsNullOrWhiteSpace(huella)
                && !string.Equals(huella.Trim(), huellaServidor, StringComparison.OrdinalIgnoreCase))
            {
                return Error.Funcional(
                    "E-CMP-HUELLA-INCONSISTENTE",
                    "La huella SHA-256 informada no coincide con el contenido del respaldo digital.");
            }

            if (tamanoBytes > 0 && tamanoBytes != bytes.Length)
            {
                return Error.Funcional(
                    "E-CMP-TAMANO-INCONSISTENTE",
                    "El tamaño informado no coincide con los bytes del respaldo digital.");
            }

            huella = huellaServidor;
            tamanoBytes = bytes.Length;
        }

        var tipo = ArchivoDigital.ParsearTipoDocumental(respaldo.TipoDocumental);
        if (tipo.EsFallo)
        {
            return tipo.Error;
        }

        var clasificacion = ArchivoDigital.ParsearClasificacion(respaldo.Clasificacion);
        if (clasificacion.EsFallo)
        {
            return clasificacion.Error;
        }

        var archivo = ArchivoDigital.Crear(
            Guid.CreateVersion7(),
            respaldo.Nombre,
            tipo.Valor,
            clasificacion.Valor,
            huella,
            tamanoBytes,
            ahoraUtc,
            actorId,
            respaldo.PoliticaRetencionId,
            respaldo.ConservarHasta);

        return archivo.EsFallo
            ? archivo.Error
            : Resultado<RespaldoPreparado?>.Exito(new RespaldoPreparado(archivo.Valor, respaldo.Contenido));
    }

    private sealed record RespaldoPreparado(ArchivoDigital Archivo, ReadOnlyMemory<byte>? Contenido);

    private static Resultado<ConsentimientoRegistrado> ResolverIdempotencia(
        ComandoProcesado existente,
        Guid personaSolicitada,
        string finalidadSolicitada)
    {
        var recuperado = existente.Como<ConsentimientoRegistrado>();
        var finalidadLimpia = finalidadSolicitada?.Trim() ?? string.Empty;
        if (recuperado.PersonaId != personaSolicitada
            || !string.Equals(recuperado.Finalidad, finalidadLimpia, StringComparison.OrdinalIgnoreCase))
        {
            return Error.Funcional(
                "E-COM-IDEMPOTENCIA-CONFLICTO",
                "El identificador del comando ya fue utilizado para una persona o finalidad distinta.");
        }

        return recuperado;
    }

    private static bool RespaldosCoinciden(ArchivoDigital? anterior, ArchivoDigital? solicitado) =>
        anterior is null
            ? solicitado is null
            : solicitado is not null
                && string.Equals(anterior.Nombre, solicitado.Nombre, StringComparison.Ordinal)
                && anterior.TipoDocumental == solicitado.TipoDocumental
                && anterior.Clasificacion == solicitado.Clasificacion
                && string.Equals(anterior.Huella, solicitado.Huella, StringComparison.Ordinal)
                && anterior.TamanoBytes == solicitado.TamanoBytes
                && anterior.PoliticaRetencionId == solicitado.PoliticaRetencionId
                && anterior.ConservarHasta == solicitado.ConservarHasta;

    private static RespuestaConsentimientoDatos MapearParaServicio(Resultado<ConsentimientoRegistrado> resultado) =>
        resultado.EsExito
            ? new RespuestaConsentimientoDatos(true, resultado.Valor, null, null, false)
            : new RespuestaConsentimientoDatos(
                false,
                null,
                resultado.Error.Codigo,
                resultado.Error.Mensaje,
                resultado.Error.Tipo == TipoError.Tecnico);
}
