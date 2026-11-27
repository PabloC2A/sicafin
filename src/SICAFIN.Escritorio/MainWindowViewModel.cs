using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio;

/// <summary>
/// Estado de la ventana principal: menú del catálogo, pantalla activa y estado de captura; sin
/// lógica de negocio (U-00 CA-6, U-01 CA-12, CA-13).
/// </summary>
public sealed partial class MainWindowViewModel : ObservableObject, IDisposable
{
    private readonly CanalServicio? _canal;
    private int _liberado;

    /// <summary>Constructor sin argumentos para compatibilidad de pruebas visuales de arranque.</summary>
    public MainWindowViewModel()
    {
        Pantallas = [];
    }

    /// <summary>Inicializa el modelo principal con el catálogo de pantallas y el canal gRPC.</summary>
    public MainWindowViewModel(CatalogoPantallas catalogo, CanalServicio canal)
    {
        ArgumentNullException.ThrowIfNull(catalogo);
        ArgumentNullException.ThrowIfNull(canal);

        Pantallas = catalogo.Pantallas;
        _canal = canal;
        _canal.EstadoCambiado += ActualizarEstadoCanal;
        AplicarEstado(_canal.ObtenerEstadoActual());
    }

    /// <summary>Pantallas descubiertas para el menú lateral.</summary>
    public IReadOnlyList<IPantalla> Pantallas { get; }

    /// <summary>Título de la ventana.</summary>
    [ObservableProperty]
    public partial string Titulo { get; set; } = "SICAFIN";

    /// <summary>Pantalla actualmente desplegada en la región de contenido.</summary>
    [ObservableProperty]
    public partial IPantalla? PantallaActiva { get; set; }

    /// <summary>Estado operativo visible (por ejemplo «Verificación pendiente»).</summary>
    [ObservableProperty]
    public partial string? MensajeEstado { get; set; }

    /// <summary>Indica si la región de captura está habilitada para nuevas operaciones.</summary>
    [ObservableProperty]
    public partial bool CapturaHabilitada { get; set; } = true;

    /// <summary>Desuscribe los eventos del canal para evitar fugas y actualizaciones tras el cierre.</summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _liberado, 1) != 0)
        {
            return;
        }

        if (_canal is not null)
        {
            _canal.EstadoCambiado -= ActualizarEstadoCanal;
        }
    }

    /// <summary>Activa la pantalla seleccionada en la región de contenido.</summary>
    [RelayCommand]
    private void AbrirPantalla(IPantalla? pantalla)
    {
        if (pantalla is not null)
        {
            PantallaActiva = pantalla;
        }
    }

    private void ActualizarEstadoCanal()
    {
        if (_canal is null || Volatile.Read(ref _liberado) != 0)
        {
            return;
        }

        var estado = _canal.ObtenerEstadoActual();
        if (Dispatcher.UIThread.CheckAccess())
        {
            AplicarEstado(estado);
            return;
        }

        Dispatcher.UIThread.Post(() =>
        {
            if (Volatile.Read(ref _liberado) == 0 && _canal is not null)
            {
                AplicarEstado(_canal.ObtenerEstadoActual());
            }
        });
    }

    private void AplicarEstado(EstadoCanalServicio estado)
    {
        MensajeEstado = estado.MensajeEstado;
        CapturaHabilitada = estado.PuedeIniciarNuevaCaptura;
    }
}
