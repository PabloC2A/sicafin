using CommunityToolkit.Mvvm.Input;

namespace SICAFIN.Desktop.ViewModels.Inicio;

public sealed partial class InicioViewModel
{
    [RelayCommand]
    private void AbrirDatosAltas() => AbrirDetalle(SerieInicio.Altas, VerSocios);

    [RelayCommand]
    private void AbrirDatosDesembolsos() => AbrirDetalle(SerieInicio.Desembolsos, VerResumen);

    [RelayCommand]
    private void AbrirDatosFlujo() => AbrirDetalle(SerieInicio.Flujo, VerFlujo && MostrarFlujo);

    private void AbrirDetalle(SerieInicio serie, bool visible)
    {
        if (visible && !IsBusy && _sesion.Autenticado && !TokenVida.IsCancellationRequested && !_navigationStore.IsModalOpen)
            _navigationStore.ShowModal(new DetalleGraficoInicioViewModel(_navigationStore, this, serie));
    }

    private void CerrarDetalle()
    {
        if (_navigationStore.CurrentModalViewModel is DetalleGraficoInicioViewModel detalle && detalle.PerteneceA(this))
            _navigationStore.CloseModal();
    }
}
