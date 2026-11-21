using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Ventanilla;

/// <summary>
/// Arqueo y cierre del turno: conteo físico contra saldo del sistema.
/// </summary>
public sealed partial class CajaArqueoViewModel : ConsultaTurnoViewModelBase
{
    private const string MensajeTurnoDesactualizado = "El turno o su saldo cambió. Actualice y revise el conteo antes de confirmar el cierre.";
    private bool _cierreRegistrado;
    private Guid? _turnoConteoId;

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName is nameof(IsBusy) or nameof(ErrorCarga) or nameof(TurnoAbierto))
        {
            CerrarCommand.NotifyCanExecuteChanged();
        }
    }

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

    public decimal Diferencia => (ConteoFisico ?? 0m) - (TurnoAbierto?.SaldoSistema ?? 0m);

    public string DiferenciaTexto => TurnoAbierto is null || ConteoFisico is null
        ? "Ingrese el conteo físico para comparar."
        : Diferencia == 0m
            ? "Arqueo cuadrado, sin diferencias."
            : $"Diferencia de $ {Diferencia:N2}: {(Diferencia < 0 ? "falta dinero en caja" : "sobra dinero en caja")}.";

    public string EstadoConteo => !ConteoIngresado ? "Pendiente de conteo" : HayDiferencia ? Diferencia < 0m ? "Faltante" : "Sobrante" : "Sin diferencias";
    public string EstadoConteoKind => !ConteoIngresado ? "pending" : HayDiferencia ? "warning" : "success";

    public CajaArqueoViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore)
        : base(mediador, sesion, navigationStore)
    {
        BusyMessage = "Cargando conteo...";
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

        IniciarCarga(CargarAsync, Navegacion.MostrarErrorInesperado);
    }

    protected override void AlCambiarTurno(TurnoCajaDto? value)
    {
        if (_turnoConteoId.HasValue && _turnoConteoId != value?.Id)
        {
            ConteoFisico = null;
            foreach (var fila in Denominaciones) fila.Cantidad = 0;
        }
        _turnoConteoId = value?.Id;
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

    private bool PuedeCerrar() => TienePermisoOperacion && !_cierreRegistrado && !IsBusy && !HayErrorCarga && ObtenerError(nameof(ConteoFisico)) is null;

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
        if (!TienePermisoOperacion || _cierreRegistrado || IsBusy || HayErrorCarga) return;
        if (TurnoAbierto is null)
        {
            Navegacion.MostrarError("No hay turno abierto para cerrar.");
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
        var saldoRevisado = TurnoAbierto.SaldoSistema;
        Navegacion.ShowConfirmation(
            title: "Cierre de turno",
            message: diferencia == 0m
                ? "¿Confirma el cierre del turno? El conteo está cuadrado."
                : $"¿Confirma el cierre con diferencia de $ {diferencia:N2} ({(diferencia < 0 ? "falta dinero" : "sobra dinero")})? Quedará auditada.",
            confirmText: "Cerrar turno",
            confirmCommand: CrearConfirmacionVigente(async token => await EjecutarCierreAsync(turnoId, conteoValor, saldoRevisado, token)),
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
        Navegacion.IrATurno();
    }

    private Task CargarAsync(CancellationToken ct)
        => CargarTurnoActualAsync(ct);

    private async Task EjecutarCierreAsync(Guid turnoId, decimal conteo, decimal saldoRevisado, CancellationToken ct)
    {
        if (!TienePermisoOperacion || _cierreRegistrado || !PuedeEditar || TurnoAbierto?.Id != turnoId) return;
        Navegacion.CloseModal();

        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = Sesion.UsuarioId;
            var actual = await EnviarAsync(new ObtenerTurnoDelOperador(), ct);
            if (!actual.EsExitoso)
            {
                ErrorCarga = MensajeErrorConsultaTurno;
                Navegacion.MostrarErrores(actual.Errores);
                return;
            }
            if (actual.Valor is not { EstaAbierto: true } turno || turno.Id != turnoId || turno.SaldoSistema != saldoRevisado)
            {
                ErrorCarga = MensajeTurnoDesactualizado;
                return;
            }
            var r = await EnviarAsync(new CerrarTurno(turnoId, conteo, usuarioId) { SaldoSistemaRevisado = saldoRevisado }, ct);
            if (!r.EsExitoso)
            {
                if (r.Errores.Any(error => error.Codigo == "CONFLICT"))
                    ErrorCarga = MensajeTurnoDesactualizado;
                Navegacion.MostrarErrores(r.Errores);
                return;
            }

            _cierreRegistrado = true; CerrarCommand.NotifyCanExecuteChanged();
            TurnoAbierto = null;
            Navegacion.MostrarExito("Turno cerrado. Arqueo registrado y auditado.");
            Navegacion.SolicitarNavegacion(Rutas.HistorialTurnos);
        }, Navegacion.MostrarErrorInesperado, mensaje: "Cerrando turno y registrando conteo...");
    }
}
