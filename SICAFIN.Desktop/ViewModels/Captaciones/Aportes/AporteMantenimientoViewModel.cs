using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Aportes.Comandos;
using SICAFIN.Application.Aportes.Consultas;
using SICAFIN.Application.Aportes.Dtos;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Captaciones.Aportes;

/// <summary>
/// Mantenimiento de aportaciones: liquidación/cierre y excedentes de asamblea
/// (distribución masiva y pago de dividendos en ventanilla).
/// </summary>
public sealed partial class AporteMantenimientoViewModel : ViewModelBase, IBusyState
{
    private readonly IMediator _mediador = null!;
    private readonly SesionActual _sesion = null!;
    private NavigationStore? _navigationStore;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBusy))]
    private bool _ocupado;

    public bool IsBusy => Ocupado;

    [ObservableProperty]
    private string _busyMessage = "Cargando mantenimiento de aportes...";

    [ObservableProperty]
    private CuentaAporteDto? _cuenta;

    [ObservableProperty]
    private Guid _medioPagoLiquidacionId;

    [ObservableProperty]
    private TurnoCajaDto? _turnoActivo;

    [ObservableProperty]
    private int _ejercicio = DateTime.Now.Year - 1;

    [ObservableProperty]
    private decimal? _montoTotalExcedentes;

    [ObservableProperty]
    private FilaExcedenteDto? _cuentaExcedenteSeleccionada;

    [ObservableProperty]
    private Guid _medioPagoDividendoId;

    public ObservableCollection<MedioPagoDto> MediosPago { get; } = [];
    public ObservableCollection<FilaExcedenteDto> CuentasConExcedente { get; } = [];

    public string TurnoTexto => TurnoActivo is null
        ? "Sin turno abierto (solo medios no efectivos)"
        : "Turno de caja abierto";

    public string AvisoExcedentes => CuentasConExcedente.Count == 0
        ? "No existen dividendos pendientes de cobro."
        : $"{CuentasConExcedente.Count} cuenta(s) con dividendos disponibles.";

    public AporteMantenimientoViewModel(IMediator mediador, SesionActual sesion)
    {
        _mediador = mediador;
        _sesion = sesion;
    }

    public AporteMantenimientoViewModel() : this(
        App.Servicios != null ? App.Servicios.GetService<IMediator>()! : null!,
        App.Servicios != null ? App.Servicios.GetService<SesionActual>()! : null!) { }

    public void SetNavigationStore(NavigationStore navigationStore)
    {
        _navigationStore = navigationStore;
    }

    partial void OnTurnoActivoChanged(TurnoCajaDto? value) => OnPropertyChanged(nameof(TurnoTexto));

    public void Inicializar(AporteCuentaParams? parametros)
    {
        _ = CargarAsync(parametros, CancellationToken.None);
    }

    [RelayCommand]
    private void Volver()
    {
        if (Cuenta is null)
        {
            _navigationStore?.SolicitarNavegacion("Aportes");
            return;
        }

        _navigationStore?.SolicitarNavegacion("Aportes", Cuenta.ClienteId);
    }

    [RelayCommand]
    private async Task LiquidarAsync(CancellationToken ct)
    {
        if (Cuenta is null)
        {
            _navigationStore?.ShowError("Seleccione una cuenta de aportaciones activa.");
            return;
        }

        var medio = MediosPago.FirstOrDefault(m => m.Id == MedioPagoLiquidacionId);
        if (medio is null)
        {
            _navigationStore?.ShowError("Seleccione el medio de pago para liquidar y devolver los haberes.");
            return;
        }

        if (medio.EsEfectivo && TurnoActivo is null)
        {
            _navigationStore?.ShowError("Regla de Ventanilla: la devolución en efectivo exige turno de caja abierto.");
            return;
        }

        var numero = Cuenta.NumeroCuenta;
        var clienteId = Cuenta.ClienteId;
        var total = Cuenta.Total;
        _navigationStore?.ShowConfirmation(
            title: "Liquidación y cierre",
            message: $"¿Confirma liquidar la cuenta {numero} por $ {total:N2} y cerrarla formalmente?",
            confirmText: "Confirmar liquidación",
            confirmCommand: new AsyncRelayCommand(async token => await EjecutarLiquidacionAsync(numero, clienteId, medio, token)),
            isDanger: true,
            details:
            [
                ("Cuenta:", numero),
                ("A liquidar:", $"$ {total:N2}"),
                ("Medio de pago:", medio.Nombre),
            ]);
        await Task.CompletedTask;
    }

    [RelayCommand]
    private async Task DistribuirExcedentesAsync(CancellationToken ct)
    {
        if (MontoTotalExcedentes is null or <= 0)
        {
            _navigationStore?.ShowError("El monto total a distribuir debe ser mayor a cero.");
            return;
        }

        try
        {
            Ocupado = true;
            BusyMessage = $"Distribuyendo excedentes del ejercicio {Ejercicio}...";
            var usuarioId = _sesion?.UsuarioId ?? "admin";
            var r = await _mediador.Send(new DistribuirExcedentes(Ejercicio, MontoTotalExcedentes.Value, usuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess($"¡Distribución completada! Se asignaron excedentes a {r.Valor} cuenta(s) de aportaciones activas.");
            MontoTotalExcedentes = null;
            await CargarExcedentesAsync(ct);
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

    [RelayCommand]
    private async Task PagarDividendoAsync(FilaExcedenteDto? fila, CancellationToken ct)
    {
        var seleccion = fila ?? CuentaExcedenteSeleccionada;
        if (seleccion is null)
        {
            _navigationStore?.ShowError("Seleccione una cuenta de la lista para proceder con el pago del dividendo.");
            return;
        }

        var medio = MediosPago.FirstOrDefault(m => m.Id == MedioPagoDividendoId);
        if (medio is null)
        {
            _navigationStore?.ShowError("Seleccione un medio de pago de ventanilla.");
            return;
        }

        if (medio.EsEfectivo && TurnoActivo is null)
        {
            _navigationStore?.ShowError("Regla de Ventanilla: el pago en efectivo exige turno de caja abierto.");
            return;
        }

        try
        {
            Ocupado = true;
            BusyMessage = "Efectuando pago de dividendo en ventanilla...";
            var usuarioId = _sesion?.UsuarioId ?? "admin";
            var turnoId = medio.EsEfectivo ? TurnoActivo?.Id : null;
            var r = await _mediador.Send(new PagarDividendo(
                seleccion.CuentaId, medio.Id, usuarioId, turnoId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess($"¡Dividendo pagado exitosamente! Monto: $ {r.Valor:N2}");
            CuentaExcedenteSeleccionada = null;
            await CargarExcedentesAsync(ct);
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

    private async Task CargarAsync(AporteCuentaParams? parametros, CancellationToken ct)
    {
        try
        {
            Ocupado = true;

            var m = await _mediador.Send(new ListarMediosPago(SoloActivos: true), ct);
            if (m.EsExitoso)
            {
                MediosPago.Clear();
                foreach (var medio in m.Valor)
                {
                    MediosPago.Add(medio);
                }

                var efectivo = MediosPago.FirstOrDefault(x => x.EsEfectivo)?.Id
                    ?? MediosPago.FirstOrDefault()?.Id ?? Guid.Empty;
                MedioPagoLiquidacionId = efectivo;
                MedioPagoDividendoId = efectivo;
            }

            var t = await _mediador.Send(new ListarTurnos(SoloAbiertos: true), ct);
            if (t.EsExitoso)
            {
                TurnoActivo = t.Valor.FirstOrDefault(x => x.Estado == "Abierto");
            }

            if (parametros != null)
            {
                var r = await _mediador.Send(new ListarCuentasAporte(parametros.ClienteId), ct);
                if (r.EsExitoso)
                {
                    Cuenta = r.Valor.FirstOrDefault(c => c.NumeroCuenta.Equals(parametros.NumeroCuenta, StringComparison.OrdinalIgnoreCase))
                        ?? r.Valor.FirstOrDefault(c => c.Estado == "Activa")
                        ?? (r.Valor.Count > 0 ? r.Valor[0] : null);
                }
            }

            await CargarExcedentesAsync(ct);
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

    private async Task CargarExcedentesAsync(CancellationToken ct)
    {
        var r = await _mediador.Send(new ListarCuentasConExcedente(), ct);
        if (!r.EsExitoso)
        {
            _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
            return;
        }

        CuentasConExcedente.Clear();
        foreach (var f in r.Valor)
        {
            CuentasConExcedente.Add(f);
        }

        OnPropertyChanged(nameof(AvisoExcedentes));
    }

    private async Task EjecutarLiquidacionAsync(string numero, Guid clienteId, MedioPagoDto medio, CancellationToken ct)
    {
        _navigationStore?.CloseModal();

        try
        {
            Ocupado = true;
            BusyMessage = "Liquidando y cerrando cuenta de aportes...";
            var usuarioId = _sesion?.UsuarioId ?? "admin";
            var turnoId = medio.EsEfectivo ? TurnoActivo?.Id : null;

            var r = await _mediador.Send(new CerrarCuentaAporte(Cuenta!.Id, medio.Id, usuarioId, turnoId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess("La cuenta de aportaciones ha sido cerrada y liquidada formalmente.");
            _navigationStore?.SolicitarNavegacion("Aportes", clienteId);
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
