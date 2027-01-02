using System.Globalization;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Grpc.Core;
using SICAFIN.Contratos.Comun;
using SICAFIN.Escritorio.Controles.Dialogos;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Coordina la captura y la verificación de las operaciones de escritura del escritorio.</summary>
public abstract partial class PantallaEscrituraViewModel : ObservableObject, IPantallaConFormularioFlotante, IPantallaAutorizable, IDisposable
{
    private Operacion? _operacion;
    private string? _mensaje;
    private TipoNotificacion _tipoMensaje;
    private Guid? _usuarioId;
    private int _versionSesion;
    private int _liberado;
    private int _generacionConsulta;
    private bool _escrituraActiva;
    private bool _consultando;
    private bool _cargandoArchivo;
    private bool _verificando;
    private bool _cargaInicialIntentada;
    private CancellationTokenSource? _cancelacionArchivo;
    private int _generacionArchivo;
    private Func<Guid, CancellationToken, Task>? _verificarPersonalizado;

    /// <summary>Inicializa el formulario con el canal compartido.</summary>
    protected PantallaEscrituraViewModel(CanalServicio canal)
    {
        ArgumentNullException.ThrowIfNull(canal);
        Canal = canal;
        Canal.EstadoCambiado += ActualizarEstado;
        ActualizarEstado();
    }

    /// <summary>Canal autenticado del escritorio.</summary>
    protected CanalServicio Canal { get; }

    /// <summary>Identificador del usuario autenticado en el escritorio.</summary>
    protected Guid? UsuarioActualId => _usuarioId;

    /// <summary>Versión para descartar resultados de una sesión reemplazada mientras se esperaba una consulta.</summary>
    protected int VersionSesion => _versionSesion;

    /// <summary>Indica si la pantalla aún puede aplicar el resultado de la consulta.</summary>
    protected bool EsSesionVigente(int version) =>
        version == _versionSesion && Volatile.Read(ref _liberado) == 0;

    /// <summary>Generación vigente de consultas para descartar respuestas de sesiones previas.</summary>
    protected int GeneracionConsultaActual => _generacionConsulta;

    /// <summary>Resultado de la última acción.</summary>
    public string? Mensaje
    {
        get => _mensaje;
        set => PublicarAviso(TipoNotificacion.Informacion, value);
    }

    /// <summary>Resultado que corresponde al área de error de un diálogo.</summary>
    public string? MensajeErrorActual => TipoMensaje == TipoNotificacion.Error ? Mensaje : null;

    /// <summary>Resultado que se muestra fuera del área de error de un diálogo.</summary>
    public string? MensajeInformativoActual => TipoMensaje != TipoNotificacion.Error ? Mensaje : null;

    /// <summary>Tipo de resultado seleccionado por la operación.</summary>
    protected TipoNotificacion TipoMensaje => _tipoMensaje;

    /// <summary>Tipo del resultado vigente para clasificar avisos visibles.</summary>
    public TipoNotificacion TipoMensajeActual => _tipoMensaje;

    internal event Action<PantallaEscrituraViewModel, AvisoPantalla>? AvisoEmitido;

    internal event Action<PantallaEscrituraViewModel, AvisoPantalla>? ErrorDeVistaEmitido;

    internal void PublicarAviso(TipoNotificacion tipo, string? mensaje, string? codigo = null)
    {
        ActualizarAvisoEnVista(tipo, mensaje);
        if (!string.IsNullOrWhiteSpace(mensaje))
        {
            AvisoEmitido?.Invoke(this, new AvisoPantalla(tipo, mensaje, codigo));
        }
    }

    private void ActualizarAvisoEnVista(TipoNotificacion tipo, string? mensaje)
    {
        _tipoMensaje = tipo;
        SetProperty(ref _mensaje, mensaje, nameof(Mensaje));
        OnPropertyChanged(nameof(TipoMensajeActual));
        OnPropertyChanged(nameof(MensajeErrorActual));
        OnPropertyChanged(nameof(MensajeInformativoActual));
    }

