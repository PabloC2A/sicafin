using System.Collections.Frozen;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Net.Http;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Grpc.Core;
using Grpc.Core.Interceptors;
using Grpc.Net.Client;
using SICAFIN.Contratos.Aportaciones;
using SICAFIN.Contratos.Aprobaciones;
using SICAFIN.Contratos.AuditoriaInterna;
using SICAFIN.Contratos.CajaOperativa;
using SICAFIN.Contratos.Cobranza;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Contabilidad;
using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Contratos.Credito;
using SICAFIN.Contratos.Gobierno;
using SICAFIN.Contratos.OperacionTecnica;
using SICAFIN.Contratos.PrevencionLavado;
using SICAFIN.Contratos.ProcesosProgramados;
using SICAFIN.Contratos.Regulacion;
using SICAFIN.Contratos.Reportes;
using SICAFIN.Contratos.RiesgoCrediticio;
using SICAFIN.Contratos.Socios;
using SICAFIN.Contratos.Tesoreria;

namespace SICAFIN.Escritorio.Servicios;

/// <summary>
/// Canal gRPC único del cliente de escritorio con fijación de certificado (SPKI), límites &gt;= 32 MB,
/// encabezado <c>sicafin-sesion</c> y protocolo de reintento acotado ante resultado incierto.
///</summary>
public sealed class CanalServicio : IDisposable
{
    /// <summary>Nombre del encabezado gRPC que porta el token opaco de sesión.</summary>
    public const string EncabezadoSesion = "sicafin-sesion";

    private static readonly FrozenDictionary<Type, Func<CallInvoker, object>> FabricasClientes =
        new Dictionary<Type, Func<CallInvoker, object>>
        {
            [typeof(ServicioSocios.ServicioSociosClient)] = static invocador => new ServicioSocios.ServicioSociosClient(invocador),
            [typeof(ServicioNormasYParametros.ServicioNormasYParametrosClient)] = static invocador => new ServicioNormasYParametros.ServicioNormasYParametrosClient(invocador),
            [typeof(ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient)] = static invocador => new ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient(invocador),
            [typeof(ServicioGobierno.ServicioGobiernoClient)] = static invocador => new ServicioGobierno.ServicioGobiernoClient(invocador),
            [typeof(ServicioVentanilla.ServicioVentanillaClient)] = static invocador => new ServicioVentanilla.ServicioVentanillaClient(invocador),
            [typeof(ServicioContabilidadYCierre.ServicioContabilidadYCierreClient)] = static invocador => new ServicioContabilidadYCierre.ServicioContabilidadYCierreClient(invocador),
            [typeof(ServicioComun.ServicioComunClient)] = static invocador => new ServicioComun.ServicioComunClient(invocador),
            [typeof(ServicioCredito.ServicioCreditoClient)] = static invocador => new ServicioCredito.ServicioCreditoClient(invocador),
            [typeof(ServicioCobranzaYGarantias.ServicioCobranzaYGarantiasClient)] = static invocador => new ServicioCobranzaYGarantias.ServicioCobranzaYGarantiasClient(invocador),
            [typeof(ServicioTesoreriaEInversiones.ServicioTesoreriaEInversionesClient)] = static invocador => new ServicioTesoreriaEInversiones.ServicioTesoreriaEInversionesClient(invocador),
            [typeof(ServicioReportes.ServicioReportesClient)] = static invocador => new ServicioReportes.ServicioReportesClient(invocador),
            [typeof(ServicioReportesEIndicadores.ServicioReportesEIndicadoresClient)] = static invocador => new ServicioReportesEIndicadores.ServicioReportesEIndicadoresClient(invocador),
            [typeof(ServicioTableroIndicadores.ServicioTableroIndicadoresClient)] = static invocador => new ServicioTableroIndicadores.ServicioTableroIndicadoresClient(invocador),
            [typeof(ServicioAuditoriaInterna.ServicioAuditoriaInternaClient)] = static invocador => new ServicioAuditoriaInterna.ServicioAuditoriaInternaClient(invocador),
            [typeof(ServicioSupervisionDeCaja.ServicioSupervisionDeCajaClient)] = static invocador => new ServicioSupervisionDeCaja.ServicioSupervisionDeCajaClient(invocador),
            [typeof(AportacionesYFondosServicio.AportacionesYFondosServicioClient)] = static invocador => new AportacionesYFondosServicio.AportacionesYFondosServicioClient(invocador),
            [typeof(ServicioRiesgoYProvisiones.ServicioRiesgoYProvisionesClient)] = static invocador => new ServicioRiesgoYProvisiones.ServicioRiesgoYProvisionesClient(invocador),
            [typeof(ServicioPrevencionDeLavado.ServicioPrevencionDeLavadoClient)] = static invocador => new ServicioPrevencionDeLavado.ServicioPrevencionDeLavadoClient(invocador),
            [typeof(ServicioProcesosProgramados.ServicioProcesosProgramadosClient)] = static invocador => new ServicioProcesosProgramados.ServicioProcesosProgramadosClient(invocador),
            [typeof(ServicioOperacionTecnica.ServicioOperacionTecnicaClient)] = static invocador => new ServicioOperacionTecnica.ServicioOperacionTecnicaClient(invocador),
        }.ToFrozenDictionary();

