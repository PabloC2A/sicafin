using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Configuracion.Cajas;

public sealed partial class ConfiguracionCajasViewModel : ViewModelBase, IBusyState
{
    private readonly IMediator _mediador = null!;
    private readonly SesionActual _sesion = null!;
    private NavigationStore? _navigationStore;

    [ObservableProperty] private bool _ocupado;
    [ObservableProperty] private string _mensajeCarga = "Cargando terminales de caja...";
    [ObservableProperty] private string? _error;
    [ObservableProperty] private string? _aviso;
    [ObservableProperty] private bool _mostrarFormulario;
    public bool IsBusy => Ocupado;
    public string BusyMessage => MensajeCarga;

    public ObservableCollection<CajaDto> Cajas { get; } = [];
    [ObservableProperty] private CajaDto? _cajaSeleccionada;
    [ObservableProperty] private string _nombreNuevaCaja = string.Empty;
    [ObservableProperty] private string? _descripcionNuevaCaja;
    [ObservableProperty] private Guid _sucursalId;

    public ConfiguracionCajasViewModel(IMediator mediador, SesionActual sesion)
    {
        _mediador = mediador;
        _sesion = sesion;
        if (_mediador != null)
            _ = CargarCajasAsync(CancellationToken.None);
    }

    public ConfiguracionCajasViewModel() : this(
        App.Servicios?.GetService<IMediator>()!,
        App.Servicios?.GetService<SesionActual>()!) { }

    public void SetNavigationStore(NavigationStore ns) => _navigationStore = ns;

    [RelayCommand]
    private async Task CargarCajasAsync(CancellationToken ct)
    {
        Error = null;
        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new ListarCajas(), ct);
            if (!r.EsExitoso) { Error = string.Join(" ", r.Errores.Select(e => e.Mensaje)); return; }
            Cajas.Clear();
            foreach (var c in r.Valor) Cajas.Add(c);
            Aviso = Cajas.Count == 0 ? "No hay terminales registradas." : null;
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
        finally { Ocupado = false; }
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
        try
        {
            Ocupado = true;
            MensajeCarga = "Registrando terminal de caja...";
            var r = await _mediador.Send(new CrearCaja(NombreNuevaCaja, SucursalId, _sesion.UsuarioId, DescripcionNuevaCaja), ct);
            if (!r.EsExitoso) { Error = string.Join(" ", r.Errores.Select(e => e.Mensaje)); return; }
            Aviso = $"Terminal registrada correctamente.";
            MostrarFormulario = false;
            await CargarCajasAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
        finally { Ocupado = false; }
    }

    [RelayCommand]
    private async Task DesactivarCajaAsync(CancellationToken ct)
    {
        Error = null; Aviso = null;
        if (CajaSeleccionada is null) { Error = "Seleccione una caja para desactivar."; return; }
        try
        {
            Ocupado = true;
            MensajeCarga = "Desactivando terminal...";
            var r = await _mediador.Send(new DesactivarCaja(CajaSeleccionada.Id, _sesion.UsuarioId), ct);
            if (!r.EsExitoso) { Error = string.Join(" ", r.Errores.Select(e => e.Mensaje)); return; }
            Aviso = "Terminal desactivada correctamente.";
            CajaSeleccionada = null;
            await CargarCajasAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
        finally { Ocupado = false; }
    }
}
