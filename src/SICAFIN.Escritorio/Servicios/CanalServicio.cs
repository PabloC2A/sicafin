using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Net.Http;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using System.Text.Json.Serialization;
using Grpc.Core;
using Grpc.Core.Interceptors;
using Grpc.Net.Client;
using SICAFIN.Contratos.Comun;

namespace SICAFIN.Escritorio.Servicios;

internal sealed class ConfiguracionEscritorioDto
{
    public string? DireccionServidor { get; init; }

    public string? RutaCertificadoCaInterna { get; init; }

    public string? HuellaSpkiCaSha256 { get; init; }

    public int? LimiteMensajeBytes { get; init; }

    public int? MaximoIntentosEscritura { get; init; }
}

[JsonSourceGenerationOptions(
    PropertyNameCaseInsensitive = true,
    ReadCommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true)]
[JsonSerializable(typeof(ConfiguracionEscritorioDto))]
internal sealed partial class ContextoJsonEscritorio : JsonSerializerContext;

internal enum EstadoConexionServidor
{
    Responde,
    ErrorTls,
    RespuestaInesperada,
    LimiteSolicitudes,
    SinConfirmar,
}

/// <summary>Configuración del canal gRPC sobre TLS del escritorio (U-01 CA-9, CA-13, ADR-032).</summary>
public sealed class OpcionesCanalServicio
{
    /// <summary>Nombre del archivo JSON de configuración ubicado junto al ejecutable del escritorio.</summary>
    public const string ArchivoConfiguracionPredeterminado = "escritorio.json";

    /// <summary>Dirección HTTPS del servicio en la LAN (puerto 5443 por defecto).</summary>
    public string DireccionServidor { get; init; } = "https://localhost:5443";

    /// <summary>Huella SHA-256 en hexadecimal minúsculo del SPKI de la CA interna o del servidor para pinning.</summary>
    public string? HuellaSpkiCaSha256 { get; init; }

    /// <summary>Certificado raíz de la CA interna privada usado para validar la cadena TLS.</summary>
    public X509Certificate2? CertificadoCaInterna { get; init; }

    /// <summary>Ruta opcional al archivo de certificado de la CA interna privada (.cer/.crt/.pem).</summary>
    public string? RutaCertificadoCaInterna { get; init; }

    /// <summary>Límite máximo de recepción y envío de mensajes (&gt;= 32 MB).</summary>
    public int LimiteMensajeBytes { get; init; } = 32 * 1024 * 1024;

    /// <summary>Número máximo de intentos ante errores transitorios de transporte.</summary>
    public int MaximoIntentosEscritura { get; init; } = 3;

    /// <summary>Retraso base para el retroceso exponencial entre reintentos.</summary>
    public TimeSpan RetrasoBaseReintento { get; init; } = TimeSpan.FromMilliseconds(200);

    /// <summary>
    /// Carga y valida la configuración del canal gRPC desde <c>escritorio.json</c> junto al
    /// ejecutable (o desde <paramref name="rutaArchivo"/>) exigiendo URL HTTPS, certificado de
    /// CA interna existente y huella SPKI SHA-256 de 64 caracteres hexadecimales.
    /// </summary>
    public static OpcionesCanalServicio CargarDesdeArchivo(string? rutaArchivo = null)
    {
        var ruta = string.IsNullOrWhiteSpace(rutaArchivo)
            ? Path.Combine(AppContext.BaseDirectory, ArchivoConfiguracionPredeterminado)
            : Path.GetFullPath(rutaArchivo);

        if (!File.Exists(ruta))
        {
            throw new InvalidOperationException(
                $"No se encontró el archivo de configuración del escritorio '{ruta}'. " +
                "Cree 'escritorio.json' junto al ejecutable con DireccionServidor (https://...), RutaCertificadoCaInterna y HuellaSpkiCaSha256.");
        }

        ConfiguracionEscritorioDto? dto;
        try
        {
            var contenido = File.ReadAllText(ruta);
            dto = JsonSerializer.Deserialize(contenido, ContextoJsonEscritorio.Default.ConfiguracionEscritorioDto);
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            throw new InvalidOperationException(
                $"El archivo de configuración '{ruta}' no tiene un formato JSON válido.",
                ex);
        }

        if (dto is null)
        {
            throw new InvalidOperationException($"El archivo de configuración '{ruta}' está vacío.");
        }

        if (string.IsNullOrWhiteSpace(dto.DireccionServidor)
            || !Uri.TryCreate(dto.DireccionServidor.Trim(), UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps)
        {
            throw new InvalidOperationException(
                $"La configuración DireccionServidor en '{ruta}' debe ser una URL HTTPS válida.");
        }

        if (string.IsNullOrWhiteSpace(dto.RutaCertificadoCaInterna))
        {
            throw new InvalidOperationException(
                $"Falta RutaCertificadoCaInterna en '{ruta}' para validar la cadena TLS contra la autoridad certificadora interna.");
        }

        var directorioBase = Path.GetDirectoryName(ruta) ?? AppContext.BaseDirectory;
        var rutaCa = Path.IsPathRooted(dto.RutaCertificadoCaInterna)
            ? dto.RutaCertificadoCaInterna
            : Path.GetFullPath(Path.Combine(directorioBase, dto.RutaCertificadoCaInterna));

        if (!File.Exists(rutaCa))
        {
            throw new InvalidOperationException(
                $"No se encontró el certificado de la autoridad certificadora interna configurado en RutaCertificadoCaInterna: '{rutaCa}'.");
        }

        var huella = dto.HuellaSpkiCaSha256?.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(huella) || huella.Length != 64 || !huella.All(Uri.IsHexDigit))
        {
            throw new InvalidOperationException(
                $"La configuración HuellaSpkiCaSha256 en '{ruta}' debe contener 64 caracteres hexadecimales SHA-256 de la clave pública de la autoridad certificadora.");
        }

        return new OpcionesCanalServicio
        {
            DireccionServidor = dto.DireccionServidor.Trim(),
            RutaCertificadoCaInterna = rutaCa,
            HuellaSpkiCaSha256 = huella,
            LimiteMensajeBytes = dto.LimiteMensajeBytes ?? 32 * 1024 * 1024,
            MaximoIntentosEscritura = dto.MaximoIntentosEscritura ?? 3,
        };
    }
}

