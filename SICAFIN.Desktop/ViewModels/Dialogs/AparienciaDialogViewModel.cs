using CommunityToolkit.Mvvm.Input;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Dialogs;

public sealed class AparienciaDialogViewModel : ViewModelBase
{
    private readonly IServicioApariencia apariencia;
    private string advertenciaGuardado = string.Empty;
    public AparienciaDialogViewModel(NavigationStore navigation, IServicioApariencia apariencia)
    {
        this.apariencia = apariencia;
        CerrarCommand = new RelayCommand(navigation.CloseModal);
    }

    public bool EsClaro { get => apariencia.Modo == ModoApariencia.Light; set { if (value) Seleccionar(ModoApariencia.Light); } }
    public bool EsOscuro { get => apariencia.Modo == ModoApariencia.Dark; set { if (value) Seleccionar(ModoApariencia.Dark); } }
    public bool EsSistema { get => apariencia.Modo == ModoApariencia.System; set { if (value) Seleccionar(ModoApariencia.System); } }
    public string AdvertenciaGuardado => advertenciaGuardado;
    public bool TieneAdvertenciaGuardado => advertenciaGuardado.Length > 0;
    public IRelayCommand CerrarCommand { get; }

    private void Seleccionar(ModoApariencia modo)
    {
        if (apariencia.Modo == modo) return;
        advertenciaGuardado = apariencia.EstablecerModo(modo) ?? string.Empty;
        OnPropertyChanged(nameof(EsClaro));
        OnPropertyChanged(nameof(EsOscuro));
        OnPropertyChanged(nameof(EsSistema));
        OnPropertyChanged(nameof(AdvertenciaGuardado));
        OnPropertyChanged(nameof(TieneAdvertenciaGuardado));
    }
}