    /// <summary>Indica que se está enviando o verificando.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PuedeEditar), nameof(PuedeMostrarEstadoVacioConsulta))]
    public partial bool Ocupado { get; protected set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PuedeMostrarEstadoVacioConsulta))]
    private partial bool ConsultaFallida { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MensajeSinFilasConsulta))]
    private partial bool ConsultaRealizada { get; set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial bool MostrarFormularioFlotante { get; private set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial bool FormularioFlotanteEsLateral { get; private set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial double AnchoFormularioFlotante { get; private set; } = 620;

    /// <inheritdoc />
    [ObservableProperty]
    public partial object? ModeloFormularioFlotante { get; private set; }

    ICommand IPantallaConFormularioFlotante.CerrarFormularioFlotanteCommand => CerrarFormularioFlotanteCommand;

    /// <summary>El mensaje de lista vacía no se muestra durante una consulta ni sobre su error.</summary>
    public bool PuedeMostrarEstadoVacioConsulta => !Ocupado && !ConsultaFallida;

    /// <summary>Distingue la primera búsqueda de una consulta sin coincidencias.</summary>
    public string MensajeSinFilasConsulta => ConsultaRealizada
        ? "No hay registros que coincidan con la búsqueda."
        : "Pulse Buscar para consultar los registros.";

    /// <summary>Indica si el canal permite nuevas capturas.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PuedeEditar))]
    public partial bool CapturaHabilitada { get; private set; }

    /// <summary>Indica si la captura está habilitada y la pantalla no está ocupada; no evalúa el modo de solo lectura.</summary>
    public virtual bool PuedeEditar => CapturaHabilitada && !Ocupado;

    /// <inheritdoc />
    public virtual void AplicarSesion(ContextoSesionCliente sesion)
    {
    }

    /// <summary>Ejecuta la carga inicial del catálogo cuando la pantalla se abre por primera vez en la sesión.</summary>
    protected virtual Task CargarInicialAlAbrirAsync(CancellationToken ct) => Task.CompletedTask;

    internal void NotificarApertura()
    {
        if (_cargaInicialIntentada || ConsultaRealizada || Ocupado || _usuarioId is null || Volatile.Read(ref _liberado) != 0)
        {
            return;
        }

        _cargaInicialIntentada = true;
        _ = EjecutarCargaInicialSeguraAsync();
    }

    private async Task EjecutarCargaInicialSeguraAsync()
    {
        try
        {
            await CargarInicialAlAbrirAsync(CancellationToken.None);
        }
        catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException or RpcException
            || (ex is InvalidOperationException && Canal.SesionBloqueada))
        {
            // La carga inicial automática es oportunista y nunca interrumpe la navegación.
        }
    }

    /// <summary>Notifica al modelo principal un rechazo de sesión.</summary>
    public event Action<string?>? ErrorSesion;

    internal void CambiarUsuario(Guid? usuarioId)
    {
        CancelarCargaArchivoActiva();
        MostrarFormularioFlotante = false;
        ModeloFormularioFlotante = null;
        ConsultaRealizada = false;
        _cargaInicialIntentada = false;
        AlCambiarUsuario();
        _usuarioId = usuarioId;
        _versionSesion++;
        Mensaje = null;
        LimpiarFormulario();
        ActualizarEstado();
    }

    /// <summary>Abre un diálogo modal centrado en la carcasa para formularios breves.</summary>
    protected void AbrirModalFlotante(object modelo, double anchoPreferido = 620)
    {
        ArgumentNullException.ThrowIfNull(modelo);
        Mensaje = null;
        FormularioFlotanteEsLateral = false;
        AnchoFormularioFlotante = anchoPreferido;
        ModeloFormularioFlotante = modelo;
        MostrarFormularioFlotante = true;
    }

    /// <summary>Abre un panel lateral derecho en la carcasa para formularios extensos.</summary>
    protected void AbrirDrawerFlotante(object modelo)
    {
        ArgumentNullException.ThrowIfNull(modelo);
        Mensaje = null;
        FormularioFlotanteEsLateral = true;
        ModeloFormularioFlotante = modelo;
        MostrarFormularioFlotante = true;
    }

    /// <summary>Cierra el formulario flotante tras confirmar una operación exitosa (habilita la notificación flotante).</summary>
    protected void CerrarFormularioFlotanteAlExito()
    {
        MostrarFormularioFlotante = false;
        ModeloFormularioFlotante = null;
    }

    [RelayCommand]
    protected void CerrarFormularioFlotante()
    {
        if (!Ocupado)
        {
            CerrarFormularioFlotanteAlExito();
        }
    }

    /// <summary>Descarta autorizaciones asociadas a la sesión anterior.</summary>
    protected virtual void AlCambiarUsuario()
    {
    }

    /// <summary>Limpia los datos del formulario al cambiar de sesión.</summary>
    protected virtual void LimpiarFormulario()
    {
    }

    /// <summary>Actualiza la pantalla cuando el servidor confirma una operación mediante consulta de estado.</summary>
    protected virtual Task AlConfirmarVerificacionAsync(string operacion, CancellationToken ct) => Task.CompletedTask;

    /// <summary>Envía una operación con un identificador fijo y verifica su estado si el resultado es incierto.</summary>
    protected async Task EjecutarEscrituraAsync<T>(
        string operacion,
        Func<Guid, CancellationToken, Task<T>> enviar,
        Func<T, Error?> obtenerError,
        Action<T> alConfirmar,
        CancellationToken ct,
        Action? alIniciar = null)
        where T : class
    {
        if (Ocupado || !Canal.PuedeIniciarNuevaCaptura || !Canal.IntentarTomarCapturaPantalla())
        {
            PublicarAviso(TipoNotificacion.Advertencia, "Hay otra operación en curso o pendiente de verificación. Intente nuevamente cuando termine.");
            return;
        }

        _escrituraActiva = true;
        ActualizarOcupado();
        Mensaje = null;
        var version = _versionSesion;
        var captura = new Operacion(Guid.CreateVersion7(), operacion, _usuarioId);
        _operacion = captura;
        _verificarPersonalizado = null;

        try
        {
            alIniciar?.Invoke();
            var resultado = await Canal.EjecutarComandoEscritura(
                captura.Id,
                async (id, token) => new Respuesta<T>(await enviar(id, token).ConfigureAwait(false), null),
                async (id, token) => await ConsultarAsync(captura with { Id = id }, token).ConfigureAwait(false) is { } confirmacion
                    ? new Respuesta<T>(null, confirmacion)
                    : null,
                ct);

            if (version != _versionSesion || Volatile.Read(ref _liberado) != 0)
            {
                return;
            }

            if (resultado.Valor?.Original is { } respuesta)
            {
                var error = obtenerError(respuesta);
                if (error is null)
                {
                    alConfirmar(respuesta);
                }
                else
                {
                    MostrarError(error.Codigo, error.Mensaje);
                }
            }
            else
            {
                MostrarResultado(resultado.Valor?.Verificacion, resultado.CodigoError, resultado.Mensaje);
                if (resultado.Valor?.Verificacion is not null)
                {
                    await AlConfirmarVerificacionAsync(captura.Nombre, ct);
                }
            }
        }
        finally
        {
            Canal.LiberarCapturaPantalla();
            _escrituraActiva = false;
            ActualizarOcupado();
            ActualizarEstado();
        }
    }

    /// <summary>Coordina una escritura que requiere recuperación y procesamiento propios.</summary>
    protected async Task EjecutarEscrituraPersonalizadaAsync<T>(
        string operacion,
        Func<Guid, CancellationToken, Task<T>> enviar,
        Func<Guid, bool, CancellationToken, Task<T?>> consultar,
        Func<ResultadoComandoEscritura<T>, CancellationToken, Task> procesar,
        CancellationToken ct) where T : class
    {
        if (Ocupado || !Canal.PuedeIniciarNuevaCaptura || !Canal.IntentarTomarCapturaPantalla())
        {
            PublicarAviso(TipoNotificacion.Advertencia, "Hay otra operación en curso o pendiente de verificación. Intente nuevamente cuando termine.");
            return;
        }

        _escrituraActiva = true;
        ActualizarOcupado();
        Mensaje = null;
        var version = _versionSesion;
        var captura = new Operacion(Guid.CreateVersion7(), operacion, _usuarioId);
        _operacion = captura;
        _verificarPersonalizado = async (id, token) =>
        {
            var versionVerificacion = _versionSesion;
            var resultado = await Canal.VerificarComandoPendiente(
                (comando, cancelacion) => consultar(comando, true, cancelacion), token);
            if (versionVerificacion == _versionSesion && Volatile.Read(ref _liberado) == 0)
            {
                await procesar(resultado, token);
            }
        };
        try
        {
            var resultado = await Canal.EjecutarComandoEscritura(captura.Id, enviar,
                (id, token) => consultar(id, false, token), ct);
            if (version == _versionSesion && Volatile.Read(ref _liberado) == 0)
            {
                await procesar(resultado, ct);
            }
        }
        finally
        {
            Canal.LiberarCapturaPantalla();
            if (Canal.ComandoPendienteId != captura.Id)
            {
                _verificarPersonalizado = null;
            }
            _escrituraActiva = false;
            ActualizarOcupado();
            ActualizarEstado();
        }
    }

    /// <summary>Ejecuta una consulta gRPC controlando concurrencia, cancelación y errores de sesión.</summary>
    protected async Task EjecutarConsultaAsync<TRespuesta>(
        Func<bool> puedeConsultar,
        Func<CancellationToken, Task<TRespuesta>> invocar,
        Func<TRespuesta, bool> esExito,
        Func<TRespuesta, Error?> obtenerError,
        Action<TRespuesta> alRecibir,
        Action limpiarEnAccesoDenegado,
        Func<bool> tieneResultadosPrevios,
        string mensajeErrorPorDefecto,
        CancellationToken ct,
        string? mensajeConfirmacionPrevio = null,
        bool limpiarAnteCualquierFallo = false,
        Action<string>? mostrarErrorEnVista = null)
        where TRespuesta : class
    {
        if (!puedeConsultar() || Volatile.Read(ref _liberado) != 0)
        {
            return;
        }

        var generacion = _generacionConsulta;
        _consultando = true;
        ActualizarOcupado();
        ConsultaFallida = false;
        Mensaje = mensajeConfirmacionPrevio;
        try
        {
            var respuesta = await invocar(ct);
            if (ct.IsCancellationRequested || generacion != _generacionConsulta || Volatile.Read(ref _liberado) != 0)
            {
                return;
            }

            var error = obtenerError(respuesta);
            if (!esExito(respuesta) || error is not null)
            {
                NotificarFalloConsulta(
                    error?.Codigo,
                    error?.Mensaje,
                    debeLimpiar: limpiarAnteCualquierFallo,
                    limpiarEnAccesoDenegado,
                    tieneResultadosPrevios,
                    mensajeErrorPorDefecto,
                    mensajeConfirmacionPrevio, mostrarErrorEnVista);
                return;
            }

            alRecibir(respuesta);
            ConsultaRealizada = true;
        }
        catch (RpcException error)
        {
            if (!ct.IsCancellationRequested && generacion == _generacionConsulta && Volatile.Read(ref _liberado) == 0)
            {
                var accesoDenegado = error.StatusCode is StatusCode.PermissionDenied or StatusCode.Unauthenticated;
                NotificarFalloConsulta(
                    error.Trailers.GetValue("codigo-error"),
                    null,
                    accesoDenegado || limpiarAnteCualquierFallo,
                    limpiarEnAccesoDenegado,
                    tieneResultadosPrevios,
                    mensajeErrorPorDefecto,
                    mensajeConfirmacionPrevio, mostrarErrorEnVista);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Se descarta la consulta cancelada por cambio de sesión o liberación de pantalla.
        }
        catch (InvalidOperationException) when (Canal.SesionBloqueada)
        {
            // Se descarta la consulta cuando la sesión está bloqueada por inactividad.
        }
        catch (ObjectDisposedException)
        {
            // Se descarta la consulta si el canal ya fue liberado.
        }
        finally
        {
            if (generacion == _generacionConsulta && Volatile.Read(ref _liberado) == 0)
            {
                _consultando = false;
                ActualizarOcupado();
            }
        }
    }

    /// <summary>Invalida y cancela los comandos de consulta activos en la pantalla.</summary>
    protected void CancelarConsultaActiva(params IAsyncRelayCommand[] comandos)
    {
        _generacionConsulta++;
        ConsultaFallida = false;
        ConsultaRealizada = false;
        foreach (var comando in comandos)
        {
            comando.Cancel();
        }

        if (_consultando)
        {
            _consultando = false;
            ActualizarOcupado();
        }
    }

    private void ActualizarOcupado() => Ocupado = _escrituraActiva || _consultando || _cargandoArchivo || _verificando;

    protected static bool EsErrorAcceso(string? codigo) =>
        codigo is "E-SEG-SESION" or "E-SEG-SESION-VENCIDA" or "E-SEG-PERMISO" or "E-SEG-PERMISO-DENEGADO" or "E-SEG-DENEGADO";

    private void NotificarFalloConsulta(
        string? codigo,
        string? mensaje,
        bool debeLimpiar,
        Action limpiarEnAccesoDenegado,
        Func<bool> tieneResultadosPrevios,
        string mensajeErrorPorDefecto,
        string? mensajeConfirmacionPrevio,
        Action<string>? mostrarErrorEnVista)
    {
        ConsultaFallida = true;
        var limpiar = debeLimpiar || EsErrorAcceso(codigo);
        if (limpiar)
        {
            limpiarEnAccesoDenegado();
        }

        var detalle = string.IsNullOrWhiteSpace(mensaje) ? mensajeErrorPorDefecto : mensaje;
        if (!limpiar && tieneResultadosPrevios())
        {
            detalle += " Se conservan los resultados anteriores.";
        }

        if (!string.IsNullOrWhiteSpace(mensajeConfirmacionPrevio))
        {
            detalle = $"{mensajeConfirmacionPrevio} {detalle}";
        }

        if (mostrarErrorEnVista is null)
        {
            PublicarAviso(TipoNotificacion.Error, detalle, codigo);
        }
        else
        {
            mostrarErrorEnVista(detalle);
            ActualizarAvisoEnVista(TipoNotificacion.Error, detalle);
            ErrorDeVistaEmitido?.Invoke(this, new AvisoPantalla(TipoNotificacion.Error, detalle, codigo));
        }

        NotificarErrorSesion(codigo);
    }

    /// <summary>Cancela cualquier lectura digital pendiente para que no aplique sobre la sesión nueva.</summary>
    protected void CancelarCargaArchivoActiva()
    {
        _generacionArchivo++;
        var cancelacion = Interlocked.Exchange(ref _cancelacionArchivo, null);
        if (cancelacion is not null)
        {
            try
            {
                cancelacion.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // El origen de cancelación ya fue liberado al finalizar la lectura.
            }

            _cargandoArchivo = false;
            ActualizarOcupado();
        }
    }

    internal Task CargarArchivoDigitalProtegidoAsync(
        string nombre,
        Stream flujo,
        long limiteBytes,
        Action<ArchivoDigitalCargado> alCargar,
        string errorLectura,
        CancellationToken ct) =>
        EjecutarCargaArchivoAsync(
            (generacion, token) => LeerArchivoProtegidoAsync(nombre, flujo, limiteBytes, alCargar, generacion, token),
            errorLectura,
            ct);

    internal Task ElegirArchivoDigitalProtegidoAsync(
        Func<Func<string, Stream, CancellationToken, Task>, CancellationToken, Task>? seleccionar,
        long limiteBytes,
        Action<ArchivoDigitalCargado> alCargar,
        string errorLectura,
        CancellationToken ct)
    {
        if (!PuedeEditar || seleccionar is null)
        {
            return Task.CompletedTask;
        }

        return EjecutarCargaArchivoAsync(
            (generacion, token) => seleccionar(
                (nombre, flujo, _) => LeerArchivoProtegidoAsync(nombre, flujo, limiteBytes, alCargar, generacion, token),
                token),
            errorLectura,
            ct);
    }

    private async Task EjecutarCargaArchivoAsync(
        Func<int, CancellationToken, Task> cargar,
        string errorLectura,
        CancellationToken ct)
    {
        if (Volatile.Read(ref _liberado) != 0 || ct.IsCancellationRequested)
        {
            return;
        }

        CancelarCargaArchivoActiva();
        var generacion = _generacionArchivo;
        using var cancelacion = CancellationTokenSource.CreateLinkedTokenSource(ct);
        _cancelacionArchivo = cancelacion;
        _cargandoArchivo = true;
        ActualizarOcupado();
        try
        {
            await cargar(generacion, cancelacion.Token);
        }
        catch (OperationCanceledException) when (cancelacion.IsCancellationRequested)
        {
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException)
        {
            if (EsCargaArchivoVigente(generacion, cancelacion.Token))
            {
                PublicarAviso(TipoNotificacion.Error, errorLectura);
            }
        }
        finally
        {
            if (Volatile.Read(ref _liberado) == 0 && generacion == _generacionArchivo)
            {
                Interlocked.CompareExchange(ref _cancelacionArchivo, null, cancelacion);
                _cargandoArchivo = false;
                ActualizarOcupado();
            }
        }
    }

    private async Task LeerArchivoProtegidoAsync(
        string nombre,
        Stream flujo,
        long limiteBytes,
        Action<ArchivoDigitalCargado> alCargar,
        int generacion,
        CancellationToken ct)
    {
        if (!EsCargaArchivoVigente(generacion, ct))
        {
            return;
        }

        var lectura = await FormatosOperativos.LeerArchivoDigitalAsync(nombre, flujo, limiteBytes, ct);
        if (!EsCargaArchivoVigente(generacion, ct))
        {
            return;
        }

        if (lectura.ErrorMensaje is { } err)
        {
            PublicarAviso(TipoNotificacion.Error, err);
            return;
        }

        if (lectura.Archivo is { } archivo)
        {
            alCargar(archivo);
        }
    }

    private bool EsCargaArchivoVigente(int generacion, CancellationToken ct) =>
        Volatile.Read(ref _liberado) == 0 && generacion == _generacionArchivo && !ct.IsCancellationRequested;

    /// <summary>Libera recursos propios de la pantalla.</summary>
    protected virtual void AlLiberar()
    {
    }

    internal bool PuedeVerificar(Guid? pendiente) => _operacion is { } operacion
        && pendiente == operacion.Id && operacion.UsuarioId == _usuarioId;

    [RelayCommand]
    private async Task VerificarAsync(CancellationToken ct)
    {
        if (Ocupado || _operacion is not { } operacion || !PuedeVerificar(Canal.ComandoPendienteId)
            || !Canal.IntentarTomarCapturaPantalla())
        {
            return;
        }

        _verificando = true;
        ActualizarOcupado();
        var version = _versionSesion;
        try
        {
            if (_verificarPersonalizado is { } verificar)
            {
                await verificar(operacion.Id, ct);
                return;
            }

            var resultado = await Canal.VerificarComandoPendiente(
                (id, token) => ConsultarAsync(operacion with { Id = id }, token), ct);
            if (version == _versionSesion && Volatile.Read(ref _liberado) == 0)
            {
                MostrarResultado(resultado.Valor, resultado.CodigoError, resultado.Mensaje);
                if (resultado.Valor is not null)
                {
                    await AlConfirmarVerificacionAsync(operacion.Nombre, ct);
                }
            }
        }
        finally
        {
            Canal.LiberarCapturaPantalla();
            if (Canal.ComandoPendienteId != operacion.Id)
            {
                _verificarPersonalizado = null;
            }
            _verificando = false;
            ActualizarOcupado();
            ActualizarEstado();
        }
    }

    private async Task<Confirmacion?> ConsultarAsync(Operacion operacion, CancellationToken ct)
    {
        using var llamada = Canal.Cliente<ServicioComun.ServicioComunClient>().ConsultarEstadoComandoAsync(
            new ConsultaEstadoComandoSolicitud { ComandoId = new ComandoId { Valor = operacion.Id.ToString("D") } },
            deadline: Canal.CalcularPlazoUtc(TimeSpan.FromSeconds(15)),
            cancellationToken: ct);
        var respuesta = await llamada.ResponseAsync.ConfigureAwait(false);
        return respuesta.Encontrado && respuesta.Error is null && respuesta.Operacion == operacion.Nombre
            ? new Confirmacion(respuesta.RegistroId)
            : null;
    }

    private void MostrarResultado(Confirmacion? confirmacion, string? codigo, string? mensaje)
    {
        if (confirmacion is null)
        {
            MostrarError(codigo, mensaje);
            return;
        }

        LimpiarFormulario();
        PublicarAviso(TipoNotificacion.Exito, string.IsNullOrWhiteSpace(confirmacion.RegistroId)
            ? "El servidor confirmó la operación."
            : MensajeRegistroConfirmado(confirmacion.RegistroId));
    }

    /// <summary>Presenta la referencia del registro confirmado de acuerdo con la pantalla.</summary>
    protected virtual string MensajeRegistroConfirmado(string registroId) =>
        $"El servidor confirmó la operación. Identificador del registro: {registroId}";

    /// <summary>Notifica al shell un error de sesión.</summary>
    protected void NotificarErrorSesion(string? codigo) => ErrorSesion?.Invoke(codigo);

    /// <summary>Calcula el plazo UTC para llamadas gRPC desde la pantalla.</summary>
    protected DateTime Plazo(int segundos = 15) => Canal.CalcularPlazoUtc(TimeSpan.FromSeconds(segundos));

    /// <summary>Formatea una fecha como texto ISO <c>yyyy-MM-dd</c>.</summary>
    protected static string FechaIso(DateTimeOffset fecha) => fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>Formatea una fecha opcional como texto ISO <c>yyyy-MM-dd</c>, o vacío si es nula.</summary>
    protected static string FechaIso(DateTimeOffset? fecha) => fecha?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty;

    private void MostrarError(string? codigo, string? mensaje)
    {
        PublicarAviso(TipoNotificacion.Error, string.IsNullOrWhiteSpace(mensaje) ? "No se pudo completar la operación." : mensaje, codigo);
        ErrorSesion?.Invoke(codigo);
    }

    private void ActualizarEstado() => Canal.DespachadorUi.Ejecutar(AplicarEstado);

    private void AplicarEstado()
    {
        if (Volatile.Read(ref _liberado) != 0)
        {
            return;
        }

        CapturaHabilitada = Canal.PuedeIniciarNuevaCaptura;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _liberado, 1) == 0)
        {
            CancelarCargaArchivoActiva();
            AlLiberar();
            _verificarPersonalizado = null;
            Canal.EstadoCambiado -= ActualizarEstado;
            GC.SuppressFinalize(this);
        }
    }

    private sealed record Operacion(Guid Id, string Nombre, Guid? UsuarioId);

    private sealed record Confirmacion(string RegistroId);

    private sealed record Respuesta<T>(T? Original, Confirmacion? Verificacion);
}