/// <summary>Resultado de ejecutar un comando de escritura con tolerancia a fallos de red.</summary>
public enum EstadoComandoEscritura
{
    /// <summary>El comando se confirmó en el servidor (en el intento inicial, reintento o consulta posterior).</summary>
    Confirmado,

    /// <summary>El servidor devolvió un rechazo funcional que no debe reintentarse.</summary>
    RechazadoFuncional,

    /// <summary>El resultado sigue incierto; el escritorio queda en «verificación pendiente» sin habilitar nueva captura.</summary>
    VerificacionPendiente,

    /// <summary>Fallo técnico de transporte previo al envío; no habilita «verificación pendiente».</summary>
    ErrorTecnico,
}

/// <summary>Instantánea atómica del estado operativo visible de <see cref="CanalServicio"/>.</summary>
public readonly record struct EstadoCanalServicio(string? MensajeEstado, bool PuedeIniciarNuevaCaptura);

/// <summary>Detalle del resultado de un comando de escritura enviado por <see cref="CanalServicio"/>.</summary>
public sealed record ResultadoComandoEscritura<T>(
    EstadoComandoEscritura Estado,
    T? Valor,
    string? CodigoError,
    string? Mensaje,
    int IntentosRealizados);

/// <summary>
/// Canal gRPC único del cliente de escritorio con fijación de certificado (SPKI), límites &gt;= 32 MB,
/// encabezado <c>sicafin-sesion</c> y protocolo de reintento acotado ante resultado incierto.
/// </summary>
public sealed class CanalServicio : IDisposable
{
    /// <summary>Nombre del encabezado gRPC que porta el token opaco de sesión.</summary>
    public const string EncabezadoSesion = "sicafin-sesion";

    private readonly OpcionesCanalServicio _opciones;
    private readonly TimeProvider _reloj;
    private readonly Func<int, TimeSpan> _calculadorEspera;
    private readonly X509Certificate2? _certificadoCaInterna;
    private readonly GrpcChannel _canal;
    private readonly CallInvoker _invocador;
    private readonly Lock _bloqueoEstado = new();
    private bool _escrituraEnCurso;
    private Guid? _comandoEnCursoId;
    private bool _verificacionPendiente;
    private Guid? _comandoPendienteId;
    private string? _mensajeEstado;
    private string? _tokenSesion;
    private int _capturaPantalla;
    private int _liberado;

    /// <summary>Crea el canal gRPC con pinning SPKI y reintento acotado.</summary>
    public CanalServicio(
        OpcionesCanalServicio opciones,
        TimeProvider? reloj = null,
        Func<int, TimeSpan>? calculadorEspera = null)
        : this(opciones, reloj, calculadorEspera, manejadorHttp: null)
    {
    }

    internal CanalServicio(
        HttpMessageHandler manejadorHttp,
        OpcionesCanalServicio? opciones = null,
        TimeProvider? reloj = null,
        Func<int, TimeSpan>? calculadorEspera = null)
        : this(opciones ?? new OpcionesCanalServicio(), reloj, calculadorEspera, manejadorHttp ?? throw new ArgumentNullException(nameof(manejadorHttp)))
    {
    }

