using System.Data.Common;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.PersonasSociosYOrganos;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Aplicacion.Puertos.TiposCompartidos;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.PersonasSociosYOrganos;
using SICAFIN.Dominio.TiposCompartidos;

namespace SICAFIN.Aplicacion.D3;

/// <summary>Metadatos del respaldo digital firmado que acompaña un registro de consentimiento.</summary>
public sealed record DatosArchivoRespaldo(
    string Nombre,
    string TipoDocumental,
    string Clasificacion,
    string Huella,
    long TamanoBytes,
    Guid PoliticaRetencionId,
    DateOnly? ConservarHasta = null);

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

/// <summary>Respuesta libre de tipos de dominio para adaptadores de transporte (ADR-034).</summary>
public sealed record RespuestaConsentimientoDatos(
    bool Exito,
    ConsentimientoRegistrado? Registro,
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

    /// <summary>Inicializa el servicio de registro de consentimientos LOPDP.</summary>
    public ServicioRegistrarConsentimientoDeDatos(
        IUnidadDeTrabajo unidadDeTrabajo,
        IPersonaRepositorio personas,
        IConsentimientoDatosRepositorio consentimientos,
        IArchivoDigitalRepositorio archivos,
        ISesionUsuarioRepositorio sesiones,
        ISesion sesion,
        ITraductorErrores traductorErrores,
        TimeProvider reloj)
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
            comando.ComandoId,
            comando.PersonaId,
            comando.Finalidad,
            comando.Respaldo,
            OperacionOtorgar,
            requiereRespaldo: true,
            static (persona, consentimientoId, finalidad, ahoraUtc, archivoId) =>
                persona.OtorgarConsentimiento(consentimientoId, finalidad, ahoraUtc, archivoId ?? Guid.Empty),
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
            comando.ComandoId,
            comando.PersonaId,
            comando.Finalidad,
            comando.Respaldo,
            OperacionRevocar,
            requiereRespaldo: false,
            static (persona, consentimientoId, finalidad, ahoraUtc, archivoId) =>
                persona.RevocarConsentimiento(consentimientoId, finalidad, ahoraUtc, archivoId),
            ct);
    }

    private async Task<Resultado<ConsentimientoRegistrado>> EjecutarRegistroAsync(
        Guid comandoId,
        Guid personaId,
        string finalidad,
        DatosArchivoRespaldo? respaldo,
        string operacion,
        bool requiereRespaldo,
        Func<Persona, Guid, string, DateTimeOffset, Guid?, Resultado<ConsentimientoDatos>> accionDominio,
        CancellationToken ct)
    {
        if (comandoId == Guid.Empty)
        {
            return Error.Funcional("E-COM-COMANDO-ID", "El identificador del comando es obligatorio.");
        }

        if (personaId == Guid.Empty)
        {
            return Error.Funcional("E-PER-PERSONA-REQUERIDA", "El identificador de la persona es obligatorio.");
        }

        if (!_sesion.Autenticada || _sesion.EsSistema || _sesion.UsuarioId is not { } actorId || actorId == Guid.Empty)
        {
            return Error.Funcional(
                "E-SEG-SESION",
                "Se requiere una sesión de usuario autenticada para registrar consentimientos.");
        }

        var ahoraUtc = _reloj.GetUtcNow().ToUniversalTime();
        Resultado<ArchivoDigital?> respaldoPreparado = respaldo is null
            ? (requiereRespaldo
                ? Error.Funcional("E-CMP-RESPALDO-REQUERIDO", "Debe adjuntar el respaldo digital firmado del consentimiento.")
                : Resultado<ArchivoDigital?>.Exito(null))
            : ConstruirRespaldo(respaldo, ahoraUtc, actorId);

        if (respaldoPreparado.EsFallo)
        {
            return respaldoPreparado.Error;
        }

        try
        {
            await using var tx = await _unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);

            var rolesYPermisos = await _sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
            if (!rolesYPermisos.Permisos.Contains(PermisoRegistrarConsentimiento, StringComparer.Ordinal))
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional(
                    "E-SEG-PERMISO-DENEGADO",
                    "Solo un usuario autorizado con el permiso d3.registrar_consentimiento_de_datos puede registrar o revocar consentimientos.");
            }

            var previo = await tx.YaProcesado(comandoId, operacion, EntidadTabla, ct).ConfigureAwait(false);
            if (previo.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return previo.Error;
            }

            if (previo.Valor is { } existente)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return ResolverIdempotencia(existente, personaId, finalidad);
            }

            var persona = await _personas.ObtenerPorId(tx, personaId, ct).ConfigureAwait(false);
            if (persona is null)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional("E-PER-NO-ENCONTRADA", "La persona indicada no existe en el registro institucional.");
            }

            var consentimientoId = Guid.CreateVersion7();
            var archivoId = respaldoPreparado.Valor?.ArchivoId;
            var operacionDominio = accionDominio(persona, consentimientoId, finalidad, ahoraUtc, archivoId);
            if (operacionDominio.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return operacionDominio.Error;
            }

            if (respaldoPreparado.Valor is { } archivo)
            {
                await _archivos.Insertar(tx, archivo, ct).ConfigureAwait(false);
            }

            var registro = operacionDominio.Valor;
            await _consentimientos.Insertar(tx, registro, ct).ConfigureAwait(false);

            var salida = new ConsentimientoRegistrado(
                registro.ConsentimientoId,
                registro.PersonaId,
                registro.Finalidad,
                registro.Otorgado,
                registro.FechaUtc,
                registro.ArchivoId);

            return await tx.Confirmar(
                comandoId,
                operacion,
                EntidadTabla,
                registro.ConsentimientoId.ToString("D"),
                salida,
                ct).ConfigureAwait(false);
        }
        catch (DbException ex)
        {
            return _traductorErrores.Traducir(ex);
        }
    }

    private static Resultado<ArchivoDigital?> ConstruirRespaldo(
        DatosArchivoRespaldo respaldo,
        DateTimeOffset ahoraUtc,
        Guid actorId)
    {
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
            respaldo.Huella,
            respaldo.TamanoBytes,
            ahoraUtc,
            actorId,
            respaldo.PoliticaRetencionId,
            respaldo.ConservarHasta);

        return archivo.EsFallo ? archivo.Error : Resultado<ArchivoDigital?>.Exito(archivo.Valor);
    }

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
