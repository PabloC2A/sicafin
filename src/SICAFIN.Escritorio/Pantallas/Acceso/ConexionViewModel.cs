using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Conexion;

/// <summary>Presenta la comprobación del servidor en la pantalla de acceso.</summary>
public sealed partial class ConexionViewModel : ObservableObject
{
    private readonly CanalServicio _canal;
    private (IndicadorConexion Indicador, string Detalle) _ultimoResultado =
        (IndicadorConexion.SinComprobar, "Conexión sin comprobar.");

    /// <summary>Inicializa el diagnóstico con el canal del escritorio.</summary>
    public ConexionViewModel(CanalServicio canal)
    {
        ArgumentNullException.ThrowIfNull(canal);
        _canal = canal;
        VerificarConexionCommand.PropertyChanged += AlCambiarComando;
    }

    /// <summary>Dirección del servidor LAN configurado para este puesto.</summary>
    public string DireccionServidor => _canal.DireccionServidor;

    /// <summary>Resultado visible de la comprobación.</summary>
    public string Estado => EsComprobando ? "Comprobando la conexión…" : _ultimoResultado.Detalle;

    /// <summary>Etiqueta accesible del indicador de conexión.</summary>
    public string TextoBadgeEstado => EstadoIndicador switch
    {
        IndicadorConexion.Comprobando => "Comprobando…",
        IndicadorConexion.Conectado => "Conectado",
        IndicadorConexion.SinConexion => "Sin conexión",
        _ => "Sin comprobar",
    };

    public bool EsComprobando => EstadoIndicador == IndicadorConexion.Comprobando;
    public bool EsConectado => EstadoIndicador == IndicadorConexion.Conectado;
    public bool EsSinConexion => EstadoIndicador == IndicadorConexion.SinConexion;

    private IndicadorConexion EstadoIndicador => VerificarConexionCommand.IsRunning
        ? IndicadorConexion.Comprobando
        : _ultimoResultado.Indicador;

    [RelayCommand]
    private async Task VerificarConexionAsync(CancellationToken ct)
    {
        try
        {
            var resultado = await _canal.VerificarRespuestaServidorAsync(ct).ConfigureAwait(true);
            if (ct.IsCancellationRequested)
            {
                return;
            }

            ActualizarResultado(resultado switch
            {
                EstadoConexionServidor.Responde => (IndicadorConexion.Conectado, "El servidor respondió mediante gRPC sobre TLS."),
                EstadoConexionServidor.ErrorTls => (IndicadorConexion.SinConexion, "No se pudo validar la conexión segura. Revise el nombre del servidor, el certificado y la huella configurada."),
                EstadoConexionServidor.RespuestaInesperada => (IndicadorConexion.SinConexion, "El servidor no respondió con el contrato esperado de SICAFIN."),
                EstadoConexionServidor.LimiteSolicitudes => (IndicadorConexion.SinConexion, "El servidor limitó las comprobaciones. Espere un momento y vuelva a intentarlo."),
                _ => (IndicadorConexion.SinConexion, "No se pudo confirmar la conexión. Revise la red y que el servicio esté iniciado."),
            });
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Una comprobación cancelada no reemplaza el último resultado.
        }
        catch (ObjectDisposedException)
        {
            if (!ct.IsCancellationRequested)
            {
                ActualizarResultado((IndicadorConexion.SinConexion, "La conexión con el servidor se cerró durante la comprobación."));
            }
        }
    }

    private void ActualizarResultado((IndicadorConexion Indicador, string Detalle) resultado)
    {
        _ultimoResultado = resultado;
        if (!VerificarConexionCommand.IsRunning)
        {
            NotificarEstado();
        }
    }

    private void AlCambiarComando(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(IAsyncRelayCommand.IsRunning))
        {
            NotificarEstado();
        }
    }

    private void NotificarEstado()
    {
        OnPropertyChanged(nameof(Estado));
        OnPropertyChanged(nameof(TextoBadgeEstado));
        OnPropertyChanged(nameof(EsComprobando));
        OnPropertyChanged(nameof(EsConectado));
        OnPropertyChanged(nameof(EsSinConexion));
    }

    private enum IndicadorConexion
    {
        SinComprobar,
        Comprobando,
        Conectado,
        SinConexion,
    }
}
