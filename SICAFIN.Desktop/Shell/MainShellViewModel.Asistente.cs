using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Desktop.Navigation.Routes;

namespace SICAFIN.Desktop.Shell;

public sealed partial class MainShellViewModel
{
    public SICAFIN.Desktop.Services.GuideProgressService GuideProgress { get; }

    private string? _rutaGuia;
    private bool _abrirGuiaContextual;
    public string? RutaGuiaActual => CurrentViewModel is not null && _rutaGuia is { } ruta && PuedeAbrirGuia(ruta) ? ruta : null;
    public bool SugerenciasGuiaActivas => GuideProgress.SugerenciasActivas;
    public bool MostrarSugerenciaGuia => !AsistenteAbierto && !IsModalOpen && !IsBusy && !HayNotificacionAbierta
        && RutaGuiaActual is { } ruta && GuideProgress.PuedeSugerir(Rutas.PantallaParaGuia(ruta));

    public bool PuedeAbrirGuia(string ruta) => !_disposed && !SesionBloqueada && PuedeNavegarA(ruta);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MostrarSugerenciaGuia))]
    private bool _asistenteAbierto;

    [RelayCommand]
    private void AbrirAsistente()
    {
        if (!_disposed && _sesion.Autenticado && !SesionBloqueada && !IsModalOpen && !IsBusy && !HayNotificacionAbierta)
        {
            _abrirGuiaContextual = false;
            AsistenteAbierto = true;
        }
    }

    [RelayCommand]
    private void AbrirGuiaSugerida()
    {
        if (!MostrarSugerenciaGuia) return;
        DescartarSugerenciaGuia();
        _abrirGuiaContextual = true;
        AsistenteAbierto = true;
    }

    internal bool TomarAperturaContextual()
    {
        var contextual = _abrirGuiaContextual;
        _abrirGuiaContextual = false;
        return contextual;
    }

    internal void ConfigurarSugerenciasGuia(bool activar)
    {
        if (_disposed || !_sesion.Autenticado || SesionBloqueada || SugerenciasGuiaActivas == activar) return;
        GuideProgress.ConfigurarSugerencias(activar);
        OnPropertyChanged(nameof(SugerenciasGuiaActivas));
        OnPropertyChanged(nameof(MostrarSugerenciaGuia));
    }

    [RelayCommand]
    private void DescartarSugerenciaGuia()
    {
        if (RutaGuiaActual is not { } ruta) return;
        GuideProgress.DescartarSugerencia(Rutas.PantallaParaGuia(ruta));
        OnPropertyChanged(nameof(MostrarSugerenciaGuia));
    }
}
