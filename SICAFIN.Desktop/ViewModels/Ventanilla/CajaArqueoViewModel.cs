using System;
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

namespace SICAFIN.Desktop.ViewModels.Ventanilla;

/// <summary>
/// Arqueo y cierre del turno: conteo físico contra saldo del sistema.
/// </summary>
public sealed partial class CajaArqueoViewModel : ViewModelBase
{
    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly NavigationStore _navigationStore;

    [ObservableProperty]
    private TurnoCajaDto? _turnoAbierto;

    [ObservableProperty]
    private decimal? _conteoFisico;

    public decimal Diferencia => (TurnoAbierto?.SaldoSistema ?? 0m) - (ConteoFisico ?? 0m);

    public string DiferenciaTexto => TurnoAbierto is null || ConteoFisico is null
        ? "Ingrese el conteo físico para comparar."
        : Diferencia == 0m
            ? "Arqueo cuadrado, sin diferencias."
            : $"Diferencia de $ {Diferencia:N2}: {(Diferencia > 0 ? "falta dinero en caja" : "sobra dinero en caja")}.";

    public bool HayTurnoAbierto => TurnoAbierto is not null;

    public CajaArqueoViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore)
    {
        BusyMessage = "Cargando arqueo...";
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
        IniciarCarga(CargarAsync, _navigationStore.MostrarErrorInesperado);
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
        RevalidarSiTieneError(nameof(ConteoFisico), ValidarConteo);
        CerrarCommand.NotifyCanExecuteChanged();
    }

    private bool PuedeCerrar() => ObtenerError(nameof(ConteoFisico)) is null;

    private bool ValidarConteo()
    {
        bool valido = ConteoFisico is >= 0;
        AsignarError(nameof(ConteoFisico), valido ? null : "Ingrese el conteo físico del efectivo en caja.");
        return valido;
    }

    [RelayCommand(CanExecute = nameof(PuedeCerrar))]
    private async Task CerrarAsync(CancellationToken ct)
    {
        if (TurnoAbierto is null)
        {
            _navigationStore.ShowError("No hay turno abierto para cerrar.");
            return;
        }

        if (!ValidarConteo())
        {
            CerrarCommand.NotifyCanExecuteChanged();
            return;
        }

        var turnoId = TurnoAbierto.Id;
        var conteo = ConteoFisico;
        if (conteo is null)
        {
            return;
        }

        decimal conteoValor = conteo.Value;
        var diferencia = Diferencia;
        _navigationStore.ShowConfirmation(
            title: "Cierre de turno",
            message: diferencia == 0m
                ? "¿Confirma el cierre del turno? El arqueo está cuadrado."
                : $"¿Confirma el cierre con diferencia de $ {diferencia:N2} ({(diferencia > 0 ? "faltante" : "sobrante")})? Quedará auditada.",
            confirmText: "Cerrar turno",
            confirmCommand: new AsyncRelayCommand(async token => await EjecutarCierreAsync(turnoId, conteoValor, token)),
            isDanger: diferencia != 0m,
            details:
            [
                ("Saldo sistema:", $"$ {TurnoAbierto.SaldoSistema:N2}"),
                ("Conteo físico:", $"$ {conteoValor:N2}"),
                ("Diferencia:", $"$ {diferencia:N2}"),
            ]);
        await Task.CompletedTask;
    }

    [RelayCommand]
    private void Volver()
    {
        _navigationStore.SolicitarNavegacion(Rutas.TurnoCaja);
    }

    private async Task CargarAsync(CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new ObtenerTurnoDelOperador(), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            TurnoAbierto = r.Valor;
        }, _navigationStore.MostrarErrorInesperado);
    }

    private async Task EjecutarCierreAsync(Guid turnoId, decimal conteo, CancellationToken ct)
    {
        _navigationStore.CloseModal();

        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = _sesion.UsuarioId;
            var r = await _mediador.Send(new CerrarTurno(turnoId, conteo, usuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.ShowSuccess("Turno cerrado. Arqueo registrado y auditado.");
            _navigationStore.SolicitarNavegacion(Rutas.HistorialTurnos);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Cerrando turno y registrando arqueo...");
    }
}
