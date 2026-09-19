using System.Diagnostics.CodeAnalysis;
using CommunityToolkit.Mvvm.ComponentModel;
using SICAFIN.Application.Seguridad.Dtos;

namespace SICAFIN.Desktop.Services;

/// <summary>
/// Sesión local de ventanilla (una instalación = una caja, sin token):
/// la guarda el login y la leen los ViewModels como UsuarioId + permisos.
/// </summary>
public sealed partial class SesionActual : ObservableObject
{
    [ObservableProperty]
    private SesionDto? _sesion;

    public bool Autenticado => Sesion is not null;
    public string UsuarioId => Sesion?.Codigo ?? string.Empty;
    public Guid Id => Sesion?.UsuarioId ?? Guid.Empty;
    [SuppressMessage("Performance", "CA1822:Marcar miembros como static",
        Justification = "Se mantiene como propiedad de instancia para soportar multi-caja a futuro (binding directo desde XAML).")]
    public string NombreCaja => "01 Matriz";

    public bool Tiene(string permiso)
        => Sesion?.Permisos.Contains(permiso) == true;

    public void Iniciar(SesionDto sesion)
    {
        Sesion = sesion;
        OnPropertyChanged(nameof(Autenticado));
        OnPropertyChanged(nameof(UsuarioId));
    }

    public void Cerrar()
    {
        Sesion = null;
        OnPropertyChanged(nameof(Autenticado));
        OnPropertyChanged(nameof(UsuarioId));
    }
}
