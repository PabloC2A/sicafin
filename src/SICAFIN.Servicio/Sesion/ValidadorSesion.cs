using System.Collections.Concurrent;
using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text;
using Grpc.Core;
using Grpc.Core.Interceptors;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;

namespace SICAFIN.Servicio.Sesion;

/// <summary>Parámetros de seguridad configurables de sesión.</summary>
public sealed class OpcionesSeguridad
{
    /// <summary>Tiempo de inactividad deslizante en minutos (30 por defecto).</summary>
    [Range(1, 480)]
    public int MinutosInactividad { get; init; } = 30;

    /// <summary>Duración absoluta máxima de una sesión en minutos (8 horas por defecto, ASVS 7.3.2).</summary>
    [Range(30, 1440)]
    public int MinutosExpiracionAbsoluta { get; init; } = 480;

    /// <summary>Número máximo de intentos fallidos antes de bloquear (5 por defecto).</summary>
    [Range(1, 20)]
    public int MaxIntentosFallidos { get; init; } = 5;
}

/// <summary>Validador generado en compilación para <see cref="OpcionesSeguridad"/>.</summary>
[OptionsValidator]
public sealed partial class ValidadorOpcionesSeguridad : IValidateOptions<OpcionesSeguridad>;

/// <summary>Datos validados de una sesión humana activa.</summary>
public sealed record DatosSesionValidada(
    Guid SesionId,
    Guid UsuarioId,
    string NombreUsuario,
    IReadOnlyList<string> Roles);

/// <summary>Resultado de validar un token de sesión sin depender de <c>SICAFIN.Dominio</c>.</summary>
public sealed record ResultadoValidacionSesion(
    bool EsValida,
    DatosSesionValidada? Sesion,
    string? CodigoError,
    string? MensajeError)
{
    internal static ResultadoValidacionSesion Valida(DatosSesionValidada sesion) =>
        new(true, sesion, null, null);

    internal static ResultadoValidacionSesion Rechazada(string codigo, string mensaje) =>
        new(false, null, codigo, mensaje);
}

/// <summary>
/// Interceptor gRPC que valida el encabezado <c>sicafin-sesion</c> contra
/// <c>aud_sesion_usuario.huella_token</c>, rechaza la sesión técnica de <c>sistema</c> por red y
/// propaga la sesión validada en <see cref="SesionActual"/>.
/// </summary>
public sealed partial class ValidadorSesion : Interceptor, IActividadDesbloqueoSesion
{
    private const string CodigoSesionInvalida = "E-SEG-SESION";
    private const string CodigoSesionVencida = "E-SEG-SESION-VENCIDA";
    private const string CodigoSesionBloqueada = "E-SEG-SESION-BLOQUEADA";

    private readonly IRepositorioValidacionSesion _repositorio;
    private readonly IOptions<OpcionesSeguridad> _opciones;
    private readonly ILogger<ValidadorSesion> _logger;
    private readonly TimeProvider _reloj;
    private readonly ConcurrentDictionary<Guid, DateTimeOffset> _ultimaActividad = new();
    private readonly ConcurrentDictionary<Guid, byte> _sesionesBloqueadas = new();
    private long _ultimaPodaTicks;

    /// <summary>
    /// Inicializa el validador de sesión gRPC usando la fábrica de conexiones por compatibilidad.
    /// Es <c>internal</c> para que el host componga solo mediante el puerto.
    /// </summary>
    internal ValidadorSesion(
        FabricaConexiones fabrica,
        IOptions<OpcionesSeguridad> opciones,
        ILogger<ValidadorSesion> logger,
        TimeProvider? reloj = null)
        : this(
            new RepositorioValidacionSesion(fabrica),
            opciones,
            logger,
            reloj)
    {
    }

    /// <summary>Inicializa el validador de sesión gRPC mediante el puerto de validación en persistencia.</summary>
    public ValidadorSesion(
        IRepositorioValidacionSesion repositorio,
        IOptions<OpcionesSeguridad> opciones,
        ILogger<ValidadorSesion> logger,
        TimeProvider? reloj = null)
    {
        ArgumentNullException.ThrowIfNull(repositorio);
        ArgumentNullException.ThrowIfNull(opciones);
        ArgumentNullException.ThrowIfNull(logger);

        _repositorio = repositorio;
        _opciones = opciones;
        _logger = logger;
        _reloj = reloj ?? TimeProvider.System;
    }

    /// <summary>Opciones vigentes de expiración e intentos.</summary>
    public OpcionesSeguridad Opciones => _opciones.Value;

    /// <summary>Cantidad de sesiones rastreadas en memoria (diagnóstico y pruebas).</summary>
    internal int CantidadSesionesRastreadas => _ultimaActividad.Count;

