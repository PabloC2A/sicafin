using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Configuracion.Cajas;

public sealed partial class ConfiguracionCajasViewModel : ViewModelBase
{
    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly NavigationStore _navigationStore;

    [ObservableProperty] private string? _error;
    [ObservableProperty] private string? _aviso;
    [ObservableProperty] private bool _mostrarFormulario;

    public ObservableCollection<CajaDto> Cajas { get; } = [];
    [ObservableProperty] private CajaDto? _cajaSeleccionada;
    [ObservableProperty] private string _nombreNuevaCaja = string.Empty;
    [ObservableProperty] private string? _descripcionNuevaCaja;
    [ObservableProperty] private Guid _sucursalId;

    public ConfiguracionCajasViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore)
    {
        BusyMessage = "Cargando terminales de caja...";
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
        IniciarCarga(CargarCajasAsync, _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand]
    private async Task CargarCajasAsync(CancellationToken ct)
    {
        Error = null;
        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new ListarCajas(), ct);
            if (!r.EsExitoso) { Error = MensajesError.Unir(r.Errores); return; }
            Cajas.Clear();
            foreach (var c in r.Valor) Cajas.Add(c);
            Aviso = Cajas.Count == 0 ? "No hay terminales registradas." : null;
        }, ex => Error = _navigationStore.RegistrarErrorInesperado(ex));
    }

    [RelayCommand]
    private void AbrirFormulario() { NombreNuevaCaja = string.Empty; DescripcionNuevaCaja = null; Error = null; Aviso = null; MostrarFormulario = true; }

    [RelayCommand]
    private void CerrarFormulario() { MostrarFormulario = false; Error = null; }

    [RelayCommand]
    private async Task CrearCajaAsync(CancellationToken ct)
    {
        Error = null; Aviso = null;
        if (string.IsNullOrWhiteSpace(NombreNuevaCaja)) { Error = "El nombre de la caja es obligatorio."; return; }
        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new CrearCaja(NombreNuevaCaja, SucursalId, _sesion.UsuarioId, DescripcionNuevaCaja), ct);
            if (!r.EsExitoso) { Error = MensajesError.Unir(r.Errores); return; }
            Aviso = $"Terminal registrada correctamente.";
            MostrarFormulario = false;
            await CargarCajasAsync(ct);
        }, ex => Error = _navigationStore.RegistrarErrorInesperado(ex), mensaje: "Registrando terminal de caja...");
    }

    [RelayCommand]
    private async Task DesactivarCajaAsync(CancellationToken ct)
    {
        Error = null; Aviso = null;
        if (CajaSeleccionada is null) { Error = "Seleccione una caja para desactivar."; return; }
        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new DesactivarCaja(CajaSeleccionada.Id, _sesion.UsuarioId), ct);
            if (!r.EsExitoso) { Error = MensajesError.Unir(r.Errores); return; }
            Aviso = "Terminal desactivada correctamente.";
            CajaSeleccionada = null;
            await CargarCajasAsync(ct);
        }, ex => Error = _navigationStore.RegistrarErrorInesperado(ex), mensaje: "Desactivando terminal...");
    }
}
