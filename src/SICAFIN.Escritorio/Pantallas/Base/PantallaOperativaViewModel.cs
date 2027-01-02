using System.ComponentModel;
using Grpc.Core;
using SICAFIN.Contratos.Comun;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>
/// Base de las pantallas operativas de consulta y captura con confirmación, adjuntos y guardado local.
/// Reutiliza el canal, la idempotencia y las consultas de <see cref="PantallaEscrituraViewModel"/>.
///</summary>
public abstract class PantallaOperativaViewModel(CanalServicio canal) : PantallaConConfirmacionViewModel(canal)
{
    /// <summary>Límite de tamaño de un adjunto digital.</summary>
    protected const long LimiteArchivoBytes = 20L * 1024 * 1024;

    private bool _soloLectura;
    private Func<Func<string, Stream, CancellationToken, Task>, CancellationToken, Task>? _selector;
    private Func<string, byte[], CancellationToken, Task<bool>>? _guardador;

    /// <summary>Indica si la sesión actual solo está autorizada a consultar en esta pantalla.</summary>
    public bool SoloLectura
    {
        get => _soloLectura;
        private set
        {
            if (SetProperty(ref _soloLectura, value))
            {
                OnPropertyChanged(nameof(PuedeEscribir));
            }
        }
    }

    /// <summary>Permite escribir solo si <see cref="PantallaEscrituraViewModel.PuedeEditar"/> es verdadero y la pantalla no está en <see cref="SoloLectura"/>.</summary>
    public bool PuedeEscribir => PuedeEditar && !SoloLectura;

    /// <inheritdoc />
    public override void AplicarSesion(ContextoSesionCliente sesion)
    {
        ArgumentNullException.ThrowIfNull(sesion);
        EstablecerModoLectura(this is IPantalla pantalla && sesion.EsSoloLecturaPara(pantalla.Permisos));
    }

    internal void EstablecerModoLectura(bool soloLectura) => SoloLectura = soloLectura;

    /// <inheritdoc />
    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName == nameof(PuedeEditar))
        {
            OnPropertyChanged(nameof(PuedeEscribir));
        }
    }

    /// <inheritdoc />
    protected override void AlCambiarUsuario()
    {
        SoloLectura = false;
        base.AlCambiarUsuario();
    }

    internal void ConectarArchivos(
        Func<Func<string, Stream, CancellationToken, Task>, CancellationToken, Task>? selector,
        Func<string, byte[], CancellationToken, Task<bool>>? guardador)
    {
        _selector = selector;
        _guardador = guardador;
    }

    /// <summary>Permite elegir un archivo del disco y lo valida con huella SHA-256 antes de conservarlo en memoria.</summary>
    private protected Task ElegirArchivoAsync(Action<ArchivoDigitalCargado> alCargar, CancellationToken ct) =>
        ElegirArchivoDigitalProtegidoAsync(
            _selector,
            LimiteArchivoBytes,
            alCargar,
            "No se pudo leer el archivo. Compruebe el archivo e intente nuevamente.",
            ct);

    /// <summary>Guarda en disco un archivo generado por el servidor, solicitando el destino al usuario.</summary>
    protected async Task GuardarArchivoAsync(string nombreSugerido, byte[] datos, CancellationToken ct)
    {
        _ = await GuardarArchivoConResultadoAsync(nombreSugerido, datos, ct);
    }

    /// <summary>Guarda un archivo e indica si el destino confirmó la escritura.</summary>
    protected async Task<bool> GuardarArchivoConResultadoAsync(string nombreSugerido, byte[] datos, CancellationToken ct)
    {
        if (_guardador is not { } guardador)
        {
            PublicarAviso(TipoNotificacion.Error, "El selector de destino no está disponible.");
            return false;
        }

        try
        {
            if (await guardador(nombreSugerido, datos, ct))
            {
                PublicarAviso(TipoNotificacion.Exito, $"Archivo guardado: {nombreSugerido}.");
                return true;
            }

            return false;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or NotSupportedException or InvalidOperationException)
        {
            PublicarAviso(TipoNotificacion.Error, "No se pudo guardar el archivo en el destino elegido.");
            return false;
        }
    }

    /// <summary>Publica un error de captura.</summary>
    protected void AvisarError(string mensaje) => PublicarAviso(TipoNotificacion.Error, mensaje);

    /// <summary>Publica una confirmación.</summary>
    protected void AvisarExito(string mensaje) => PublicarAviso(TipoNotificacion.Exito, mensaje);

    /// <summary>Consulta de lectura simple con manejo uniforme de errores y sesión.</summary>
    protected Task LeerAsync<T>(
        Func<CancellationToken, AsyncUnaryCall<T>> invocar,
        Func<T, bool> esExito,
        Func<T, Error?> obtenerError,
        Action<T> alRecibir,
        string mensajeError,
        CancellationToken ct,
        Action? limpiar = null,
        bool limpiarAnteCualquierFallo = false,
        Action<string>? mostrarErrorEnVista = null)
        where T : class =>
        EjecutarConsultaAsync(
            () => UsuarioActualId is not null && !Ocupado,
            async token =>
            {
                using var llamada = invocar(token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            esExito,
            obtenerError,
            alRecibir,
            limpiar ?? (() => { }),
            () => false,
            mensajeError,
            ct,
            limpiarAnteCualquierFallo: limpiarAnteCualquierFallo,
            mostrarErrorEnVista: mostrarErrorEnVista);

    /// <summary>Escritura idempotente con identificador de comando generado por el canal.</summary>
    protected Task EscribirAsync<T>(
        string operacion,
        Func<ComandoId, CancellationToken, AsyncUnaryCall<T>> enviar,
        Func<T, Error?> obtenerError,
        Action<T> alConfirmar,
        CancellationToken ct)
        where T : class
    {
        if (SoloLectura)
        {
            AvisarError("Su perfil tiene acceso de solo lectura en esta pantalla.");
            return Task.CompletedTask;
        }

        return EjecutarEscrituraAsync(
            operacion,
            async (id, token) =>
            {
                using var llamada = enviar(new ComandoId { Valor = id.ToString("D") }, token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            obtenerError,
            alConfirmar,
            ct);
    }

    /// <summary>Pide confirmación explícita y luego envía.</summary>
    protected void Confirmar(string titulo, string resumen, string textoAceptar, Func<CancellationToken, Task> enviar)
    {
        if (SoloLectura)
        {
            AvisarError("Su perfil tiene acceso de solo lectura en esta pantalla.");
            return;
        }

        PrepararConfirmacion(titulo, "Revise los datos antes de continuar.", resumen, textoAceptar, enviar, () => PuedeEscribir);
    }

    /// <summary>Error por defecto cuando la respuesta no trae detalle.</summary>
    protected static Error ErrorPorDefecto(Error? error, string mensaje) => error ?? new Error { Mensaje = mensaje };

    /// <inheritdoc />
    protected override void AlLiberar()
    {
        _selector = null;
        _guardador = null;
        base.AlLiberar();
    }
}