    private readonly OpcionesCanalServicio _opciones;
    private readonly TimeProvider _reloj;
    private readonly Func<int, TimeSpan> _calculadorEspera;
    private readonly IDespachadorUi _despachadorUi;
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
    private int _sesionBloqueada;
    private long _revisionConexion;
    private int _capturaPantalla;
    private int _liberado;

    /// <summary>Crea el canal gRPC con pinning SPKI y reintento acotado.</summary>
    public CanalServicio(
        OpcionesCanalServicio opciones,
        TimeProvider? reloj = null,
        Func<int, TimeSpan>? calculadorEspera = null)
        : this(opciones, reloj, calculadorEspera, manejadorHttp: null, despachadorUi: null)
    {
    }

    internal CanalServicio(
        HttpMessageHandler manejadorHttp,
        OpcionesCanalServicio? opciones = null,
        TimeProvider? reloj = null,
        Func<int, TimeSpan>? calculadorEspera = null,
        IDespachadorUi? despachadorUi = null)
        : this(
            opciones ?? new OpcionesCanalServicio(),
            reloj,
            calculadorEspera,
            manejadorHttp ?? throw new ArgumentNullException(nameof(manejadorHttp)),
            despachadorUi)
    {
    }

    private CanalServicio(
        OpcionesCanalServicio opciones,
        TimeProvider? reloj,
        Func<int, TimeSpan>? calculadorEspera,
        HttpMessageHandler? manejadorHttp,
        IDespachadorUi? despachadorUi)
    {
        ArgumentNullException.ThrowIfNull(opciones);
        _opciones = opciones;
        _despachadorUi = despachadorUi ?? DespachadorAvalonia.Instancia;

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
                NotificarSesionExpiradaDesdeInterceptor, NotificarDesconexionDesdeInterceptor, () => Volatile.Read(ref _revisionConexion)));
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

    internal bool HayComandoEscrituraSinResolver
    {
        get
        {
            lock (_bloqueoEstado)
            {
                return _comandoEnCursoId.HasValue || _verificacionPendiente;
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
    ///</summary>
    public event Action<string>? SesionExpirada;

    /// <summary>Contexto operativo volátil de la sesión actual (turno, último socio/cuenta/liquidación).</summary>
    internal EstadoOperativoSesion Operativo { get; } = new();

    /// <summary>Establece o limpia el token opaco <c>sicafin-sesion</c> enviado en cada llamada gRPC.</summary>
    public void EstablecerSesion(string? token)
    {
        var limpio = string.IsNullOrWhiteSpace(token) ? null : token.Trim();
        var anterior = Interlocked.Exchange(ref _tokenSesion, limpio);
        Volatile.Write(ref _sesionBloqueada, 0);
        if (!string.Equals(anterior, limpio, StringComparison.Ordinal))
        {
            Interlocked.Increment(ref _revisionConexion);
            Operativo.Limpiar();
        }
    }

    /// <summary>Marca o desmarca la sesión actual como bloqueada localmente para impedir RPCs operativos.</summary>
    public void EstablecerBloqueoSesion(bool bloqueada) =>
        Volatile.Write(ref _sesionBloqueada, bloqueada ? 1 : 0);

    /// <summary>Indica si la sesión actual está bloqueada localmente por inactividad.</summary>
    internal bool SesionBloqueada => Volatile.Read(ref _sesionBloqueada) != 0;

    /// <summary>Reemplaza el token tras el desbloqueo sin limpiar el contexto operativo de la misma sesión.</summary>
    public void ActualizarTokenSesion(string? nuevoToken)
    {
        if (!string.IsNullOrWhiteSpace(nuevoToken))
        {
            Volatile.Write(ref _tokenSesion, nuevoToken.Trim());
        }
    }

    internal event Action<long, Func<bool>>? ConexionPerdida;

    private void NotificarDesconexionDesdeInterceptor(string sesionDeLaLlamada, long revision)
    {
        bool SigueVigente() => Volatile.Read(ref _liberado) == 0
            && revision == Volatile.Read(ref _revisionConexion)
            && string.Equals(sesionDeLaLlamada, Volatile.Read(ref _tokenSesion), StringComparison.Ordinal);

        if (SigueVigente())
        {
            ConexionPerdida?.Invoke(revision, SigueVigente);
        }
    }

    internal static bool EsFalloDeConexion(RpcException error) =>
        (error.StatusCode == StatusCode.Unavailable
            || (error.StatusCode == StatusCode.Internal && error.Status.DebugException is HttpRequestException or IOException or SocketException))
        && ClasificarFalloPrevioAlEnvio(error)?.Codigo != "E-RED-CONEXION-SEGURA";

    private void NotificarSesionExpiradaDesdeInterceptor(string codigoError, string? sesionDeLaLlamada)
    {
        if (Volatile.Read(ref _liberado) != 0
            || string.IsNullOrEmpty(sesionDeLaLlamada)
            || !string.Equals(sesionDeLaLlamada, Volatile.Read(ref _tokenSesion), StringComparison.Ordinal))
        {
            return;
        }

        SesionExpirada?.Invoke(codigoError);
    }

    internal string DireccionServidor { get; }

    internal IDespachadorUi DespachadorUi => _despachadorUi;

    internal TimeProvider Reloj => _reloj;

    internal bool IntentarTomarCapturaPantalla() => Interlocked.CompareExchange(ref _capturaPantalla, 1, 0) == 0;

    internal void LiberarCapturaPantalla() => Volatile.Write(ref _capturaPantalla, 0);

    // gRPC compara el plazo con el reloj UTC del sistema; los reintentos y el negocio usan el reloj inyectado.
    // Una duración no positiva permite probar un plazo vencido sin alterar ninguno de los relojes.
    [SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "Conserva el contrato de instancia del canal; el plazo de transporte usa el reloj UTC del sistema.")]
    internal DateTime CalcularPlazoUtc(TimeSpan duracion) =>
        TimeProvider.System.GetUtcNow().Add(duracion).UtcDateTime;

    internal async Task<EstadoConexionServidor> VerificarRespuestaServidorAsync(CancellationToken ct) =>
        (await SondearConexionServidorAsync(ct).ConfigureAwait(false)).Estado;

    internal bool EsRevisionConexionActual(long revision) =>
        Volatile.Read(ref _liberado) == 0 && revision == Volatile.Read(ref _revisionConexion);

    // El rechazo de sesión confirma que el servicio respondió a este RPC de solo lectura.
    // La solicitud va por el canal TLS sin interceptor, token ni identificador de comando.
    internal async Task<(EstadoConexionServidor Estado, long? RevisionConfirmada)> SondearConexionServidorAsync(CancellationToken ct)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _liberado) != 0, this);
        var revisionSonda = Volatile.Read(ref _revisionConexion);
        var cliente = new ServicioComun.ServicioComunClient(_canal);
        try
        {
            using var llamada = cliente.ConsultarEstadoComandoAsync(
                new ConsultaEstadoComandoSolicitud(),
                deadline: CalcularPlazoUtc(TimeSpan.FromSeconds(5)),
                cancellationToken: ct);
            await llamada.ResponseAsync.ConfigureAwait(false);
            return (EstadoConexionServidor.RespuestaInesperada, null);
        }
        catch (RpcException error)
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref _liberado) != 0, this);
            ct.ThrowIfCancellationRequested();
            var estado = error.StatusCode switch
            {
                StatusCode.Unauthenticated when error.Trailers.GetValue("codigo-error") == "E-SEG-SESION" => EstadoConexionServidor.Responde,
                StatusCode.Unimplemented or StatusCode.Unauthenticated => EstadoConexionServidor.RespuestaInesperada,
                StatusCode.ResourceExhausted => EstadoConexionServidor.LimiteSolicitudes,
                _ when ClasificarFalloPrevioAlEnvio(error)?.Codigo == "E-RED-CONEXION-SEGURA" => EstadoConexionServidor.ErrorTls,
                _ => EstadoConexionServidor.SinConfirmar,
            };
            var siguienteRevision = revisionSonda + 1;
            var confirmaRevision = estado == EstadoConexionServidor.Responde &&
                Interlocked.CompareExchange(ref _revisionConexion, siguienteRevision, revisionSonda) == revisionSonda;
            return (estado, confirmaRevision ? siguienteRevision : null);
        }
    }

    /// <summary>Obtiene un cliente gRPC tipado de <c>SICAFIN.Contratos</c> conectado a este canal.</summary>
    public T Cliente<T>() where T : ClientBase<T>
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _liberado) != 0, this);
        if (Volatile.Read(ref _sesionBloqueada) != 0)
        {
            throw new InvalidOperationException("La sesión está bloqueada por inactividad.");
        }

        return CrearClienteTipado<T>(_invocador);
    }

    /// <summary>Crea un cliente gRPC con una fábrica explícita sobre el invocador del canal, para clientes de prueba.</summary>
    internal T ClienteConFabrica<T>(Func<CallInvoker, T> fabrica) where T : ClientBase<T>
    {
        ArgumentNullException.ThrowIfNull(fabrica);
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _liberado) != 0, this);
        return fabrica(_invocador);
    }

    // Mantiene la identidad original de la captura sensible durante todos sus intentos.
    internal T ClienteConSesionFijada<T>() where T : ClientBase<T> =>
        ClienteConSesionFijada<T>(notificarSesionExpirada: true, permitirEnBloqueo: false);

    // El desbloqueo, bloqueo y cierre de sesión bloqueada comprueban su generación antes de aplicar errores.
    internal T ClienteParaDesbloqueo<T>() where T : ClientBase<T> =>
        ClienteConSesionFijada<T>(notificarSesionExpirada: false, permitirEnBloqueo: true);

    private T ClienteConSesionFijada<T>(bool notificarSesionExpirada, bool permitirEnBloqueo) where T : ClientBase<T>
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _liberado) != 0, this);
        if (!permitirEnBloqueo && Volatile.Read(ref _sesionBloqueada) != 0)
        {
            throw new InvalidOperationException("La sesión está bloqueada por inactividad.");
        }

        var token = Volatile.Read(ref _tokenSesion);
        Action<string, string?> notificar = notificarSesionExpirada ? NotificarSesionExpiradaDesdeInterceptor : static (_, _) => { };
        var invocador = _canal.Intercept(new InterceptorSesionCliente(() => token, notificar, NotificarDesconexionDesdeInterceptor, () => Volatile.Read(ref _revisionConexion)));
        return CrearClienteTipado<T>(invocador);
    }

    private static T CrearClienteTipado<T>(CallInvoker invocador) where T : ClientBase<T>
    {
        if (!FabricasClientes.TryGetValue(typeof(T), out var fabrica))
        {
            throw new InvalidOperationException($"El cliente gRPC '{typeof(T).Name}' no está registrado en la fábrica explícita del canal.");
        }

        return (T)fabrica(invocador);
    }

    /// <summary>
    /// Ejecuta un comando de escritura con <paramref name="comandoId"/> fijo, reintentando como
    /// máximo 3 veces únicamente ante errores transitorios de transporte (<c>Unavailable</c>,
    /// <c>DeadlineExceeded</c>). Si persiste la incertidumbre, activa «verificación pendiente»,
    /// consulta el resultado original y bloquea nuevas capturas hasta conocerlo.
    ///</summary>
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

                // Solo es rechazo funcional si el servidor devolvió el trailer estable 'codigo-error'.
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
    ///</summary>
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
    ///.
    ///</summary>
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
                Trace.TraceError("Error al notificar suscriptor de CanalServicio.EstadoCambiado: {0}", error.GetType().Name);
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
                "Debe configurar OpcionesCanalServicio.HuellaSpkiCaSha256 para habilitar el pinning TLS obligatorio.");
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
                "Debe configurar CertificadoCaInterna o RutaCertificadoCaInterna para validar la cadena TLS contra la autoridad certificadora interna.");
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
}
