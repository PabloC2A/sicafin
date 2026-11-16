using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.Input;

namespace SICAFIN.Desktop.ViewModels.Socios;

public sealed partial class SocioFichaViewModel
{
    private HistorialSocioPresenter? _historial;
    public HistorialSocioPresenter Historial
    {
        get
        {
            if (_historial is not null) return _historial;
            _historial = new HistorialSocioPresenter(_mediador, _navigationStore, () => Detalle?.Id, () => TokenFicha, _sesion);
            _historial.PropertyChanged += (_, cambio) => OnPropertyChanged(cambio.PropertyName);
            return _historial;
        }
    }

    // Mantiene el contrato de bindings de la ficha; el estado pertenece a la pestaña.
    public DateTime? HistorialDesde { get => Historial.HistorialDesde; set => Historial.HistorialDesde = value; }
    public DateTime? HistorialHasta { get => Historial.HistorialHasta; set => Historial.HistorialHasta = value; }
    public string? ErrorHistorial => Historial.ErrorHistorial;
    public bool MostrarPaginacionHistorial => Historial.MostrarPaginacionHistorial;
    public bool PuedeConsultarHistorial => Historial.PuedeConsultarHistorial;
    public bool HayHistorialAnterior => Historial.HayHistorialAnterior;
    public bool HayHistorialSiguiente => Historial.HayHistorialSiguiente;
    public string ResumenPaginaHistorial => Historial.ResumenPaginaHistorial;
    public ObservableCollection<ActividadSocioFila> ActividadSocio => Historial.ActividadSocio;
    public IAsyncRelayCommand ConsultarHistorialCommand => Historial.ConsultarHistorialCommand;
    public IAsyncRelayCommand TodoHistorialCommand => Historial.TodoHistorialCommand;
    public IAsyncRelayCommand LimpiarHistorialCommand => Historial.LimpiarHistorialCommand;
    public IAsyncRelayCommand HistorialAnteriorCommand => Historial.HistorialAnteriorCommand;
    public IAsyncRelayCommand HistorialSiguienteCommand => Historial.HistorialSiguienteCommand;

    partial void OnSelectedTabIndexChanged(int value)
    {
        if (value == 6) _ = Historial.CargarHistorialAsync();
    }
}