    /// <summary>Registra la actividad inicial o reciente de una sesión humana abierta.</summary>
    public void RegistrarActividad(Guid sesionId)
    {
        if (sesionId == Guid.Empty || sesionId == SesionActual.SesionTecnicaSistemaId)
        {
            return;
        }

        var ahora = _reloj.GetUtcNow();
        _ultimaActividad.AddOrUpdate(sesionId, ahora, (_, previa) => ahora > previa ? ahora : previa);
        PodarVencidasSiCorresponde(ahora);
    }

    /// <inheritdoc />
    public bool EsActividadVigente(Guid sesionId) =>
        _ultimaActividad.TryGetValue(sesionId, out var previa) &&
        _reloj.GetUtcNow() - previa <= TimeSpan.FromMinutes(Opciones.MinutosInactividad);

    /// <inheritdoc />
    public bool RenovarActividad(Guid sesionId)
    {
        var ahora = _reloj.GetUtcNow();
        while (_ultimaActividad.TryGetValue(sesionId, out var previa))
        {
            if (ahora - previa > TimeSpan.FromMinutes(Opciones.MinutosInactividad))
            {
                return false;
            }

            if (_ultimaActividad.TryUpdate(sesionId, ahora > previa ? ahora : previa, previa))
            {
                return true;
            }
        }

        return false;
    }

    /// <inheritdoc />
    public bool MarcarBloqueada(Guid sesionId)
    {
        if (!EsActividadVigente(sesionId))
        {
            return false;
        }

        _sesionesBloqueadas[sesionId] = 1;
        return true;
    }

    /// <inheritdoc />
    public bool DesbloquearYRenovar(Guid sesionId)
    {
        if (!RenovarActividad(sesionId))
        {
            _sesionesBloqueadas.TryRemove(sesionId, out _);
            return false;
        }

        _sesionesBloqueadas.TryRemove(sesionId, out _);
        return true;
    }

    /// <inheritdoc />
    public bool RotarActividad(Guid sesionAnteriorId, Guid nuevaSesionId)
    {
        if (nuevaSesionId == Guid.Empty || nuevaSesionId == SesionActual.SesionTecnicaSistemaId)
        {
            return false;
        }

        if (!EsActividadVigente(sesionAnteriorId))
        {
            _ultimaActividad.TryRemove(sesionAnteriorId, out _);
            _sesionesBloqueadas.TryRemove(sesionAnteriorId, out _);
            return false;
        }

        _ultimaActividad.TryRemove(sesionAnteriorId, out _);
        _sesionesBloqueadas.TryRemove(sesionAnteriorId, out _);
        var ahora = _reloj.GetUtcNow();
        _ultimaActividad.AddOrUpdate(nuevaSesionId, ahora, (_, previa) => ahora > previa ? ahora : previa);
        return true;
    }

    /// <inheritdoc />
    public void RevocarSesiones(IEnumerable<Guid> sesionesIds)
    {
        ArgumentNullException.ThrowIfNull(sesionesIds);
        foreach (var sesionId in sesionesIds)
        {
            _ultimaActividad.TryRemove(sesionId, out _);
            _sesionesBloqueadas.TryRemove(sesionId, out _);
        }
    }

    /// <summary>Cierra y revoca de inmediato una sesión humana activa en memoria y persistencia.</summary>
    public async Task<bool> CerrarSesionActivaAsync(Guid sesionId, CancellationToken ct = default)
    {
        if (sesionId == Guid.Empty || sesionId == SesionActual.SesionTecnicaSistemaId)
        {
            return false;
        }

        _ultimaActividad.TryRemove(sesionId, out _);
        _sesionesBloqueadas.TryRemove(sesionId, out _);
        var resultado = await _repositorio
            .CerrarSesionPorVencimiento(sesionId, _reloj.GetUtcNow().ToUniversalTime(), ct)
            .ConfigureAwait(false);
        return resultado.Exito;
    }

    private void PodarVencidasSiCorresponde(DateTimeOffset ahora)
    {
        if (_ultimaActividad.IsEmpty)
        {
            return;
        }

        var vigencia = TimeSpan.FromMinutes(Opciones.MinutosInactividad);
        var ultimaPoda = Interlocked.Read(ref _ultimaPodaTicks);
        if (ultimaPoda != 0 && ahora.UtcTicks - ultimaPoda < vigencia.Ticks)
        {
            return;
        }

        if (Interlocked.CompareExchange(ref _ultimaPodaTicks, ahora.UtcTicks, ultimaPoda) != ultimaPoda)
        {
            return;
        }

        foreach (var entrada in _ultimaActividad)
        {
            if (ahora - entrada.Value > vigencia)
            {
                _ultimaActividad.TryRemove(entrada);
                _sesionesBloqueadas.TryRemove(entrada.Key, out _);
            }
        }
    }