    private CanalServicio(
        OpcionesCanalServicio opciones,
        TimeProvider? reloj,
        Func<int, TimeSpan>? calculadorEspera,
        HttpMessageHandler? manejadorHttp)
    {
        ArgumentNullException.ThrowIfNull(opciones);
        _opciones = opciones;

        if (!Uri.TryCreate(_opciones.DireccionServidor, UriKind.Absolute, out var direccionUri)
            || direccionUri.Scheme != Uri.UriSchemeHttps)
        {
            throw new InvalidOperationException(
                "La dirección del servicio debe usar esquema https:// obligatorio.");
        }

        if (_opciones.LimiteMensajeBytes < 32 * 1024 * 1024)
        {
            throw new ArgumentOutOfRangeException(nameof(opciones), "El límite de mensaje gRPC debe ser de al menos 32 MB.");
        }

        if (_opciones.MaximoIntentosEscritura is < 1 or > 3)
        {
            throw new ArgumentOutOfRangeException(nameof(opciones), "El máximo de intentos debe estar entre 1 y 3.");
        }

        DireccionServidor = direccionUri.GetComponents(UriComponents.SchemeAndServer, UriFormat.UriEscaped);
        _reloj = reloj ?? TimeProvider.System;
        _calculadorEspera = calculadorEspera ?? CalcularEsperaConJitter;

        var manejador = manejadorHttp ?? CrearManejadorTls(_opciones, out _certificadoCaInterna);
        try
        {
            var opcionesCanal = new GrpcChannelOptions
            {
                MaxReceiveMessageSize = _opciones.LimiteMensajeBytes,
                MaxSendMessageSize = _opciones.LimiteMensajeBytes,
                HttpHandler = manejador,
                DisposeHttpClient = true,
            };

            _canal = GrpcChannel.ForAddress(direccionUri, opcionesCanal);
            _invocador = _canal.Intercept(new InterceptorSesionCliente(
                () => Volatile.Read(ref _tokenSesion),
                NotificarSesionExpiradaDesdeInterceptor));
        }
        catch
        {
            _certificadoCaInterna?.Dispose();
            if (manejadorHttp is null)
            {
                manejador.Dispose();
            }

            throw;
        }
    }

    /// <summary>Indica si existe un comando cuyo resultado tras un fallo transitorio aún se verifica.</summary>
    public bool VerificacionPendiente
    {
        get
        {
            lock (_bloqueoEstado)
            {
                return _verificacionPendiente;
            }
        }
    }

    /// <summary>Identificador del comando pendiente de verificación, o <c>null</c> si no hay ninguno.</summary>
    public Guid? ComandoPendienteId
    {
        get
        {
            lock (_bloqueoEstado)
            {
                return _comandoPendienteId;
            }
        }
    }

    /// <summary>Texto visible de estado para la barra inferior del escritorio.</summary>
    public string? MensajeEstado
    {
        get
        {
            lock (_bloqueoEstado)
            {
                return _mensajeEstado;
            }
        }
    }

    /// <summary>Indica si el operador puede iniciar una nueva captura (bloqueado durante verificación pendiente).</summary>
    public bool PuedeIniciarNuevaCaptura => !VerificacionPendiente;

    /// <summary>Obtiene de forma atómica el estado visible del canal bajo un único bloqueo.</summary>
    public EstadoCanalServicio ObtenerEstadoActual()
    {
        lock (_bloqueoEstado)
        {
            return new EstadoCanalServicio(_mensajeEstado, !_verificacionPendiente);
        }
    }

    /// <summary>Se dispara cuando cambia el estado de «verificación pendiente» o la disponibilidad de captura.</summary>
    public event Action? EstadoCambiado;

    /// <summary>
    /// Se dispara cuando el servidor rechaza cualquier llamada gRPC por sesión inválida o vencida
    /// (<c>E-SEG-SESION</c> / <c>E-SEG-SESION-VENCIDA</c>).
    /// </summary>
    public event Action<string>? SesionExpirada;

    /// <summary>Contexto operativo volátil de la sesión actual (turno, último socio/cuenta/liquidación).</summary>
    internal EstadoOperativoSesion Operativo { get; } = new();

    /// <summary>Establece o limpia el token opaco <c>sicafin-sesion</c> enviado en cada llamada gRPC.</summary>
    public void EstablecerSesion(string? token)
    {
        var limpio = string.IsNullOrWhiteSpace(token) ? null : token.Trim();
        var anterior = Interlocked.Exchange(ref _tokenSesion, limpio);
        if (!string.Equals(anterior, limpio, StringComparison.Ordinal))
        {
            Operativo.Limpiar();
        }
    }

