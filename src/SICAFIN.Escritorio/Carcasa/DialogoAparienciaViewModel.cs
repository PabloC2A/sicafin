using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio;

/// <summary>Modelo de vista del diálogo para elegir el tema visual local (claro, oscuro o del sistema).</summary>
public sealed partial class DialogoAparienciaViewModel : ObservableObject
{
    private readonly IServicioApariencia _apariencia;
    private readonly Action _cerrar;

    /// <summary>Inicializa el diálogo conectado al servicio local de apariencia.</summary>
    public DialogoAparienciaViewModel(IServicioApariencia apariencia, Action cerrar)
    {
        ArgumentNullException.ThrowIfNull(apariencia);
        ArgumentNullException.ThrowIfNull(cerrar);

        _apariencia = apariencia;
        _cerrar = cerrar;
    }

    /// <summary>Indica si el tema claro institucional está activo.</summary>
    public bool EsClaro
    {
        get => _apariencia.Modo == ModoApariencia.Claro;
        set
        {
            if (value)
            {
                Seleccionar(ModoApariencia.Claro);
            }
        }
    }

    /// <summary>Indica si el tema oscuro institucional está activo.</summary>
    public bool EsOscuro
    {
        get => _apariencia.Modo == ModoApariencia.Oscuro;
        set
        {
            if (value)
            {
                Seleccionar(ModoApariencia.Oscuro);
            }
        }
    }

    /// <summary>Indica si la aplicación sigue el modo claro u oscuro de Windows.</summary>
    public bool EsSistema
    {
        get => _apariencia.Modo == ModoApariencia.Sistema;
        set
        {
            if (value)
            {
                Seleccionar(ModoApariencia.Sistema);
            }
        }
    }

    /// <summary>Advertencia legible cuando falla el guardado local de la preferencia.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TieneAdvertenciaGuardado))]
    public partial string AdvertenciaGuardado { get; private set; } = string.Empty;

    /// <summary>Indica si existe una advertencia de guardado visible.</summary>
    public bool TieneAdvertenciaGuardado => AdvertenciaGuardado.Length > 0;

    /// <summary>Actualiza la selección visible al abrir el diálogo.</summary>
    public void Sincronizar()
    {
        AdvertenciaGuardado = string.Empty;
        NotificarSeleccion();
    }

    [RelayCommand]
    private void Cerrar() => _cerrar();

    private void Seleccionar(ModoApariencia modo)
    {
        if (_apariencia.Modo == modo)
        {
            return;
        }

        AdvertenciaGuardado = _apariencia.EstablecerModo(modo) ?? string.Empty;
        NotificarSeleccion();
    }

    private void NotificarSeleccion()
    {
        OnPropertyChanged(nameof(EsClaro));
        OnPropertyChanged(nameof(EsOscuro));
        OnPropertyChanged(nameof(EsSistema));
    }
}