    /// <inheritdoc />
    public override Task<TResponse> UnaryServerHandler<TRequest, TResponse>(
        TRequest request,
        ServerCallContext context,
        UnaryServerMethod<TRequest, TResponse> continuation)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(continuation);

        return EjecutarConAmbito(context, () => continuation(request, context));
    }

    /// <inheritdoc />
    public override Task ServerStreamingServerHandler<TRequest, TResponse>(
        TRequest request,
        IServerStreamWriter<TResponse> responseStream,
        ServerCallContext context,
        ServerStreamingServerMethod<TRequest, TResponse> continuation)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(continuation);

        return EjecutarConAmbito(context, async () =>
        {
            await continuation(request, responseStream, context).ConfigureAwait(false);
            return true;
        });
    }

    /// <inheritdoc />
    public override Task<TResponse> ClientStreamingServerHandler<TRequest, TResponse>(
        IAsyncStreamReader<TRequest> requestStream,
        ServerCallContext context,
        ClientStreamingServerMethod<TRequest, TResponse> continuation)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(continuation);

        return EjecutarConAmbito(context, () => continuation(requestStream, context));
    }

    /// <inheritdoc />
    public override Task DuplexStreamingServerHandler<TRequest, TResponse>(
        IAsyncStreamReader<TRequest> requestStream,
        IServerStreamWriter<TResponse> responseStream,
        ServerCallContext context,
        DuplexStreamingServerMethod<TRequest, TResponse> continuation)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(continuation);

        return EjecutarConAmbito(context, async () =>
        {
            await continuation(requestStream, responseStream, context).ConfigureAwait(false);
            return true;
        });
    }

    private async Task<TResponse> EjecutarConAmbito<TResponse>(ServerCallContext context, Func<Task<TResponse>> accion)
    {
        IDisposable ambito;
        if (EsAnonimo(context))
        {
            ambito = SesionActual.SinSesion();
        }
        else
        {
            var sesion = await ExigirSesion(context).ConfigureAwait(false);
            // SesionActual.Establecer modifica AsyncLocal en este mismo método async para que fluya hacia accion().
            ambito = SesionActual.Establecer(sesion.UsuarioId, sesion.NombreUsuario, sesion.SesionId, sesion.Roles);
        }

        using (ambito)
        {
            return await accion().ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Valida un token opaco <c>sicafin-sesion</c> contra la base de datos sin registrar nunca el
    /// token en claro ni exponer la sesión técnica de <c>sistema</c>.
    /// </summary>
    public Task<ResultadoValidacionSesion> ValidarToken(string? token, CancellationToken ct = default) =>
        ValidarToken(token, renovarActividad: true, ct);

    private async Task<ResultadoValidacionSesion> ValidarToken(
        string? token, bool renovarActividad, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return ResultadoValidacionSesion.Rechazada(CodigoSesionInvalida, "La sesión no es válida o no fue proporcionada.");
        }

        var limpio = token.Trim();
        if (Guid.TryParse(limpio, out var guidToken) &&
            (guidToken == SesionActual.SesionTecnicaSistemaId || guidToken == SesionActual.UsuarioSistemaId))
        {
            return ResultadoValidacionSesion.Rechazada(CodigoSesionInvalida, "La sesión técnica del sistema no puede utilizarse por red.");
        }

        var huella = SesionActual.CalcularHuellaToken(limpio);

        var sesion = await _repositorio.ObtenerSesionActivaPorHuella(huella, ct).ConfigureAwait(false);
        if (sesion is null ||
            sesion.UsuarioId == SesionActual.UsuarioSistemaId ||
            sesion.SesionId == SesionActual.SesionTecnicaSistemaId ||
            string.IsNullOrWhiteSpace(sesion.HuellaToken) ||
            !HuellasCoinciden(huella, sesion.HuellaToken))
        {
            return ResultadoValidacionSesion.Rechazada(CodigoSesionInvalida, "La sesión es inválida, expiró o fue cerrada.");
        }

        var ahora = _reloj.GetUtcNow();
        if (sesion.InicioUtc is { } inicioUtc
            && ahora - inicioUtc > TimeSpan.FromMinutes(Opciones.MinutosExpiracionAbsoluta))
        {
            _ultimaActividad.TryRemove(sesion.SesionId, out _);
            _sesionesBloqueadas.TryRemove(sesion.SesionId, out _);
            await CerrarSesionPorVencimiento(sesion.SesionId, sesion.UsuarioId, sesion.NombreUsuario, ahora).ConfigureAwait(false);
            return ResultadoValidacionSesion.Rechazada(
                CodigoSesionVencida,
                "La sesión alcanzó su duración máxima permitida; inicie sesión nuevamente.");
        }

        if (!_ultimaActividad.TryGetValue(sesion.SesionId, out var ultimaActividad)
            || ahora - ultimaActividad > TimeSpan.FromMinutes(Opciones.MinutosInactividad))
        {
            _ultimaActividad.TryRemove(sesion.SesionId, out _);
            _sesionesBloqueadas.TryRemove(sesion.SesionId, out _);
            await CerrarSesionPorVencimiento(sesion.SesionId, sesion.UsuarioId, sesion.NombreUsuario, ahora).ConfigureAwait(false);
            return ResultadoValidacionSesion.Rechazada(
                CodigoSesionVencida,
                "La sesión expiró por inactividad o reinicio del servicio; inicie sesión nuevamente.");
        }

        if (renovarActividad)
        {
            _ultimaActividad.AddOrUpdate(sesion.SesionId, ahora, (_, previa) => ahora > previa ? ahora : previa);
        }

        return ResultadoValidacionSesion.Valida(
            new DatosSesionValidada(sesion.SesionId, sesion.UsuarioId, sesion.NombreUsuario, sesion.Roles));
    }

    private async Task CerrarSesionPorVencimiento(
        Guid sesionId,
        Guid usuarioId,
        string nombreUsuario,
        DateTimeOffset finUtc)
    {
        using var ambito = SesionActual.Establecer(usuarioId, nombreUsuario, sesionId, []);
        var resultado = await _repositorio.CerrarSesionPorVencimiento(
            sesionId,
            finUtc.ToUniversalTime(),
            CancellationToken.None).ConfigureAwait(false);

        if (!resultado.Exito)
        {
            LogCierreSesionVencidaFallido(_logger, sesionId, resultado.CodigoMotor ?? -1);
        }
    }

    private async Task<DatosSesionValidada> ExigirSesion(ServerCallContext context)
    {
        var token = context.RequestHeaders.GetValue(SesionActual.EncabezadoSesion);
        var permitidaBloqueada = context.Method is
            "/sicafin.control_acceso.v1.ServicioSeguridadYAdministracion/DesbloquearSesion"
            or "/sicafin.control_acceso.v1.ServicioSeguridadYAdministracion/BloquearSesion"
            or "/sicafin.control_acceso.v1.ServicioSeguridadYAdministracion/CerrarSesion";
        var renovarActividad = context.Method is not (
            "/sicafin.control_acceso.v1.ServicioSeguridadYAdministracion/DesbloquearSesion"
            or "/sicafin.control_acceso.v1.ServicioSeguridadYAdministracion/BloquearSesion");
        var resultado = await ValidarToken(token, renovarActividad, context.CancellationToken).ConfigureAwait(false);
        if (resultado.EsValida && resultado.Sesion is not null)
        {
            if (!permitidaBloqueada && _sesionesBloqueadas.ContainsKey(resultado.Sesion.SesionId))
            {
                LogSesionRechazada(_logger, context.Method, CodigoSesionBloqueada);
                var metadatosBloqueo = new Metadata { { "codigo-error", CodigoSesionBloqueada } };
                throw new RpcException(
                    new Status(StatusCode.PermissionDenied, $"{CodigoSesionBloqueada}: La sesión está bloqueada por inactividad."),
                    metadatosBloqueo);
            }

            return resultado.Sesion;
        }

        var codigo = resultado.CodigoError ?? CodigoSesionInvalida;
        var mensaje = resultado.MensajeError ?? "La sesión no es válida.";
        LogSesionRechazada(_logger, context.Method, codigo);
        var metadatos = new Metadata { { "codigo-error", codigo } };
        throw new RpcException(new Status(StatusCode.Unauthenticated, $"{codigo}: {mensaje}"), metadatos);
    }

    private static bool EsAnonimo(ServerCallContext context)
    {
        var http = context.GetHttpContext();
        return http.GetEndpoint()?.Metadata.GetMetadata<IAllowAnonymous>() is not null;
    }

    private static bool HuellasCoinciden(string calculada, string almacenada)
    {
        var bytesCalculados = Encoding.ASCII.GetBytes(calculada);
        var bytesAlmacenados = Encoding.ASCII.GetBytes(almacenada);
        return bytesCalculados.Length == bytesAlmacenados.Length &&
               CryptographicOperations.FixedTimeEquals(bytesCalculados, bytesAlmacenados);
    }

    [LoggerMessage(EventId = 1001, Level = LogLevel.Warning, Message = "Llamada gRPC rechazada en {Metodo} con código {Codigo}.")]
    private static partial void LogSesionRechazada(ILogger logger, string metodo, string codigo);

    [LoggerMessage(EventId = 1003, Level = LogLevel.Warning, Message = "No se pudo registrar el cierre de la sesión vencida {SesionId} (SQLite {CodigoMotor}).")]
    private static partial void LogCierreSesionVencidaFallido(ILogger logger, Guid sesionId, int codigoMotor);
}
