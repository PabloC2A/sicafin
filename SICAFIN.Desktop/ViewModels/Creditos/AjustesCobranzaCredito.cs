using SICAFIN.Application.Creditos.Dtos;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.Shell;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Desktop.ViewModels.Creditos;

internal static class AjustesCobranzaCredito
{
    public static bool PuedeRevisar(CreditoDto? credito, SesionActual sesion) =>
        credito is not null && (credito.EstaActivo || credito.Estado == nameof(EstadoCredito.Pagado))
        && PermisosPorRuta.PuedeNavegar(Rutas.AjustesCobranzaCredito, sesion.Tiene);
}
