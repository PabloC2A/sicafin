using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Conexion;

/// <summary>Presenta la comprobación del servidor en la pantalla de acceso.</summary>
public sealed partial class ConexionViewModel : ObservableObject
{
    private readonly CanalServicio _canal;

    /// <summary>Inicializa el diagnóstico con el canal del escritorio.</summary>
    public ConexionViewModel(CanalServicio canal)
    {
        ArgumentNullException.ThrowIfNull(canal);
        _canal = canal;
    }

    /// <summary>Dirección del servidor LAN configurado para este puesto.</summary>
    public string DireccionServidor => _canal.DireccionServidor;

    /// <summary>Resultado visible de la comprobación.</summary>
    [ObservableProperty]
    public partial string Estado { get; private set; } = "Conexión sin comprobar.";

    [RelayCommand]
    private async Task VerificarConexionAsync(CancellationToken ct)
    {
        Estado = "Comprobando la conexión…";
        EstadoConexionServidor resultado;
        try
        {
            resultado = await _canal.VerificarRespuestaServidorAsync(ct).ConfigureAwait(true);
        }
        catch (ObjectDisposedException)
        {
            Estado = "La conexión con el servidor se cerró durante la comprobación.";
            return;
        }

        Estado = resultado switch
        {
            EstadoConexionServidor.Responde => "El servidor respondió mediante gRPC sobre TLS.",
            EstadoConexionServidor.ErrorTls => "No se pudo validar la conexión segura. Revise el nombre del servidor, el certificado y la huella configurada.",
            EstadoConexionServidor.RespuestaInesperada => "El servidor no respondió con el contrato esperado de SICAFIN.",
            EstadoConexionServidor.LimiteSolicitudes => "El servidor limitó las comprobaciones. Espere un momento y vuelva a intentarlo.",
            _ => "No se pudo confirmar la conexión. Revise la red y que el servicio esté iniciado.",
        };
    }
}