    private void NotificarSesionExpiradaDesdeInterceptor(string codigoError)
    {
        if (Volatile.Read(ref _liberado) != 0)
        {
            return;
        }

        SesionExpirada?.Invoke(codigoError);
    }

    internal string DireccionServidor { get; }

    internal bool IntentarTomarCapturaPantalla() => Interlocked.CompareExchange(ref _capturaPantalla, 1, 0) == 0;

    internal void LiberarCapturaPantalla() => Volatile.Write(ref _capturaPantalla, 0);

    internal DateTime CalcularPlazoUtc(TimeSpan duracion) => _reloj.GetUtcNow().Add(duracion).UtcDateTime;

    // El rechazo de sesión confirma que el servicio respondió a este RPC de solo lectura.
    // La solicitud va por el canal TLS sin interceptor, token ni identificador de comando.
    internal async Task<EstadoConexionServidor> VerificarRespuestaServidorAsync(CancellationToken ct)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _liberado) != 0, this);
        var cliente = new ServicioComun.ServicioComunClient(_canal);
        try
        {
            using var llamada = cliente.ConsultarEstadoComandoAsync(
                new ConsultaEstadoComandoSolicitud(),
                deadline: CalcularPlazoUtc(TimeSpan.FromSeconds(5)),
                cancellationToken: ct);
            await llamada.ResponseAsync.ConfigureAwait(false);
            return EstadoConexionServidor.RespuestaInesperada;
        }
        catch (RpcException error)
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref _liberado) != 0, this);
            return error.StatusCode switch
            {
                StatusCode.Unauthenticated when error.Trailers.GetValue("codigo-error") == "E-SEG-SESION" => EstadoConexionServidor.Responde,
                StatusCode.Unimplemented or StatusCode.Unauthenticated => EstadoConexionServidor.RespuestaInesperada,
                StatusCode.ResourceExhausted => EstadoConexionServidor.LimiteSolicitudes,
                _ when ClasificarFalloPrevioAlEnvio(error)?.Codigo == "E-RED-CONEXION-SEGURA" => EstadoConexionServidor.ErrorTls,
                _ => EstadoConexionServidor.SinConfirmar,
            };
        }
    }

    /// <summary>Obtiene un cliente gRPC tipado de <c>SICAFIN.Contratos</c> conectado a este canal.</summary>
    public T Cliente<T>() where T : ClientBase<T>
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _liberado) != 0, this);
        return (T)Activator.CreateInstance(typeof(T), _invocador)!;
    }

    // Mantiene la identidad original de la captura sensible durante todos sus intentos.
    internal T ClienteConSesionFijada<T>() where T : ClientBase<T>
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _liberado) != 0, this);
        var token = Volatile.Read(ref _tokenSesion);
        var invocador = _canal.Intercept(new InterceptorSesionCliente(() => token, NotificarSesionExpiradaDesdeInterceptor));
        return (T)Activator.CreateInstance(typeof(T), invocador)!;
    }

    /// <summary>
    /// Ejecuta un comando de escritura con <paramref name="comandoId"/> fijo, reintentando como
    /// máximo 3 veces únicamente ante errores transitorios de transporte (<c>Unavailable</c>,
    /// <c>DeadlineExceeded</c>). Si persiste la incertidumbre, activa «verificación pendiente»,
    /// consulta el resultado original y bloquea nuevas capturas hasta conocerlo (CA-13).
    /// </summary>
    public async Task<ResultadoComandoEscritura<T>> EjecutarComandoEscritura<T>(
        Guid comandoId,
        Func<Guid, CancellationToken, Task<T>> enviar,
        Func<Guid, CancellationToken, Task<T?>> consultarResultadoOriginal,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(enviar);
        ArgumentNullException.ThrowIfNull(consultarResultadoOriginal);
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _liberado) != 0, this);

        lock (_bloqueoEstado)
        {
            if (_verificacionPendiente)
            {
                throw new InvalidOperationException(
                    "Existe una operación en verificación pendiente; no se habilita una nueva captura hasta conocer su resultado.");
            }

            if (_escrituraEnCurso)
            {
                throw new InvalidOperationException(
                    "Ya existe una operación de escritura en curso; espere su confirmación antes de iniciar otra.");
            }

            _escrituraEnCurso = true;
            _comandoEnCursoId = comandoId;
        }

        try
        {
            return await EjecutarComandoEscrituraInternoAsync(comandoId, enviar, consultarResultadoOriginal, ct)
                .ConfigureAwait(false);
        }
        finally
        {
            lock (_bloqueoEstado)
            {
                if (_comandoEnCursoId == comandoId)
                {
                    _escrituraEnCurso = false;
                    _comandoEnCursoId = null;
                }
            }
        }
    }

    private async Task<ResultadoComandoEscritura<T>> EjecutarComandoEscrituraInternoAsync<T>(
        Guid comandoId,
        Func<Guid, CancellationToken, Task<T>> enviar,
        Func<Guid, CancellationToken, Task<T?>> consultarResultadoOriginal,
        CancellationToken ct)
    {
        // Se utiliza bucle explícito para garantizar transición a «verificación pendiente»,
        // consulta del comprobante original y bloqueo de nuevas capturas incluso ante falla tardía.
        var intentos = 0;
        var algunIntentoPudoLlegar = false;
        (string Codigo, string Mensaje)? falloPrevioAlEnvio = null;
        for (var intento = 1; intento <= _opciones.MaximoIntentosEscritura; intento++)
        {
            intentos = intento;
            try
            {
                var respuesta = await enviar(comandoId, ct).ConfigureAwait(false);
                return new ResultadoComandoEscritura<T>(EstadoComandoEscritura.Confirmado, respuesta, null, null, intentos);
            }
            catch (Exception ex) when (ex is RpcException || EsExcepcionDeRed(ex))
            {
                falloPrevioAlEnvio = ClasificarFalloPrevioAlEnvio(ex);
                algunIntentoPudoLlegar |= falloPrevioAlEnvio is null;

                if (ex is RpcException rpc
                    && EsErrorTransitorio(rpc.StatusCode)
                    && falloPrevioAlEnvio?.Codigo != "E-RED-CONEXION-SEGURA")
                {
                    if (intento == _opciones.MaximoIntentosEscritura)
                    {
                        break;
                    }

                    var espera = _calculadorEspera(intento);
                    if (espera > TimeSpan.Zero)
                    {
                        try
                        {
                            await Task.Delay(espera, _reloj, ct).ConfigureAwait(false);
                        }
                        catch (OperationCanceledException) when (algunIntentoPudoLlegar && ct.IsCancellationRequested)
                        {
                            break;
                        }
                    }

                    continue;
                }

                // Solo es rechazo funcional si el servidor devolvió el trailer estable 'codigo-error' (CA-13).
                if (falloPrevioAlEnvio is null
                    && ex is RpcException rechazo
                    && !EsResultadoInciertoSinReintento(rechazo.StatusCode)
                    && rechazo.Trailers.GetValue("codigo-error") is { } codigo
                    && !string.IsNullOrWhiteSpace(codigo))
                {
                    return new ResultadoComandoEscritura<T>(
                        EstadoComandoEscritura.RechazadoFuncional,
                        default,
                        codigo,
                        rechazo.Status.Detail,
                        intentos);
                }

                break;
            }
        }

        if (!algunIntentoPudoLlegar && falloPrevioAlEnvio is { } fallo)
        {
            return new ResultadoComandoEscritura<T>(
                EstadoComandoEscritura.ErrorTecnico,
                default,
                fallo.Codigo,
                fallo.Mensaje,
                intentos);
        }

        ActivarVerificacionPendiente(comandoId);
        if (ct.IsCancellationRequested)
        {
            return new ResultadoComandoEscritura<T>(
                EstadoComandoEscritura.VerificacionPendiente,
                default,
                "E-RED-VERIFICACION-PENDIENTE",
                "Verificación pendiente",
                intentos);
        }

        return await ConsultarYResolverPendiente(comandoId, consultarResultadoOriginal, intentos, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Consulta nuevamente el estado del comando pendiente y rehabilita la captura solo cuando el
    /// servidor responde de forma concluyente.
    /// </summary>
    public async Task<ResultadoComandoEscritura<T>> VerificarComandoPendiente<T>(
        Func<Guid, CancellationToken, Task<T?>> consultarResultadoOriginal,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(consultarResultadoOriginal);
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _liberado) != 0, this);
        Guid comandoId;
        lock (_bloqueoEstado)
        {
            if (!_verificacionPendiente || _comandoPendienteId is not { } pendienteId)
            {
                throw new InvalidOperationException("No existe ningún comando pendiente de verificación.");
            }

            comandoId = pendienteId;
        }

        return await ConsultarYResolverPendiente(comandoId, consultarResultadoOriginal, intentosRealizados: 0, ct).ConfigureAwait(false);
    }

    /// <summary>Calcula la huella SHA-256 en hexadecimal minúsculo de la clave pública SPKI de un certificado.</summary>
    public static string CalcularHuellaSpki(X509Certificate2 certificado)
    {
        ArgumentNullException.ThrowIfNull(certificado);
        var spki = certificado.PublicKey.ExportSubjectPublicKeyInfo();
        return Convert.ToHexStringLower(SHA256.HashData(spki));
    }

    /// <summary>
    /// Valida el certificado del servidor exigiendo cero errores de cadena/SAN en TLS y pinning
    /// SPKI contra el certificado presentado o su cadena validada hacia la CA interna privada
    /// (ADR-032).
    /// </summary>
    public static bool ValidarPinningSpki(
        X509Certificate2? certificado,
        X509Chain? cadena,
        SslPolicyErrors erroresSsl,
        string huellaEsperada)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(huellaEsperada);
        if (erroresSsl != SslPolicyErrors.None || certificado is null)
        {
            return false;
        }

        var esperada = huellaEsperada.Trim().ToLowerInvariant();
        if (string.Equals(CalcularHuellaSpki(certificado), esperada, StringComparison.Ordinal))
        {
            return true;
        }

        if (cadena is null)
        {
            return false;
        }

        foreach (var elemento in cadena.ChainElements)
        {
            if (string.Equals(CalcularHuellaSpki(elemento.Certificate), esperada, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _liberado, 1) != 0)
        {
            return;
        }

        Interlocked.Exchange(ref _tokenSesion, null);
        Operativo.Limpiar();
        _canal.Dispose();
        _certificadoCaInterna?.Dispose();
    }

    private async Task<ResultadoComandoEscritura<T>> ConsultarYResolverPendiente<T>(
        Guid comandoId,
        Func<Guid, CancellationToken, Task<T?>> consultarResultadoOriginal,
        int intentosRealizados,
        CancellationToken ct)
    {
        try
        {
            var consultado = await consultarResultadoOriginal(comandoId, ct).ConfigureAwait(false);
            if (consultado is not null)
            {
                LimpiarVerificacionPendiente(comandoId);
                return new ResultadoComandoEscritura<T>(
                    EstadoComandoEscritura.Confirmado,
                    consultado,
                    null,
                    "Operación confirmada tras verificar su estado en el servidor.",
                    intentosRealizados);
            }
        }
        catch (RpcException ex) when (!string.IsNullOrWhiteSpace(ex.Trailers.GetValue("codigo-error")))
        {
            // Devuelve el rechazo funcional o de sesión en VerificacionPendiente sin propagar excepción.
            return new ResultadoComandoEscritura<T>(
                EstadoComandoEscritura.VerificacionPendiente,
                default,
                ex.Trailers.GetValue("codigo-error")!,
                ex.Status.Detail,
                intentosRealizados);
        }
        catch (RpcException)
        {
            // Sigue en verificación pendiente ante falla transitoria o de transporte.
        }
        catch (Exception ex) when (EsExcepcionDeRed(ex))
        {
            // Sigue en verificación pendiente ante falla de transporte sin confirmación concluyente.
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Sigue en verificación pendiente hasta consultar el estado real.
        }

        return new ResultadoComandoEscritura<T>(
            EstadoComandoEscritura.VerificacionPendiente,
            default,
            "E-RED-VERIFICACION-PENDIENTE",
            "Verificación pendiente",
            intentosRealizados);
    }

    private void ActivarVerificacionPendiente(Guid comandoId)
    {
        lock (_bloqueoEstado)
        {
            if (_comandoEnCursoId == comandoId)
            {
                _escrituraEnCurso = false;
                _comandoEnCursoId = null;
            }

            _verificacionPendiente = true;
            _comandoPendienteId = comandoId;
            _mensajeEstado = "Verificación pendiente";
        }

        NotificarEstadoCambiado();
    }

    private void LimpiarVerificacionPendiente(Guid comandoId)
    {
        var limpiado = false;
        lock (_bloqueoEstado)
        {
            if (_verificacionPendiente && _comandoPendienteId == comandoId)
            {
                _verificacionPendiente = false;
                _comandoPendienteId = null;
                _mensajeEstado = null;
                limpiado = true;
            }
        }

        if (limpiado)
        {
            NotificarEstadoCambiado();
        }
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types",
        Justification = "Aísla excepciones arbitrarias de suscriptores de EstadoCambiado para no interrumpir la verificación del comando.")]
    private void NotificarEstadoCambiado()
    {
        var manejadores = EstadoCambiado;
        if (manejadores is null)
        {
            return;
        }

        foreach (var delegado in manejadores.GetInvocationList())
        {
            try
            {
                ((Action)delegado)();
            }
            catch (Exception error)
            {
                Trace.TraceError("Error al notificar suscriptor de CanalServicio.EstadoCambiado: {0}", error);
            }
        }
    }

    private TimeSpan CalcularEsperaConJitter(int intento)
    {
        var factor = 1 << (intento - 1);
        var baseMs = _opciones.RetrasoBaseReintento.TotalMilliseconds * factor;
        var jitterMs = RandomNumberGenerator.GetInt32(0, Math.Max(1, (int)(baseMs * 0.25) + 1));
        return TimeSpan.FromMilliseconds(baseMs + jitterMs);
    }

    private static bool EsErrorTransitorio(StatusCode estado) =>
        estado is StatusCode.Unavailable or StatusCode.DeadlineExceeded;

    private static bool EsResultadoInciertoSinReintento(StatusCode estado) =>
        estado is StatusCode.Cancelled or StatusCode.Unknown;

    private static bool EsExcepcionDeRed(Exception ex) =>
        ex is HttpRequestException or IOException or SocketException;

    private static (string Codigo, string Mensaje)? ClasificarFalloPrevioAlEnvio(Exception? excepcion)
    {
        if (excepcion is RpcException rpc)
        {
            return BuscarFalloHttp(rpc.Status.DebugException) ?? BuscarFalloHttp(rpc.InnerException);
        }

        return BuscarFalloHttp(excepcion);
    }

    private static (string Codigo, string Mensaje)? BuscarFalloHttp(Exception? raiz)
    {
        for (var actual = raiz; actual is not null; actual = actual.InnerException)
        {
            if (actual is HttpRequestException http)
            {
                if (http.HttpRequestError == HttpRequestError.SecureConnectionError)
                {
                    return ("E-RED-CONEXION-SEGURA", "No se pudo establecer una conexión TLS segura con el servidor.");
                }

                if (http.HttpRequestError is HttpRequestError.ConnectionError or HttpRequestError.NameResolutionError)
                {
                    return ("E-RED-SIN-CONEXION", "No se pudo establecer comunicación con el servidor.");
                }
            }
        }

        return null;
    }

    private static SocketsHttpHandler CrearManejadorTls(OpcionesCanalServicio opciones, out X509Certificate2 copiaCa)
    {
        if (string.IsNullOrWhiteSpace(opciones.HuellaSpkiCaSha256))
        {
            throw new InvalidOperationException(
                "Debe configurar OpcionesCanalServicio.HuellaSpkiCaSha256 para habilitar el pinning TLS obligatorio (ADR-032).");
        }

        if (opciones.CertificadoCaInterna is not null)
        {
            copiaCa = X509CertificateLoader.LoadCertificate(opciones.CertificadoCaInterna.RawData);
        }
        else if (!string.IsNullOrWhiteSpace(opciones.RutaCertificadoCaInterna))
        {
            copiaCa = X509CertificateLoader.LoadCertificateFromFile(opciones.RutaCertificadoCaInterna);
        }
        else
        {
            throw new InvalidOperationException(
                "Debe configurar CertificadoCaInterna o RutaCertificadoCaInterna para validar la cadena TLS contra la CA interna privada (ADR-032).");
        }

        var huellaEsperada = opciones.HuellaSpkiCaSha256;
        var politicaCadena = new X509ChainPolicy
        {
            TrustMode = X509ChainTrustMode.CustomRootTrust,
            RevocationMode = X509RevocationMode.NoCheck,
            VerificationFlags = X509VerificationFlags.NoFlag,
        };
        politicaCadena.CustomTrustStore.Add(copiaCa);

        return new SocketsHttpHandler
        {
            EnableMultipleHttp2Connections = true,
            SslOptions = new SslClientAuthenticationOptions
            {
                CertificateChainPolicy = politicaCadena,
                RemoteCertificateValidationCallback = (_, cert, chain, erroresSsl) =>
                {
                    if (cert is null)
                    {
                        return false;
                    }

                    if (cert is X509Certificate2 cert2)
                    {
                        return ValidarPinningSpki(cert2, chain, erroresSsl, huellaEsperada);
                    }

                    using var copiaCert = X509CertificateLoader.LoadCertificate(cert.GetRawCertData());
                    return ValidarPinningSpki(copiaCert, chain, erroresSsl, huellaEsperada);
                },
            },
        };
    }

    private sealed class InterceptorSesionCliente(
        Func<string?> obtenerToken,
        Action<string> notificarSesionExpirada) : Interceptor
    {
        public override TResponse BlockingUnaryCall<TRequest, TResponse>(
            TRequest request,
            ClientInterceptorContext<TRequest, TResponse> context,
            BlockingUnaryCallContinuation<TRequest, TResponse> continuation)
        {
            try
            {
                return continuation(request, ConEncabezadoSesion(context));
            }
            catch (RpcException ex)
            {
                NotificarSiSesionInvalida(ex);
                throw;
            }
        }

        public override AsyncUnaryCall<TResponse> AsyncUnaryCall<TRequest, TResponse>(
            TRequest request,
            ClientInterceptorContext<TRequest, TResponse> context,
            AsyncUnaryCallContinuation<TRequest, TResponse> continuation)
        {
            var llamada = continuation(request, ConEncabezadoSesion(context));
            return new AsyncUnaryCall<TResponse>(
                ObservarRespuestaAsync(llamada.ResponseAsync),
                llamada.ResponseHeadersAsync,
                llamada.GetStatus,
                llamada.GetTrailers,
                llamada.Dispose);
        }

        public override AsyncServerStreamingCall<TResponse> AsyncServerStreamingCall<TRequest, TResponse>(
            TRequest request,
            ClientInterceptorContext<TRequest, TResponse> context,
            AsyncServerStreamingCallContinuation<TRequest, TResponse> continuation)
        {
            var llamada = continuation(request, ConEncabezadoSesion(context));
            return new AsyncServerStreamingCall<TResponse>(
                new FlujoLecturaObservado<TResponse>(llamada.ResponseStream, NotificarSiSesionInvalida),
                llamada.ResponseHeadersAsync,
                llamada.GetStatus,
                llamada.GetTrailers,
                llamada.Dispose);
        }

        public override AsyncClientStreamingCall<TRequest, TResponse> AsyncClientStreamingCall<TRequest, TResponse>(
            ClientInterceptorContext<TRequest, TResponse> context,
            AsyncClientStreamingCallContinuation<TRequest, TResponse> continuation)
        {
            var llamada = continuation(ConEncabezadoSesion(context));
            return new AsyncClientStreamingCall<TRequest, TResponse>(
                llamada.RequestStream,
                ObservarRespuestaAsync(llamada.ResponseAsync),
                llamada.ResponseHeadersAsync,
                llamada.GetStatus,
                llamada.GetTrailers,
                llamada.Dispose);
        }

        public override AsyncDuplexStreamingCall<TRequest, TResponse> AsyncDuplexStreamingCall<TRequest, TResponse>(
            ClientInterceptorContext<TRequest, TResponse> context,
            AsyncDuplexStreamingCallContinuation<TRequest, TResponse> continuation)
        {
            var llamada = continuation(ConEncabezadoSesion(context));
            return new AsyncDuplexStreamingCall<TRequest, TResponse>(
                llamada.RequestStream,
                new FlujoLecturaObservado<TResponse>(llamada.ResponseStream, NotificarSiSesionInvalida),
                llamada.ResponseHeadersAsync,
                llamada.GetStatus,
                llamada.GetTrailers,
                llamada.Dispose);
        }

        private async Task<TResponse> ObservarRespuestaAsync<TResponse>(Task<TResponse> tareaRespuesta)
        {
            try
            {
                return await tareaRespuesta.ConfigureAwait(false);
            }
            catch (RpcException ex)
            {
                NotificarSiSesionInvalida(ex);
                throw;
            }
        }

        private void NotificarSiSesionInvalida(RpcException ex)
        {
            var codigo = ex.Trailers.GetValue("codigo-error");
            if (string.Equals(codigo, "E-SEG-SESION", StringComparison.Ordinal)
                || string.Equals(codigo, "E-SEG-SESION-VENCIDA", StringComparison.Ordinal))
            {
                notificarSesionExpirada(codigo!);
            }
            else if (ex.StatusCode == StatusCode.Unauthenticated)
            {
                notificarSesionExpirada("E-SEG-SESION");
            }
        }

        private ClientInterceptorContext<TRequest, TResponse> ConEncabezadoSesion<TRequest, TResponse>(
            ClientInterceptorContext<TRequest, TResponse> context)
            where TRequest : class
            where TResponse : class
        {
            var token = obtenerToken();
            if (string.IsNullOrWhiteSpace(token))
            {
                return context;
            }

            var encabezados = new Metadata();
            if (context.Options.Headers is { } existentes)
            {
                foreach (var entrada in existentes)
                {
                    encabezados.Add(entrada);
                }
            }

            if (!encabezados.Any(e => string.Equals(e.Key, EncabezadoSesion, StringComparison.OrdinalIgnoreCase)))
            {
                encabezados.Add(EncabezadoSesion, token);
            }

            return new ClientInterceptorContext<TRequest, TResponse>(
                context.Method,
                context.Host,
                context.Options.WithHeaders(encabezados));
        }

        private sealed class FlujoLecturaObservado<TResponse>(
            IAsyncStreamReader<TResponse> interno,
            Action<RpcException> alFallarRpc) : IAsyncStreamReader<TResponse>
        {
            public TResponse Current => interno.Current;

            public async Task<bool> MoveNext(CancellationToken cancellationToken)
            {
                try
                {
                    return await interno.MoveNext(cancellationToken).ConfigureAwait(false);
                }
                catch (RpcException ex)
                {
                    alFallarRpc(ex);
                    throw;
                }
            }
        }
    }
}
