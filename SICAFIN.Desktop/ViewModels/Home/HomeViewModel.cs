using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Home;

/// <summary>
/// Portada del sistema (equivale al home de bienvenida de Mifos):
/// saludo al usuario, estado del turno de caja, mora resumida y accesos rápidos.
/// Solo lectura de consultas existentes; la navegación usa rutas registradas.
/// </summary>
public sealed partial class HomeViewModel : ViewModelBase, IBusyState
{
    private readonly IMediator _mediador = null!;
    private NavigationStore? _navigationStore;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBusy))]
    private bool _ocupado;

    public bool IsBusy => Ocupado;

    [ObservableProperty]
    private string _busyMessage = "Cargando portada...";

    [ObservableProperty]
    private string _nombreUsuario = string.Empty;

    [ObservableProperty]
    private string _rolUsuario = string.Empty;

    [ObservableProperty]
    private string _fechaActual = string.Empty;

    [ObservableProperty]
    private TurnoCajaDto? _turnoActivo;

    [ObservableProperty]
    private int _creditosEnMora;

    [ObservableProperty]
    private int _totalSocios;

    public string Saludo => string.IsNullOrWhiteSpace(NombreUsuario)
        ? "Bienvenido a SICAFIN"
        : $"Bienvenido, {NombreUsuario}";

    public string TurnoTexto => TurnoActivo is null
        ? "Sin turno de caja abierto"
        : $"Turno abierto · {TurnoActivo.AbiertoPor}";

    public string TurnoBadgeKind => TurnoActivo is null ? "active" : "success";

    public string TurnoKpi => TurnoActivo is null ? "Cerrado" : "Abierto";

    public string TurnoKpiDetalle => TurnoActivo is null
        ? "Abra un turno para operar"
        : $"{TurnoActivo.AbiertoPor}";

    public string MoraTexto => CreditosEnMora == 0
        ? "Cartera al día, sin mora registrada"
        : $"{CreditosEnMora} crédito(s) en mora";

    public string MoraBadgeKind => CreditosEnMora == 0 ? "success" : "error";

    public HomeViewModel(IMediator mediador)
    {
        _mediador = mediador;
        var cultura = new System.Globalization.CultureInfo("es-ES");
        var hoy = DateTime.Now.ToString("dd 'de' MMMM, yyyy", cultura);
        var mes = DateTime.Now.ToString("MMMM", cultura);
        FechaActual = hoy.Replace(mes, char.ToUpperInvariant(mes[0]) + mes.Substring(1), StringComparison.Ordinal);
        if (_mediador != null)
        {
            _ = CargarAsync(CancellationToken.None);
        }
    }

    public HomeViewModel() : this(
        App.Servicios != null ? App.Servicios.GetService<IMediator>()! : null!) { }

    public void SetNavigationStore(NavigationStore navigationStore)
    {
        _navigationStore = navigationStore;
    }

    public void Inicializar(string nombreUsuario, string rolUsuario)
    {
        NombreUsuario = nombreUsuario;
        RolUsuario = rolUsuario;
        OnPropertyChanged(nameof(Saludo));
    }

    partial void OnNombreUsuarioChanged(string value) => OnPropertyChanged(nameof(Saludo));
    partial void OnTurnoActivoChanged(TurnoCajaDto? value)
    {
        OnPropertyChanged(nameof(TurnoTexto));
        OnPropertyChanged(nameof(TurnoBadgeKind));
    }
    partial void OnCreditosEnMoraChanged(int value)
    {
        OnPropertyChanged(nameof(MoraTexto));
        OnPropertyChanged(nameof(MoraBadgeKind));
    }

    [RelayCommand]
    private void IrVentanilla() => _navigationStore?.SolicitarNavegacion("TurnoCaja");

    [RelayCommand]
    private void IrCobro() => _navigationStore?.SolicitarNavegacion("CobroCredito");

    [RelayCommand]
    private void IrSolicitud() => _navigationStore?.SolicitarNavegacion("SolicitudCredito");

    [RelayCommand]
    private void IrAperturaAhorro() => _navigationStore?.SolicitarNavegacion("AperturaAhorro");

    [RelayCommand]
    private void IrReportes() => _navigationStore?.SolicitarNavegacion("Reportes");

    [RelayCommand]
    private void IrCartera() => _navigationStore?.SolicitarNavegacion("CarteraCredito");

    [RelayCommand]
    private async Task RecargarAsync(CancellationToken ct)
    {
        await CargarAsync(ct);
    }

    private async Task CargarAsync(CancellationToken ct)
    {
        try
        {
            Ocupado = true;
            var turnos = await _mediador.Send(new ListarTurnos(SoloAbiertos: true), ct);
            if (turnos.EsExitoso)
                TurnoActivo = turnos.Valor.FirstOrDefault(x => x.Estado == "Abierto");

            var mora = await _mediador.Send(new ListarCarteraVencida(), ct);
            if (mora.EsExitoso)
                CreditosEnMora = mora.Valor.Count;

            var socios = await _mediador.Send(new ListarClientes(TamanoPagina: 1), ct);
            if (socios.EsExitoso)
                TotalSocios = socios.Valor.Total;
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore?.ShowError(ex.Message);
        }
        finally
        {
            Ocupado = false;
        }
    }
}
