using System;
using System.ComponentModel;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.Presentation.Lifecycle;

/// <summary>Observa la sesión solo mientras la pantalla está activa; detecta también cambios mientras estuvo fuera.</summary>
public sealed class ObservadorSesion
{
    private readonly SesionActual _sesion;
    private readonly Action _alCambiar;
    private long _version;
    private bool _activo;

    public ObservadorSesion(SesionActual sesion, Action alCambiar)
    {
        ArgumentNullException.ThrowIfNull(sesion);
        ArgumentNullException.ThrowIfNull(alCambiar);
        _sesion = sesion;
        _alCambiar = alCambiar;
        _version = sesion.Version;
    }

    public void Iniciar()
    {
        if (!_activo)
        {
            _sesion.PropertyChanged += AlCambiarPropiedad;
            _activo = true;
        }
        RevisarVersion();
    }

    public void Detener()
    {
        if (!_activo) return;
        _sesion.PropertyChanged -= AlCambiarPropiedad;
        _activo = false;
    }

    private void AlCambiarPropiedad(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SesionActual.Version)) RevisarVersion();
    }

    private void RevisarVersion()
    {
        if (_version == _sesion.Version) return;
        _version = _sesion.Version;
        _alCambiar();
    }
}
