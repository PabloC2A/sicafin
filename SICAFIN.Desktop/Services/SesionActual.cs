using System.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Application.Seguridad.Dtos;

namespace SICAFIN.Desktop.Services;

/// <summary>
/// Sesión local de ventanilla (una instalación = una caja, sin token):
/// la guarda el login y la leen los ViewModels como UsuarioId + permisos.
/// Es también la <see cref="IUsuarioActual"/> del pipeline: autorización (RBAC)
/// y auditoría toman el "quién" de aquí, no del comando.
/// </summary>
public sealed partial class SesionActual : ObservableObject, IUsuarioActual
{
    private long _version;
    /// <summary>Cambia en cada inicio/cierre, incluso si el DTO conserva los mismos valores.</summary>
    public long Version => Interlocked.Read(ref _version);
    [ObservableProperty]
    private SesionDto? _sesion;

    public bool Autenticado => Sesion is not null;
    public string UsuarioId => Sesion?.Codigo ?? string.Empty;
    public string Codigo => UsuarioId;
    public string Rol => Sesion?.Rol ?? string.Empty;
    public Guid Id => Sesion?.UsuarioId ?? Guid.Empty;

    public bool Tiene(string permiso)
        => Sesion?.Permisos.Contains(permiso, StringComparer.OrdinalIgnoreCase) == true;

    public void Iniciar(SesionDto sesion)
    {
        Interlocked.Increment(ref _version);
        Sesion = sesion;
        NotificarIdentidad();
    }

    public void Cerrar()
    {
        Interlocked.Increment(ref _version);
        Sesion = null;
        NotificarIdentidad();
    }

    private void NotificarIdentidad()
    {
        OnPropertyChanged(nameof(Version));
        OnPropertyChanged(nameof(Autenticado));
        OnPropertyChanged(nameof(UsuarioId));
        OnPropertyChanged(nameof(Codigo));
        OnPropertyChanged(nameof(Rol));
    }
}
