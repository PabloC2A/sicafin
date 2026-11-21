using System.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Desktop.Presentation.Lifecycle;

namespace SICAFIN.Desktop.Services;

/// <summary>
/// Sesión local de ventanilla (una instalación = una caja, sin token):
/// la guarda el login y la leen los ViewModels como UsuarioId + permisos.
/// Es también la <see cref="IUsuarioActual"/> del pipeline: autorización (RBAC)
/// y auditoría toman el "quién" de aquí, no del comando.
/// </summary>
public sealed class SesionActual : ObservableObject, IUsuarioActual
{
    private sealed record EstadoSesion(SesionDto? Identidad, long Version, bool Bloqueada, SynchronizationContext? ContextoUi)
    {
        public bool Autenticada => Identidad is not null && !Bloqueada;
    }

    private readonly object _sincronizacion = new();
    private volatile EstadoSesion _estado = new(null, 0, false, null);
    public event Action? Revocada;

    /// <summary>Cambia con cada inicio, bloqueo o cierre.</summary>
    public long Version => _estado.Version;
    public SesionDto? Sesion => _estado.Identidad;
    public bool Autenticado => _estado.Autenticada;
    public string UsuarioId => Sesion?.Codigo ?? string.Empty;
    public string Codigo => UsuarioId;
    public string Rol => Sesion?.Rol ?? string.Empty;
    public Guid Id => Sesion?.UsuarioId ?? Guid.Empty;

    public bool Tiene(string permiso)
    {
        var estado = _estado;
        return estado.Autenticada && estado.Identidad?.Permisos.Contains(permiso, StringComparer.OrdinalIgnoreCase) == true;
    }

    internal SesionDto? SesionAutenticada(long version)
    {
        var estado = _estado;
        return estado.Version == version && estado.Autenticada ? estado.Identidad : null;
    }

    internal bool ConfirmarConSesion(long version, Action confirmar)
    {
        lock (_sincronizacion)
        {
            if (SesionAutenticada(version) is null) return false;
            confirmar();
            return true;
        }
    }

    public void Iniciar(SesionDto sesion)
    {
        var contextoUi = AdaptadorUiAvalonia.CapturarContextoUiSiActivo();
        lock (_sincronizacion)
            _estado = new(sesion, _estado.Version + 1, false, contextoUi);
        NotificarIdentidad();
    }

    public void Cerrar()
    {
        lock (_sincronizacion)
            _estado = new(null, _estado.Version + 1, false, null);
        NotificarIdentidad();
    }

    internal void Bloquear()
    {
        lock (_sincronizacion)
        {
            if (!_estado.Autenticada) return;
            _estado = _estado with { Bloqueada = true, Version = _estado.Version + 1 };
        }
        NotificarIdentidad();
    }

    internal void Revocar(long version)
    {
        EstadoSesion anterior;
        lock (_sincronizacion)
        {
            anterior = _estado;
            if (anterior.Version != version || !anterior.Autenticada) return;
            _estado = new(null, version + 1, false, null);
        }

        AdaptadorUiAvalonia.EjecutarEnContextoOActual(anterior.ContextoUi, () =>
        {
            if (Version != version + 1) return;
            NotificarIdentidad();
            Revocada?.Invoke();
        });
    }

    private void NotificarIdentidad()
    {
        OnPropertyChanged(nameof(Sesion));
        OnPropertyChanged(nameof(Version));
        OnPropertyChanged(nameof(Autenticado));
        OnPropertyChanged(nameof(UsuarioId));
        OnPropertyChanged(nameof(Codigo));
        OnPropertyChanged(nameof(Rol));
    }
}
