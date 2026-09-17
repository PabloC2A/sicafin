using System;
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

namespace SICAFIN.Desktop.ViewModels.Ventanilla;

/// <summary>
/// Tablero de ventanilla: estado del turno abierto, movimientos del día
/// y registro de entradas/salidas/ajustes de efectivo.
/// </summary>
public sealed partial class VentanillaViewModel : ViewModelBase, IBusyState
{
    private readonly IMediator _mediador = null!;
    private readonly SesionActual _sesion = null!;
    private NavigationStore? _navigationStore;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBusy))]
    private bool _ocupado;

    public bool IsBusy => Ocupado;

    [ObservableProperty]
    private string _busyMessage = "Cargando ventanilla...";

    [ObservableProperty]
    private TurnoCajaDto? _turnoAbierto;

    [ObservableProperty]
    private string _tipoMovimiento = "Entrada";

    [ObservableProperty]
    private decimal? _montoMovimiento;

    [ObservableProperty]
    private string? _descripcionMovimiento;

    public ObservableCollection<MovimientoCajaDto> Movimientos { get; } = [];
    public ObservableCollection<string> TiposMovimiento { get; } = ["Entrada", "Salida", "Ajuste"];

    public bool HayTurnoAbierto => TurnoAbierto is not null;

    public string EstadoTexto => TurnoAbierto is null
        ? "Ventanilla cerrada — abra un turno para operar"
        : $"Turno abierto desde {TurnoAbierto.AperturaEn:dd/MM/yyyy HH:mm} · Saldo $ {TurnoAbierto.SaldoSistema:N2}";

    public VentanillaViewModel(IMediator mediador, SesionActual sesion)
    {
        _mediador = mediador;
        _sesion = sesion;
        _ = CargarAsync(CancellationToken.None);
    }

    public VentanillaViewModel() : this(
        App.Servicios != null ? App.Servicios.GetService<IMediator>()! : null!,
        App.Servicios != null ? App.Servicios.GetService<SesionActual>()! : null!) { }

    public void SetNavigationStore(NavigationStore navigationStore)
    {
        _navigationStore = navigationStore;
    }

    partial void OnTurnoAbiertoChanged(TurnoCajaDto? value)
    {
        Movimientos.Clear();
        if (value != null)
        {
            foreach (var m in value.Movimientos.OrderByDescending(x => x.Fecha))
            {
                Movimientos.Add(m);
            }
        }

        OnPropertyChanged(nameof(HayTurnoAbierto));
        OnPropertyChanged(nameof(EstadoTexto));
    }

    [RelayCommand]
    private async Task RefrescarAsync(CancellationToken ct)
    {
        await CargarAsync(ct);
    }

    [RelayCommand]
    private void IrApertura()
    {
        _navigationStore?.SolicitarNavegacion("AperturaTurno");
    }

    [RelayCommand]
    private void IrArqueo()
    {
        _navigationStore?.SolicitarNavegacion("ArqueoCaja");
    }

    [RelayCommand]
    private void IrHistorial()
    {
        _navigationStore?.SolicitarNavegacion("HistorialTurnos");
    }

    [RelayCommand]
    private async Task RegistrarMovimientoAsync(CancellationToken ct)
    {
        if (TurnoAbierto is null)
        {
            _navigationStore?.ShowError("No hay turno abierto. Abra la ventanilla primero.");
            return;
        }

        if (MontoMovimiento is null or <= 0)
        {
            _navigationStore?.ShowError("El monto debe ser mayor a $ 0.00.");
            return;
        }

        if (TipoMovimiento == "Ajuste" && string.IsNullOrWhiteSpace(DescripcionMovimiento))
        {
            _navigationStore?.ShowError("El ajuste exige descripción firmada obligatoria.");
            return;
        }

        try
        {
            Ocupado = true;
            BusyMessage = "Registrando movimiento...";
            var usuarioId = _sesion?.UsuarioId ?? "admin";
            var r = await _mediador.Send(new RegistrarMovimientoTurno(
                TurnoAbierto.Id, TipoMovimiento, MontoMovimiento.Value, usuarioId,
                string.IsNullOrWhiteSpace(DescripcionMovimiento) ? null : DescripcionMovimiento.Trim()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess($"Movimiento de {TipoMovimiento} por $ {MontoMovimiento:N2} registrado.");
            MontoMovimiento = null;
            DescripcionMovimiento = null;
            await CargarAsync(ct);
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

    private async Task CargarAsync(CancellationToken ct)
    {
        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new ListarTurnos(null, true), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            TurnoAbierto = r.Valor.FirstOrDefault(t => t.Estado == "Abierto");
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
