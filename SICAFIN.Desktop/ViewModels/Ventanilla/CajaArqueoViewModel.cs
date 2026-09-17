using System;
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
/// Arqueo y cierre del turno: conteo físico contra saldo del sistema.
/// </summary>
public sealed partial class CajaArqueoViewModel : ViewModelBase, IBusyState
{
    private readonly IMediator _mediador = null!;
    private readonly SesionActual _sesion = null!;
    private NavigationStore? _navigationStore;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBusy))]
    private bool _ocupado;

    public bool IsBusy => Ocupado;

    [ObservableProperty]
    private string _busyMessage = "Cargando arqueo...";

    [ObservableProperty]
    private TurnoCajaDto? _turnoAbierto;

    [ObservableProperty]
    private decimal? _conteoFisico;

    public decimal Diferencia => (TurnoAbierto?.SaldoSistema ?? 0m) - (ConteoFisico ?? 0m);

    public string DiferenciaTexto => TurnoAbierto is null || ConteoFisico is null
        ? "Ingrese el conteo físico para comparar."
        : Diferencia == 0m
            ? "Arqueo cuadrado, sin diferencias."
            : $"Diferencia $ {Diferencia:N2} ({(Diferencia > 0 ? "Faltante" : "Sobrante")}).";

    public bool HayTurnoAbierto => TurnoAbierto is not null;

    public CajaArqueoViewModel(IMediator mediador, SesionActual sesion)
    {
        _mediador = mediador;
        _sesion = sesion;
        _ = CargarAsync(CancellationToken.None);
    }

    public CajaArqueoViewModel() : this(
        App.Servicios != null ? App.Servicios.GetService<IMediator>()! : null!,
        App.Servicios != null ? App.Servicios.GetService<SesionActual>()! : null!) { }

    public void SetNavigationStore(NavigationStore navigationStore)
    {
        _navigationStore = navigationStore;
    }

    partial void OnTurnoAbiertoChanged(TurnoCajaDto? value)
    {
        OnPropertyChanged(nameof(HayTurnoAbierto));
        OnPropertyChanged(nameof(Diferencia));
        OnPropertyChanged(nameof(DiferenciaTexto));
    }

    partial void OnConteoFisicoChanged(decimal? value)
    {
        OnPropertyChanged(nameof(Diferencia));
        OnPropertyChanged(nameof(DiferenciaTexto));
    }

    [RelayCommand]
    private async Task CerrarAsync(CancellationToken ct)
    {
        if (TurnoAbierto is null)
        {
            _navigationStore?.ShowError("No hay turno abierto para cerrar.");
            return;
        }

        if (ConteoFisico is null or < 0)
        {
            _navigationStore?.ShowError("Ingrese el conteo físico del efectivo en caja.");
            return;
        }

        var turnoId = TurnoAbierto.Id;
        var conteo = ConteoFisico.Value;
        var diferencia = Diferencia;
        _navigationStore?.ShowConfirmation(
            title: "Cierre de turno",
            message: diferencia == 0m
                ? "¿Confirma el cierre del turno? El arqueo está cuadrado."
                : $"¿Confirma el cierre con diferencia de $ {diferencia:N2} ({(diferencia > 0 ? "faltante" : "sobrante")})? Quedará auditada.",
            confirmText: "Cerrar turno",
            confirmCommand: new AsyncRelayCommand(async token => await EjecutarCierreAsync(turnoId, conteo, token)),
            isDanger: diferencia != 0m,
            details:
            [
                ("Saldo sistema:", $"$ {TurnoAbierto.SaldoSistema:N2}"),
                ("Conteo físico:", $"$ {conteo:N2}"),
                ("Diferencia:", $"$ {diferencia:N2}"),
            ]);
        await Task.CompletedTask;
    }

    [RelayCommand]
    private void Volver()
    {
        _navigationStore?.SolicitarNavegacion("TurnoCaja");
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

    private async Task EjecutarCierreAsync(Guid turnoId, decimal conteo, CancellationToken ct)
    {
        _navigationStore?.CloseModal();

        try
        {
            Ocupado = true;
            BusyMessage = "Cerrando turno y registrando arqueo...";
            var usuarioId = _sesion?.UsuarioId ?? "admin";
            var r = await _mediador.Send(new CerrarTurno(turnoId, conteo, usuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess("Turno cerrado. Arqueo registrado y auditado.");
            _navigationStore?.SolicitarNavegacion("HistorialTurnos");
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
