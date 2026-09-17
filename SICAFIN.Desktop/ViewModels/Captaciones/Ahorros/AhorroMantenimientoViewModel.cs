using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Ahorros.Consultas;
using SICAFIN.Application.Ahorros.Dtos;
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Captaciones.Ahorros;

/// <summary>
/// Mantenimiento de libreta: capitalización de intereses, cargos,
/// cierre e interés mensual masivo.
/// </summary>
public sealed partial class AhorroMantenimientoViewModel : ViewModelBase, IBusyState
{
    private readonly IMediator _mediador = null!;
    private readonly SesionActual _sesion = null!;
    private NavigationStore? _navigationStore;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBusy))]
    private bool _ocupado;

    public bool IsBusy => Ocupado;

    [ObservableProperty]
    private string _busyMessage = "Procesando...";

    [ObservableProperty]
    private string _busquedaNumeroCuenta = string.Empty;

    [ObservableProperty]
    private CuentaAhorroDto? _cuenta;

    [ObservableProperty]
    private int? _diasInteres = 30;

    [ObservableProperty]
    private decimal? _montoCargo;

    [ObservableProperty]
    private string _conceptoCargo = "Gasto administrativo";

    public bool TieneCuenta => Cuenta != null;

    public AhorroMantenimientoViewModel(IMediator mediador, SesionActual sesion)
    {
        _mediador = mediador;
        _sesion = sesion;
    }

    public AhorroMantenimientoViewModel() : this(
        App.Servicios != null ? App.Servicios.GetService<IMediator>()! : null!,
        App.Servicios != null ? App.Servicios.GetService<SesionActual>()! : null!) { }

    public void SetNavigationStore(NavigationStore navigationStore)
    {
        _navigationStore = navigationStore;
    }

    partial void OnCuentaChanged(CuentaAhorroDto? value) => OnPropertyChanged(nameof(TieneCuenta));

    public void CargarPorNumero(string numeroCuenta)
    {
        BusquedaNumeroCuenta = numeroCuenta;
        _ = BuscarAsync(CancellationToken.None);
    }

    [RelayCommand]
    private async Task BuscarAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(BusquedaNumeroCuenta))
        {
            _navigationStore?.ShowError("Ingrese un número de cuenta para consultar.");
            return;
        }

        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new ObtenerCuentaAhorro(BusquedaNumeroCuenta.Trim()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            Cuenta = r.Valor;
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
    private async Task CapitalizarAsync(CancellationToken ct)
    {
        if (Cuenta is null)
        {
            _navigationStore?.ShowError("Consulte una libreta primero.");
            return;
        }

        if (DiasInteres is null or <= 0)
        {
            _navigationStore?.ShowError("Los días a liquidar deben ser mayores a 0.");
            return;
        }

        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new CapitalizarInteresConRetencion(
                Cuenta.Id, DiasInteres.Value, _sesion?.UsuarioId ?? "admin"), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess($"Interés neto capitalizado: $ {r.Valor:N2} ({DiasInteres} días).");
            await RecargarCuentaAsync(ct);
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
    private async Task CapitalizarAlCorteAsync(CancellationToken ct)
    {
        if (Cuenta is null)
        {
            _navigationStore?.ShowError("Consulte una libreta primero.");
            return;
        }

        var cuentaId = Cuenta.Id;
        var numero = Cuenta.NumeroCuenta;
        _navigationStore?.ShowConfirmation(
            title: "Capitalizar al corte",
            message: $"¿Capitaliza el interés acumulado desde el último corte de la libreta {numero} (prorrateo diario, sin retención manual)?",
            confirmText: "Capitalizar",
            confirmCommand: new AsyncRelayCommand(async token => await EjecutarCapitalizacionCorteAsync(cuentaId, token)),
            isDanger: false);
        await Task.CompletedTask;
    }

    private async Task EjecutarCapitalizacionCorteAsync(Guid cuentaId, CancellationToken ct)
    {
        _navigationStore?.CloseModal();

        try
        {
            Ocupado = true;
            BusyMessage = "Capitalizando interés al corte...";
            var r = await _mediador.Send(new CapitalizarInteres(
                cuentaId, _sesion?.UsuarioId ?? "admin"), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess("Interés al corte capitalizado (si el cálculo dio cero, no hubo cambios).");
            await RecargarCuentaAsync(ct);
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
    private async Task AplicarCargoAsync(CancellationToken ct)
    {
        if (Cuenta is null)
        {
            _navigationStore?.ShowError("Consulte una libreta primero.");
            return;
        }

        if (MontoCargo is null or <= 0)
        {
            _navigationStore?.ShowError("El monto del cargo debe ser mayor a $ 0.00.");
            return;
        }

        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new AplicarCargoAhorro(
                Cuenta.Id, MontoCargo.Value, _sesion?.UsuarioId ?? "admin",
                string.IsNullOrWhiteSpace(ConceptoCargo) ? null : ConceptoCargo.Trim()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess($"Cargo de $ {MontoCargo:N2} aplicado.");
            MontoCargo = null;
            await RecargarCuentaAsync(ct);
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
    private void Cerrar()
    {
        if (Cuenta is null)
        {
            _navigationStore?.ShowError("Consulte la libreta a liquidar.");
            return;
        }

        if (Cuenta.Saldo > 0)
        {
            _navigationStore?.ShowError($"Para cerrar, el saldo debe ser $ 0.00. Actual: $ {Cuenta.Saldo:N2}.");
            return;
        }

        var numero = Cuenta.NumeroCuenta;
        _navigationStore?.ShowConfirmation(
            title: "Cierre definitivo de libreta",
            message: $"¿Confirma el cierre de la cuenta {numero}? Es irreversible.",
            confirmText: "Cerrar libreta",
            confirmCommand: new AsyncRelayCommand(async ct => await EjecutarCierreAsync(ct)),
            isDanger: true,
            details: [("Nº Libreta:", numero), ("Saldo final:", "$ 0.00")]);
    }

    [RelayCommand]
    private void InteresMensual()
    {
        if (DiasInteres is null or <= 0)
        {
            _navigationStore?.ShowError("Indique los días del período mensual.");
            return;
        }

        var dias = DiasInteres.Value;
        _navigationStore?.ShowConfirmation(
            title: "Interés mensual masivo",
            message: $"Se liquidará interés de {dias} días a TODAS las libretas activas.",
            confirmText: "Ejecutar",
            confirmCommand: new AsyncRelayCommand(async ct => await EjecutarInteresMensualAsync(dias, ct)),
            isDanger: true);
    }

    private async Task EjecutarCierreAsync(CancellationToken ct)
    {
        _navigationStore?.CloseModal();
        if (Cuenta is null)
        {
            return;
        }

        try
        {
            Ocupado = true;
            var numero = Cuenta.NumeroCuenta;
            var r = await _mediador.Send(new CerrarCuentaAhorro(Cuenta.Id, _sesion?.UsuarioId ?? "admin"), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess($"Libreta {numero} cerrada.");
            await RecargarCuentaAsync(ct);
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

    private async Task EjecutarInteresMensualAsync(int dias, CancellationToken ct)
    {
        _navigationStore?.CloseModal();

        try
        {
            Ocupado = true;
            BusyMessage = "Liquidando interés mensual...";
            var r = await _mediador.Send(new EjecutarInteresMensual(dias, _sesion?.UsuarioId ?? "admin"), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess($"Interés mensual aplicado a {r.Valor} libretas.");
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

    private async Task RecargarCuentaAsync(CancellationToken ct)
    {
        if (Cuenta is null)
        {
            return;
        }

        var r = await _mediador.Send(new ObtenerCuentaAhorro(Cuenta.NumeroCuenta), ct);
        if (r.EsExitoso)
        {
            Cuenta = r.Valor;
        }
    }
}
