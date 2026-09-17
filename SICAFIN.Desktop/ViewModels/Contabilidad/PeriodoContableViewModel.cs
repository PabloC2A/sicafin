using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Contabilidad;

/// <summary>
/// Cierre de período mensual y candado contable por agencia.
/// </summary>
public sealed partial class PeriodoContableViewModel : ViewModelBase, IBusyState
{
    private readonly IMediator _mediador = null!;
    private readonly SesionActual _sesion = null!;
    private NavigationStore? _navigationStore;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBusy))]
    private bool _ocupado;

    public bool IsBusy => Ocupado;

    [ObservableProperty]
    private string _busyMessage = "Procesando cierre...";

    [ObservableProperty]
    private int _anio = DateTime.Now.Year;

    [ObservableProperty]
    private int _mes = DateTime.Now.Month;

    [ObservableProperty]
    private Guid _sucursalId;

    [ObservableProperty]
    private DateTime? _fechaCierre = DateTime.Now;

    [ObservableProperty]
    private string? _comentarioCierre;

    public ObservableCollection<SucursalDto> Sucursales { get; } = [];

    public PeriodoContableViewModel(IMediator mediador, SesionActual sesion)
    {
        _mediador = mediador;
        _sesion = sesion;
        _ = CargarSucursalesAsync(CancellationToken.None);
    }

    public PeriodoContableViewModel() : this(
        App.Servicios != null ? App.Servicios.GetService<IMediator>()! : null!,
        App.Servicios != null ? App.Servicios.GetService<SesionActual>()! : null!) { }

    public void SetNavigationStore(NavigationStore navigationStore)
    {
        _navigationStore = navigationStore;
    }

    [RelayCommand]
    private async Task CerrarPeriodoAsync(CancellationToken ct)
    {
        if (Anio < 2000 || Anio > 2100 || Mes < 1 || Mes > 12)
        {
            _navigationStore?.ShowError("Año o mes inválido para el cierre.");
            return;
        }

        var anio = Anio;
        var mes = Mes;
        _navigationStore?.ShowConfirmation(
            title: "Cierre de período",
            message: $"¿Confirma cerrar el período {anio}-{mes:D2}? No se podrán registrar movimientos en ese mes.",
            confirmText: "Cerrar período",
            confirmCommand: new AsyncRelayCommand(async token => await EjecutarCierrePeriodoAsync(anio, mes, token)),
            isDanger: true,
            details:
            [
                ("Período:", $"{anio}-{mes:D2}"),
            ]);
        await Task.CompletedTask;
    }

    [RelayCommand]
    private async Task CerrarAgenciaAsync(CancellationToken ct)
    {
        if (SucursalId == Guid.Empty)
        {
            _navigationStore?.ShowError("Seleccione la agencia para el candado.");
            return;
        }

        if (FechaCierre is null)
        {
            _navigationStore?.ShowError("Seleccione la fecha del candado.");
            return;
        }

        try
        {
            Ocupado = true;
            BusyMessage = "Registrando candado de agencia...";
            var usuarioId = _sesion?.UsuarioId ?? "admin";
            var r = await _mediador.Send(new RegistrarCierreContable(
                SucursalId, DateOnly.FromDateTime(FechaCierre.Value.Date), usuarioId,
                string.IsNullOrWhiteSpace(ComentarioCierre) ? null : ComentarioCierre.Trim()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess($"Candado al {FechaCierre:yyyy-MM-dd} registrado.");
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

    private async Task CargarSucursalesAsync(CancellationToken ct)
    {
        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new ListarSucursales(), ct);
            if (r.EsExitoso)
            {
                Sucursales.Clear();
                foreach (var s in r.Valor)
                {
                    Sucursales.Add(s);
                }

                if (SucursalId == Guid.Empty && Sucursales.Count > 0)
                {
                    SucursalId = Sucursales.FirstOrDefault(x => x.EsMatriz)?.Id
                        ?? Sucursales.FirstOrDefault(x => x.Codigo == "01")?.Id
                        ?? Sucursales[0].Id;
                }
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

    [RelayCommand]
    private async Task AbrirPeriodoAsync(CancellationToken ct)
    {
        if (Anio < 2000 || Anio > 2100 || Mes < 1 || Mes > 12)
        {
            _navigationStore?.ShowError("Año o mes inválido para reabrir.");
            return;
        }

        var anio = Anio;
        var mes = Mes;
        _navigationStore?.ShowConfirmation(
            title: "Reabrir período",
            message: $"¿Confirma reabrir el período {anio}-{mes:D2}? Se podrán registrar movimientos en ese mes nuevamente.",
            confirmText: "Reabrir período",
            confirmCommand: new AsyncRelayCommand(async token => await EjecutarAperturaPeriodoAsync(anio, mes, token)),
            isDanger: false,
            details:
            [
                ("Período:", $"{anio}-{mes:D2}"),
            ]);
        await Task.CompletedTask;
    }

    private async Task EjecutarAperturaPeriodoAsync(int anio, int mes, CancellationToken ct)
    {
        _navigationStore?.CloseModal();

        try
        {
            Ocupado = true;
            BusyMessage = "Reabriendo período...";
            var usuarioId = _sesion?.UsuarioId ?? "admin";
            var r = await _mediador.Send(new AbrirPeriodo(anio, mes, usuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess($"Período {anio}-{mes:D2} reabierto.");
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

    private async Task EjecutarCierrePeriodoAsync(int anio, int mes, CancellationToken ct)
    {
        _navigationStore?.CloseModal();

        try
        {
            Ocupado = true;
            BusyMessage = "Cerrando período...";
            var usuarioId = _sesion?.UsuarioId ?? "admin";
            var r = await _mediador.Send(new CerrarPeriodo(anio, mes, usuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess($"Período {anio}-{mes:D2} cerrado.");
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
