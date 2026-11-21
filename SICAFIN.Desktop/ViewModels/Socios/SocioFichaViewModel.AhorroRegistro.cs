using CommunityToolkit.Mvvm.Input;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Desktop.ViewModels.Socios;
public sealed partial class SocioFichaViewModel
{
    public bool TieneAhorroPreparado => Detalle is not null && _navigationStore.ObtenerAhorroRegistro(_sesion.UsuarioId, Detalle.Id).HasValue;
    public bool PuedeCompletarAhorro => TieneAhorroPreparado && Detalle?.EstaActivo == true && _sesion.Tiene(Permisos.AhorrosOperar);
    [RelayCommand]
    private void CompletarAhorro()
    {
        if (!PuedeCompletarAhorro || Detalle is null) return;
        var producto = _navigationStore.ObtenerAhorroRegistro(_sesion.UsuarioId, Detalle.Id);
        if (producto.HasValue) _navigationStore.SolicitarNavegacion(Rutas.AperturaAhorro, new AhorroRegistroContext(Detalle.AOperativo(), producto.Value));
    }
}
