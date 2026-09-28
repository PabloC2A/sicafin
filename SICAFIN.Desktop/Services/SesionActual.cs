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
    [ObservableProperty]
    private SesionDto? _sesion;

    public bool Autenticado => Sesion is not null;
    public string UsuarioId => Sesion?.Codigo ?? string.Empty;
    public string Codigo => UsuarioId;
    public string Rol => Sesion?.Rol ?? string.Empty;
    public Guid Id => Sesion?.UsuarioId ?? Guid.Empty;

    public bool Tiene(string permiso)
        => Sesion?.Permisos.Contains(permiso) == true;

    public void Iniciar(SesionDto sesion)
    {
        Sesion = sesion;
        NotificarIdentidad();
    }

    public void Cerrar()
    {
        Sesion = null;
        NotificarIdentidad();
    }

    private void NotificarIdentidad()
    {
        OnPropertyChanged(nameof(Autenticado));
        OnPropertyChanged(nameof(UsuarioId));
        OnPropertyChanged(nameof(Codigo));
        OnPropertyChanged(nameof(Rol));
    }
}
