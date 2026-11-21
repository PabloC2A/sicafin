using System.Collections.ObjectModel;
using Avalonia.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Dialogs;

public sealed partial class ElementoAtajoTeclado : ObservableObject
{
    public string Accion { get; }
    public string Titulo { get; }
    [ObservableProperty] private string _gesto;
    public ElementoAtajoTeclado(string accion, string titulo, string gesto) { Accion = accion; Titulo = titulo; _gesto = gesto; }
}

public sealed partial class AtajosTecladoDialogViewModel : ViewModelBase
{
    private readonly IServicioAtajosTeclado servicio;
    private readonly NavigationStore navegacion;
    public ObservableCollection<ElementoAtajoTeclado> Elementos { get; } = [];
    public string AyudaAtajos => servicio.TextoAyuda;
    [ObservableProperty] private bool _enterAvanza;
    [ObservableProperty] private string _mensaje = string.Empty;
    [ObservableProperty] private ElementoAtajoTeclado? _elementoEnCaptura;
    public AtajosTecladoDialogViewModel(NavigationStore navegacion, IServicioAtajosTeclado servicio)
    {
        this.navegacion = navegacion; this.servicio = servicio; EnterAvanza = servicio.EnterAvanza;
        foreach (var (action,title) in new[] { ("Search","Búsqueda global"), ("Socios","Consultar socios"), ("Caja","Ventanilla"), ("Cobro","Cobrar cuota"), ("Help","Teclado y atajos") })
            Elementos.Add(new(action,title,servicio.Mostrar(servicio.Atajos[action])));
    }
    [RelayCommand] private void Capturar(ElementoAtajoTeclado elemento) { ElementoEnCaptura = elemento; Mensaje = "Pulsa la combinación para " + elemento.Titulo + ". Escape cancela la captura."; }
    public void CapturarGesto(Key key, KeyModifiers modifiers)
    {
        if (ElementoEnCaptura is null) return;
        if (key == Key.Escape) { ElementoEnCaptura = null; Mensaje = string.Empty; return; }
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin) return;
        ElementoEnCaptura.Gesto = servicio.Mostrar(new KeyGesture(key, modifiers).ToString()); ElementoEnCaptura = null;
        Mensaje = "Combinación capturada. Guarda para aplicar; se comprobarán los conflictos.";
    }
    [RelayCommand] private void Guardar()
    {
        ElementoEnCaptura = null;
        var error = servicio.Guardar(Elementos.ToDictionary(i => i.Accion, i => i.Gesto), EnterAvanza);
        Mensaje = error ?? "Preferencias guardadas en este equipo.";
    }
    [RelayCommand] private void Restaurar()
    {
        foreach(var elemento in Elementos) elemento.Gesto = servicio.Mostrar(ServicioAtajosTeclado.Predeterminados[elemento.Accion]);
        EnterAvanza = false; ElementoEnCaptura = null; Mensaje = "Valores predeterminados restaurados. Guarda para aplicarlos.";
    }
    [RelayCommand] private void Cerrar() => navegacion.CloseModal();
}
