using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Grpc.Core;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Escritorio.Conexion;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Resultado entregado al modelo principal al autenticarse correctamente un usuario.</summary>
public sealed record ResultadoInicioSesionCliente(
    Guid SesionUsuarioId,
    Guid UsuarioId,
    string NombreUsuario,
    string TokenSesion,
    IReadOnlyList<string> Roles,
    IReadOnlyList<string> Permisos,
    IReadOnlyList<string>? Capacidades = null);

/// <summary>
/// Pantalla de inicio de sesión Seguridad y administración
///. Nunca retiene la contraseña ni el token después del envío.
///</summary>
public sealed partial class PantallaAdministracionViewModel : ObservableObject, IPantalla
{
    private readonly CanalServicio _canal;

    /// <summary>Inicializa la vista-modelo de inicio de sesión sobre el canal gRPC único.</summary>
    public PantallaAdministracionViewModel(CanalServicio canal)
    {
        ArgumentNullException.ThrowIfNull(canal);
        _canal = canal;
        Conexion = new ConexionViewModel(canal);
    }

    /// <summary>Diagnóstico de conexión disponible antes de autenticarse.</summary>
    public ConexionViewModel Conexion { get; }

    /// <inheritdoc />
    public string Titulo => "Iniciar sesión";

    /// <inheritdoc />
    public string Modulo => "Seguridad y administración";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.IniciarSesion];

    /// <summary>Nombre de usuario ingresado en la estación.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(IniciarSesionCommand))]
    public partial string NombreUsuario { get; set; } = string.Empty;

    /// <summary>Contraseña ingresada; se limpia inmediatamente tras completar o fallar el envío.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(IniciarSesionCommand))]
    public partial string Contrasenia { get; set; } = string.Empty;

    /// <summary>Mensaje descriptivo de error funcional o técnico mostrado al usuario.</summary>
    [ObservableProperty]
    public partial string? MensajeError { get; set; }

    /// <summary>Indica si hay una solicitud de autenticación en curso.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(IniciarSesionCommand))]
    public partial bool Ocupado { get; set; }

    /// <summary>Se emite cuando el servicio autentica al usuario y entrega roles y permisos.</summary>
    public event Action<ResultadoInicioSesionCliente>? SesionIniciada;

    private bool PuedeIniciarSesion() =>
        !Ocupado
        && !string.IsNullOrWhiteSpace(NombreUsuario)
        && !string.IsNullOrEmpty(Contrasenia);

    /// <summary>Envía la solicitud <c>IniciarSesion</c> vía <see cref="CanalServicio"/> sobre TLS.</summary>
    internal TimeSpan PlazoInicioSesion { get; set; } = TimeSpan.FromSeconds(15);

    [RelayCommand(CanExecute = nameof(PuedeIniciarSesion))]
    private async Task IniciarSesionAsync(CancellationToken ct)
    {
        if (Ocupado)
        {
            return;
        }

        MensajeError = null;
        Ocupado = true;
        var usuarioIngresado = NombreUsuario.Trim();
        var claveIngresada = Contrasenia;
        Contrasenia = string.Empty;

        try
        {
            var cliente = _canal.Cliente<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>();
            var solicitud = new IniciarSesionSolicitud
            {
                ComandoId = new ComandoId { Valor = Guid.CreateVersion7().ToString("D") },
                NombreUsuario = usuarioIngresado,
                Contrasenia = claveIngresada,
                Ip = string.Empty,
                Dispositivo = Environment.MachineName,
            };

            using var llamada = cliente.IniciarSesionAsync(
                solicitud,
                deadline: _canal.CalcularPlazoUtc(PlazoInicioSesion),
                cancellationToken: ct);
            var respuesta = await llamada.ResponseAsync;
            if (!respuesta.Exito)
            {
                MensajeError = respuesta.Error?.Mensaje ?? "No se pudo iniciar sesión con las credenciales ingresadas.";
                return;
            }

            if (!Guid.TryParseExact(respuesta.SesionUsuarioId, "D", out var sesionId)
                || !Guid.TryParseExact(respuesta.UsuarioId, "D", out var usuarioId)
                || string.IsNullOrWhiteSpace(respuesta.TokenSesion))
            {
                MensajeError = "La respuesta de autenticación del servidor está incompleta.";
                return;
            }

            NombreUsuario = string.Empty;
            SesionIniciada?.Invoke(new ResultadoInicioSesionCliente(
                sesionId,
                usuarioId,
                respuesta.NombreUsuario,
                respuesta.TokenSesion,
                respuesta.Roles.ToArray(),
                respuesta.Permisos.ToArray(),
                respuesta.Capacidades.ToArray()));
        }
        catch (RpcException ex) when (ex.StatusCode is StatusCode.Unavailable or StatusCode.DeadlineExceeded)
        {
            MensajeError = "No se pudo completar el inicio de sesión. Compruebe la conexión con el servidor e intente nuevamente.";
        }
        catch (RpcException)
        {
            MensajeError = "No se pudo completar el inicio de sesión con el servidor. Intente nuevamente o contacte al administrador.";
        }
        finally
        {
            Ocupado = false;
        }
    }
}
