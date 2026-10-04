using System;
using System.ComponentModel;
using System.Collections.Generic;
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

namespace SICAFIN.Desktop.ViewModels.Ventanilla;

/// <summary>
/// Arqueo y cierre del turno: conteo físico contra saldo del sistema.
/// </summary>
public sealed partial class CajaArqueoViewModel : ViewModelBase
{
    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly NavigationStore _navigationStore;

    private bool _consultaCargada;
    [ObservableProperty] private string _errorCarga = string.Empty;
    public bool MostrarSinTurno => _consultaCargada && !IsBusy && !HayTurnoAbierto && string.IsNullOrWhiteSpace(ErrorCarga);
    public bool HayErrorCarga => !string.IsNullOrWhiteSpace(ErrorCarga);
    public bool PuedeEditar => !IsBusy && !HayErrorCarga;

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName is nameof(IsBusy) or nameof(ErrorCarga) or nameof(TurnoAbierto))
        {
            OnPropertyChanged(nameof(MostrarSinTurno));
            OnPropertyChanged(nameof(HayErrorCarga));
            OnPropertyChanged(nameof(PuedeEditar));
            CerrarCommand.NotifyCanExecuteChanged();
        }
    }

    [ObservableProperty]
    private TurnoCajaDto? _turnoAbierto;

    [ObservableProperty]
    private decimal? _conteoFisico;

    /// <summary>
    /// Desglose del conteo por billetes y monedas de dólar.
    /// El botón "Copiar total al conteo" lleva la suma al conteo físico.
    /// </summary>
    public ObservableCollection<DenominacionConteo> Denominaciones { get; } = [];

    public decimal TotalDenominaciones => Denominaciones.Sum(d => d.Subtotal);
    public IEnumerable<DenominacionConteo> Billetes => Denominaciones.Where(d => d.Valor >= 1m);
    public IEnumerable<DenominacionConteo> Monedas => Denominaciones.Where(d => d.Valor < 1m);
    public decimal DiferenciaAbsoluta => Math.Abs(Diferencia);
    public bool DesgloseNoCoincide => ConteoFisico is not null && TotalDenominaciones > 0m && ConteoFisico != TotalDenominaciones;

    public bool ConteoIngresado => ConteoFisico is not null;

    public bool HayDiferencia => ConteoIngresado && Diferencia != 0m;

    public bool EsCuadrado => ConteoIngresado && Diferencia == 0m;

    public decimal Diferencia => (TurnoAbierto?.SaldoSistema ?? 0m) - (ConteoFisico ?? 0m);

    public string DiferenciaTexto => TurnoAbierto is null || ConteoFisico is null
        ? "Ingrese el conteo físico para comparar."
        : Diferencia == 0m
            ? "Arqueo cuadrado, sin diferencias."
            : $"Diferencia de $ {Diferencia:N2}: {(Diferencia > 0 ? "falta dinero en caja" : "sobra dinero en caja")}.";

    public string EstadoConteo => !ConteoIngresado ? "Pendiente de conteo" : HayDiferencia ? Diferencia > 0m ? "Faltante" : "Sobrante" : "Sin diferencias";
    public string EstadoConteoKind => !ConteoIngresado ? "pending" : HayDiferencia ? "warning" : "success";

    public bool HayTurnoAbierto => TurnoAbierto is not null;

    public CajaArqueoViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore)
    {
        BusyMessage = "Cargando conteo...";
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
        foreach (var valor in new[] { 100m, 50m, 20m, 10m, 5m, 1m, 0.50m, 0.25m, 0.10m, 0.05m, 0.01m })
        {
            var fila = new DenominacionConteo(valor);
            fila.AlCambiar = () =>
            {
                OnPropertyChanged(nameof(TotalDenominaciones));
                OnPropertyChanged(nameof(DesgloseNoCoincide));
                UsarTotalDenominacionesCommand.NotifyCanExecuteChanged();
            };
            Denominaciones.Add(fila);
        }

        IniciarCarga(CargarAsync, _navigationStore.MostrarErrorInesperado);
    }

    partial void OnTurnoAbiertoChanged(TurnoCajaDto? value)
    {
        OnPropertyChanged(nameof(HayTurnoAbierto));
        OnPropertyChanged(nameof(Diferencia));
        OnPropertyChanged(nameof(DiferenciaAbsoluta));
        OnPropertyChanged(nameof(DesgloseNoCoincide));
        OnPropertyChanged(nameof(DiferenciaTexto));
        OnPropertyChanged(nameof(ConteoIngresado));
        OnPropertyChanged(nameof(HayDiferencia));
        OnPropertyChanged(nameof(EsCuadrado));
        OnPropertyChanged(nameof(EstadoConteo));
        OnPropertyChanged(nameof(EstadoConteoKind));
    }

    partial void OnConteoFisicoChanged(decimal? value)
    {
        OnPropertyChanged(nameof(Diferencia));
        OnPropertyChanged(nameof(DiferenciaAbsoluta));
        OnPropertyChanged(nameof(DesgloseNoCoincide));
        OnPropertyChanged(nameof(DiferenciaTexto));
        OnPropertyChanged(nameof(ConteoIngresado));
        OnPropertyChanged(nameof(HayDiferencia));
        OnPropertyChanged(nameof(EsCuadrado));
        OnPropertyChanged(nameof(EstadoConteo));
        OnPropertyChanged(nameof(EstadoConteoKind));
        RevalidarSiTieneError(nameof(ConteoFisico), ValidarConteo);
        CerrarCommand.NotifyCanExecuteChanged();
    }

    private bool PuedeUsarTotal() => TotalDenominaciones > 0m;

    [RelayCommand(CanExecute = nameof(PuedeUsarTotal))]
    private void UsarTotalDenominaciones()
    {
        ConteoFisico = TotalDenominaciones;
    }

    private bool PuedeCerrar() => !IsBusy && !HayErrorCarga && ObtenerError(nameof(ConteoFisico)) is null;

    private bool ValidarConteo()
    {
        if (ConteoFisico is null)
        {
            AsignarError(nameof(ConteoFisico), "Ingrese el conteo físico del efectivo en caja.");
            return false;
        }

        bool valido = ValidarMontoNoNegativo(ConteoFisico, nameof(ConteoFisico), "dinero contado");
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
                ? "¿Confirma el cierre del turno? El conteo está cuadrado."
                : $"¿Confirma el cierre con diferencia de $ {diferencia:N2} ({(diferencia > 0 ? "falta dinero" : "sobra dinero")})? Quedará auditada.",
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
    private async Task RecargarAsync(CancellationToken ct)
    {
        if (IsBusy) return;
        await CargarAsync(ct);
    }

    [RelayCommand]
    private void Volver()
    {
        _navigationStore.IrATurno();
    }

    private async Task CargarAsync(CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {
            ErrorCarga = string.Empty;
            var r = await _mediador.Send(new ObtenerTurnoDelOperador(), ct);
            if (!r.EsExitoso)
            {
                ErrorCarga = "No se pudo actualizar el turno. Vuelve a consultar antes de operar.";
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }
            _consultaCargada = true;
            TurnoAbierto = r.Valor;
            OnPropertyChanged(nameof(MostrarSinTurno));
        }, ex =>
        {
            ErrorCarga = "No se pudo actualizar el turno. Vuelve a consultar antes de operar.";
            _navigationStore.MostrarErrorInesperado(ex);
        }, mensaje: "Consultando el turno y su saldo...");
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
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Cerrando turno y registrando conteo...");
    }
}
