using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Common;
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
public sealed partial class HomeViewModel : ViewModelBase
{
    private readonly IMediator _mediador;
    private readonly NavigationStore _navigationStore;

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

    public HomeViewModel(IMediator mediador, NavigationStore navigationStore, IFechaOperativa fecha)
    {
        BusyMessage = "Cargando portada...";
        _navigationStore = navigationStore;
        _mediador = mediador;
        FechaActual = FormatoFecha.Larga(fecha.Hoy);
        IniciarCarga(CargarAsync, _navigationStore.MostrarErrorInesperado);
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
    private void IrVentanilla() => _navigationStore.SolicitarNavegacion(Rutas.TurnoCaja);

    [RelayCommand]
    private void IrCobro() => _navigationStore.SolicitarNavegacion(Rutas.CobroCredito);

    [RelayCommand]
    private void IrSolicitud() => _navigationStore.SolicitarNavegacion(Rutas.SolicitudCredito);

    [RelayCommand]
    private void IrAperturaAhorro() => _navigationStore.SolicitarNavegacion(Rutas.AperturaAhorro);

    [RelayCommand]
    private void IrReportes() => _navigationStore.SolicitarNavegacion(Rutas.Reportes);

    [RelayCommand]
    private void IrCartera() => _navigationStore.SolicitarNavegacion(Rutas.CarteraCredito);

    [RelayCommand]
    private async Task RecargarAsync(CancellationToken ct)
    {
        await CargarAsync(ct);
    }

    private async Task CargarAsync(CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {
            var turnos = await _mediador.Send(new ObtenerTurnoDelOperador(), ct);
            if (turnos.EsExitoso)
                TurnoActivo = turnos.Valor;

            var mora = await _mediador.Send(new ListarCarteraVencida(), ct);
            if (mora.EsExitoso)
                CreditosEnMora = mora.Valor.Count;

            var socios = await _mediador.Send(new ListarClientes(TamanoPagina: 1), ct);
            if (socios.EsExitoso)
                TotalSocios = socios.Valor.Total;
        }, _navigationStore.MostrarErrorInesperado);
    }
}
