using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Application.Contabilidad.Consultas;
using SICAFIN.Application.Contabilidad.Dtos;
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Contabilidad;

/// <summary>
/// Plan de cuentas SEPS y amarres contables: cuentas, mapeos
/// producto/operación y mapeos de medios de pago.
/// </summary>
public sealed partial class PlanCuentasViewModel : ViewModelBase, IBusyState
{
    private readonly IMediator _mediador = null!;
    private readonly SesionActual _sesion = null!;
    private NavigationStore? _navigationStore;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBusy))]
    private bool _ocupado;

    public bool IsBusy => Ocupado;

    [ObservableProperty]
    private string _busyMessage = "Cargando plan de cuentas...";

    [ObservableProperty]
    private int _selectedTabIndex;

    public ObservableCollection<CuentaDto> Cuentas { get; } = [];
    public ObservableCollection<MapeoContableDto> Mapeos { get; } = [];
    public ObservableCollection<MapeoMedioPagoDto> MapeosMedios { get; } = [];
    public ObservableCollection<MedioPagoDto> MediosPago { get; } = [];

    // ── Nueva cuenta ──
    [ObservableProperty] private string _nuevaCuentaCodigo = string.Empty;
    [ObservableProperty] private string _nuevaCuentaNombre = string.Empty;
    [ObservableProperty] private bool _nuevaCuentaPosteable = true;

    // ── Nuevo mapeo producto/operación ──
    [ObservableProperty] private string _nuevoMapeoOperacion = string.Empty;
    [ObservableProperty] private string? _nuevoMapeoProductoId;
    [ObservableProperty] private string _nuevoMapeoDebe = string.Empty;
    [ObservableProperty] private string _nuevoMapeoHaber = string.Empty;
    [ObservableProperty] private string? _nuevoMapeoDescripcion;

    // ── Nuevo mapeo medio de pago ──
    [ObservableProperty] private Guid _nuevoMapeoMedioId;
    [ObservableProperty] private string _nuevoMapeoCuenta = string.Empty;

    public PlanCuentasViewModel(IMediator mediador, SesionActual sesion)
    {
        _mediador = mediador;
        _sesion = sesion;
        _ = CargarTodoAsync(CancellationToken.None);
    }

    public PlanCuentasViewModel() : this(
        App.Servicios != null ? App.Servicios.GetService<IMediator>()! : null!,
        App.Servicios != null ? App.Servicios.GetService<SesionActual>()! : null!) { }

    public void SetNavigationStore(NavigationStore navigationStore)
    {
        _navigationStore = navigationStore;
    }

    private string UsuarioActual() => _sesion?.UsuarioId ?? "admin";

    [RelayCommand]
    private async Task RefrescarAsync(CancellationToken ct)
    {
        await CargarTodoAsync(ct);
    }

    [RelayCommand]
    private async Task CrearCuentaAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(NuevaCuentaCodigo) || string.IsNullOrWhiteSpace(NuevaCuentaNombre))
        {
            _navigationStore?.ShowError("Código y nombre de la cuenta son obligatorios (ej: 2.1.01.35.05).");
            return;
        }

        try
        {
            Ocupado = true;
            BusyMessage = "Creando cuenta contable...";
            var r = await _mediador.Send(new CrearCuentaContable(
                NuevaCuentaCodigo.Trim(), NuevaCuentaNombre.Trim(),
                NuevaCuentaPosteable, UsuarioActual()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess($"Cuenta {NuevaCuentaCodigo.Trim()} creada.");
            NuevaCuentaCodigo = string.Empty;
            NuevaCuentaNombre = string.Empty;
            await CargarCuentasAsync(ct);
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
    private async Task DesactivarCuentaAsync(string codigo, CancellationToken ct)
    {
        var cod = codigo;
        _navigationStore?.ShowConfirmation(
            title: "Desactivar cuenta",
            message: $"¿Confirma desactivar la cuenta {cod}? Solo se permite sin movimientos.",
            confirmText: "Desactivar",
            confirmCommand: new AsyncRelayCommand(async token => await EjecutarDesactivarCuentaAsync(cod, token)),
            isDanger: true,
            details:
            [
                ("Cuenta:", cod),
            ]);
        await Task.CompletedTask;
    }

    private async Task EjecutarDesactivarCuentaAsync(string codigo, CancellationToken ct)
    {
        _navigationStore?.CloseModal();

        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new DesactivarCuentaContable(codigo, UsuarioActual()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess($"Cuenta {codigo} desactivada.");
            await CargarCuentasAsync(ct);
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
    private async Task CrearMapeoAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(NuevoMapeoOperacion)
            || string.IsNullOrWhiteSpace(NuevoMapeoDebe)
            || string.IsNullOrWhiteSpace(NuevoMapeoHaber))
        {
            _navigationStore?.ShowError("Operación y cuentas debe/haber son obligatorias.");
            return;
        }

        var productoId = Guid.Empty;
        if (!string.IsNullOrWhiteSpace(NuevoMapeoProductoId)
            && !Guid.TryParse(NuevoMapeoProductoId.Trim(), out productoId))
        {
            _navigationStore?.ShowError("El Id de producto no es un Guid válido (vacío = mapeo global).");
            return;
        }

        try
        {
            Ocupado = true;
            BusyMessage = "Creando mapeo contable...";
            var r = await _mediador.Send(new CrearMapeoContable(
                productoId, NuevoMapeoOperacion.Trim(),
                NuevoMapeoDebe.Trim(), NuevoMapeoHaber.Trim(),
                string.IsNullOrWhiteSpace(NuevoMapeoDescripcion) ? null : NuevoMapeoDescripcion.Trim(),
                UsuarioActual()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess($"Mapeo {NuevoMapeoOperacion.Trim().ToUpperInvariant()} creado.");
            NuevoMapeoOperacion = string.Empty;
            NuevoMapeoProductoId = null;
            NuevoMapeoDebe = string.Empty;
            NuevoMapeoHaber = string.Empty;
            NuevoMapeoDescripcion = null;
            await CargarMapeosAsync(ct);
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
    private async Task CrearMapeoMedioAsync(CancellationToken ct)
    {
        if (NuevoMapeoMedioId == Guid.Empty)
        {
            _navigationStore?.ShowError("Seleccione el medio de pago.");
            return;
        }

        if (string.IsNullOrWhiteSpace(NuevoMapeoCuenta))
        {
            _navigationStore?.ShowError("Ingrese el código de la cuenta contable (posteable).");
            return;
        }

        try
        {
            Ocupado = true;
            BusyMessage = "Asignando cuenta al medio de pago...";
            var r = await _mediador.Send(new CrearMapeoMedioPago(
                NuevoMapeoMedioId, NuevoMapeoCuenta.Trim(), UsuarioActual()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess("Cuenta asignada al medio de pago.");
            NuevoMapeoCuenta = string.Empty;
            await CargarMapeosMediosAsync(ct);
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

    private async Task CargarTodoAsync(CancellationToken ct)
    {
        await CargarCuentasAsync(ct);
        await CargarMapeosAsync(ct);
        await CargarMapeosMediosAsync(ct);
    }

    private async Task CargarCuentasAsync(CancellationToken ct)
    {
        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new ListarPlanCuentas(false), ct);
            Cuentas.Clear();
            if (r.EsExitoso)
            {
                foreach (var c in r.Valor)
                {
                    Cuentas.Add(c);
                }
            }
            else
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
            }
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

    private async Task CargarMapeosAsync(CancellationToken ct)
    {
        try
        {
            var r = await _mediador.Send(new ListarMapeosContables(), ct);
            Mapeos.Clear();
            if (r.EsExitoso)
            {
                foreach (var m in r.Valor)
                {
                    Mapeos.Add(m);
                }
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore?.ShowError(ex.Message);
        }
    }

    private async Task CargarMapeosMediosAsync(CancellationToken ct)
    {
        try
        {
            var r = await _mediador.Send(new ListarMapeosMediosPago(), ct);
            MapeosMedios.Clear();
            if (r.EsExitoso)
            {
                foreach (var m in r.Valor)
                {
                    MapeosMedios.Add(m);
                }
            }

            var m2 = await _mediador.Send(new ListarMediosPago(SoloActivos: true), ct);
            if (m2.EsExitoso)
            {
                MediosPago.Clear();
                foreach (var medio in m2.Valor)
                {
                    MediosPago.Add(medio);
                }

                if (NuevoMapeoMedioId == Guid.Empty && MediosPago.Count > 0)
                {
                    NuevoMapeoMedioId = MediosPago[0].Id;
                }
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore?.ShowError(ex.Message);
        }
    }
}
