using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Escritorio.Controles.Dialogos;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Pantallas;

namespace SICAFIN.Escritorio;

public sealed partial class MainWindowViewModel
{
    private ContextoSesionCliente? _contextoBusquedaGlobal;

    [ObservableProperty]
    public partial BusquedaGlobalViewModel? BusquedaGlobal { get; private set; }

    [ObservableProperty]
    public partial bool MostrarBusquedaGlobal { get; private set; }

    [RelayCommand]
    private void AbrirBusquedaGlobal(bool? carcasaHabilitada)
    {
        if (!EstaAutenticado || SesionBloqueada || carcasaHabilitada == false || _canal is null || _contextoBusquedaGlobal is null)
        {
            return;
        }

        CerrarBusquedaGlobal();
        BusquedaGlobal = new BusquedaGlobalViewModel(_canal, _contextoBusquedaGlobal, Pantallas,
            resultado => ElegirBusquedaGlobalCommand.Execute(resultado), CerrarBusquedaGlobal);
        MostrarBusquedaGlobal = true;
    }

    [RelayCommand]
    private void CerrarBusquedaGlobal()
    {
        MostrarBusquedaGlobal = false;
        BusquedaGlobal?.Dispose();
        BusquedaGlobal = null;
    }

    [RelayCommand]
    private async Task ElegirBusquedaGlobalAsync(ResultadoBusquedaGlobal? resultado)
    {
        if (!EstaAutenticado || SesionBloqueada || _contextoBusquedaGlobal is null || resultado is null ||
            BusquedaGlobal is null || !BusquedaGlobal.Resultados.Contains(resultado))
        {
            return;
        }

        if (resultado.Pantalla is { } pantalla && Pantallas.Contains(pantalla) &&
            RegistroDescriptoresPantallas.PuedeAcceder(pantalla, _contextoBusquedaGlobal))
        {
            CerrarBusquedaGlobal();
            AbrirPantalla(pantalla);
        }
        else if (resultado.Socio is { } socio)
        {
            var destino = Pantallas.OfType<PantallaFichaSocioViewModel>().FirstOrDefault();
            if (destino is null || !RegistroDescriptoresPantallas.PuedeAcceder(destino, _contextoBusquedaGlobal))
            {
                return;
            }
            CerrarBusquedaGlobal();
            await NavegarSocios(DestinoSocios.Ficha, socio);
        }
        else if (resultado.Credito is { } credito &&
                 Pantallas.OfType<PantallaListadoCreditoViewModel>().FirstOrDefault() is { } listado &&
                 RegistroDescriptoresPantallas.PuedeAcceder(listado, _contextoBusquedaGlobal))
        {
            CerrarBusquedaGlobal();
            listado.TipoSeleccionado = 0;
            listado.EstadoSeleccionado = EstadoListadoCredito.Creditos[^1];
            var mismaBusqueda = string.Equals(listado.Busqueda.Trim(), credito.NumeroOperacion.Trim(), StringComparison.Ordinal);
            listado.Busqueda = credito.NumeroOperacion;
            AbrirPantalla(listado);
            if (mismaBusqueda)
            {
                listado.BuscarCommand.Execute(null);
            }
        }
        else if (resultado.Cuenta is { } cuenta &&
                 Pantallas.OfType<PantallaAperturaAhorroViewModel>().FirstOrDefault() is { } apertura &&
                 RegistroDescriptoresPantallas.PuedeAcceder(apertura, _contextoBusquedaGlobal))
        {
            CerrarBusquedaGlobal();
            apertura.AplicarCuentaDesdeBusqueda(cuenta);
            AbrirPantalla(apertura);
        }
    }
}
