using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Conexion;

/// <summary>Presenta la comprobación del servidor en la pantalla de acceso.</summary>
public sealed partial class ConexionViewModel(CanalServicio canal) : ObservableObject
{
    /// <summary>Dirección del servidor LAN configurado para este puesto.</summary>
    public string DireccionServidor => canal.DireccionServidor;

    /// <summary>Resultado visible de la comprobación.</summary>
    [ObservableProperty]
    public partial string Estado { get; private set; } = "Conexión sin comprobar.";

    [RelayCommand]
    private async Task VerificarConexionAsync(CancellationToken ct)
    {
        Estado = "Comprobando la conexión…";
        var resultado = await canal.VerificarRespuestaServidorAsync(ct).ConfigureAwait(true);
        Estado = resultado switch
        {
            EstadoConexionServidor.Responde => "El servidor respondió mediante gRPC sobre TLS.",
            EstadoConexionServidor.ErrorTls => "No se pudo validar la conexión segura. Revisa el nombre del servidor, el certificado y la huella configurada.",
            EstadoConexionServidor.RespuestaInesperada => "El servidor no respondió con el contrato esperado de SICAFIN.",
            EstadoConexionServidor.LimiteSolicitudes => "El servidor limitó las comprobaciones. Espera un momento y vuelve a intentar.",
            _ => "No se pudo confirmar la conexión. Revisa la red y que el servicio esté iniciado.",
        };
    }
}
