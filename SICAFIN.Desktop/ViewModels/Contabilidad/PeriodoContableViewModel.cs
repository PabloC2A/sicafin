using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Common;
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
public sealed partial class PeriodoContableViewModel : ViewModelBase
{
    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly NavigationStore _navigationStore;

    [ObservableProperty]
    private int _anio;

    [ObservableProperty]
    private int _mes;

    [ObservableProperty]
    private Guid _sucursalId;

    [ObservableProperty]
    private DateTime? _fechaCierre;

    [ObservableProperty]
    private string? _comentarioCierre;

    public ObservableCollection<SucursalDto> Sucursales { get; } = [];

    public PeriodoContableViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore, IFechaOperativa fecha)
    {
        BusyMessage = "Procesando cierre...";
        Anio = fecha.Hoy.Year;
        Mes = fecha.Hoy.Month;
        FechaCierre = fecha.Ahora.Date;
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
        IniciarCarga(CargarSucursalesAsync, _navigationStore.MostrarErrorInesperado);
    }

    partial void OnAnioChanged(int value) => RevalidarPeriodoEnVivo();

    partial void OnMesChanged(int value) => RevalidarPeriodoEnVivo();

    partial void OnSucursalIdChanged(Guid value)
    {
        RevalidarSiTieneError(nameof(SucursalId), ValidarSucursal);
        CerrarAgenciaCommand.NotifyCanExecuteChanged();
    }

    partial void OnFechaCierreChanged(DateTime? value)
    {
        RevalidarSiTieneError(nameof(FechaCierre), ValidarFechaCierre);
        CerrarAgenciaCommand.NotifyCanExecuteChanged();
    }

    private void RevalidarPeriodoEnVivo()
    {
        if (ObtenerError(nameof(Anio)) is null && ObtenerError(nameof(Mes)) is null)
        {
            return;
        }

        ValidarAnioMes("Año o mes inválido para el cierre.");
        CerrarPeriodoCommand.NotifyCanExecuteChanged();
        AbrirPeriodoCommand.NotifyCanExecuteChanged();
    }

    private bool PuedeCerrarPeriodo() =>
        ObtenerError(nameof(Anio)) is null && ObtenerError(nameof(Mes)) is null;

    private bool PuedeCerrarAgencia() =>
        ObtenerError(nameof(SucursalId)) is null && ObtenerError(nameof(FechaCierre)) is null;

    private bool PuedeAbrirPeriodo() =>
        ObtenerError(nameof(Anio)) is null && ObtenerError(nameof(Mes)) is null;

    private bool ValidarAnioMes(string mensaje)
    {
        bool valido = Anio >= 2000 && Anio <= 2100 && Mes >= 1 && Mes <= 12;
        AsignarError(nameof(Anio), valido ? null : mensaje);
        AsignarError(nameof(Mes), valido ? null : mensaje);
        return valido;
    }

    private bool ValidarSucursal()
    {
        bool valido = SucursalId != Guid.Empty;
        AsignarError(nameof(SucursalId), valido ? null : "Seleccione la agencia para el candado.");
        return valido;
    }

    private bool ValidarFechaCierre()
    {
        bool valido = FechaCierre is not null;
        AsignarError(nameof(FechaCierre), valido ? null : "Seleccione la fecha del candado.");
        return valido;
    }

    [RelayCommand(CanExecute = nameof(PuedeCerrarPeriodo))]
    private async Task CerrarPeriodoAsync(CancellationToken ct)
    {
        if (!ValidarAnioMes("Año o mes inválido para el cierre."))
        {
            CerrarPeriodoCommand.NotifyCanExecuteChanged();
            AbrirPeriodoCommand.NotifyCanExecuteChanged();
            return;
        }

        var anio = Anio;
        var mes = Mes;
        _navigationStore.ShowConfirmation(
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

    [RelayCommand(CanExecute = nameof(PuedeCerrarAgencia))]
    private async Task CerrarAgenciaAsync(CancellationToken ct)
    {
        bool valido = ValidarSucursal();
        valido &= ValidarFechaCierre();
        if (!valido)
        {
            CerrarAgenciaCommand.NotifyCanExecuteChanged();
            return;
        }

        var fecha = FechaCierre;
        if (fecha is null)
        {
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = _sesion.UsuarioId;
            var r = await _mediador.Send(new RegistrarCierreContable(
                SucursalId, DateOnly.FromDateTime(fecha.Value.Date), usuarioId,
                string.IsNullOrWhiteSpace(ComentarioCierre) ? null : ComentarioCierre.Trim()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.ShowSuccess($"Candado al {FechaCierre:yyyy-MM-dd} registrado.");
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Registrando candado de agencia...");
    }

    private async Task CargarSucursalesAsync(CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {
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
        }, _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand(CanExecute = nameof(PuedeAbrirPeriodo))]
    private async Task AbrirPeriodoAsync(CancellationToken ct)
    {
        if (!ValidarAnioMes("Año o mes inválido para reabrir."))
        {
            CerrarPeriodoCommand.NotifyCanExecuteChanged();
            AbrirPeriodoCommand.NotifyCanExecuteChanged();
            return;
        }

        var anio = Anio;
        var mes = Mes;
        _navigationStore.ShowConfirmation(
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
        _navigationStore.CloseModal();

        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = _sesion.UsuarioId;
            var r = await _mediador.Send(new AbrirPeriodo(anio, mes, usuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.ShowSuccess($"Período {anio}-{mes:D2} reabierto.");
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Reabriendo período...");
    }

    private async Task EjecutarCierrePeriodoAsync(int anio, int mes, CancellationToken ct)
    {
        _navigationStore.CloseModal();

        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = _sesion.UsuarioId;
            var r = await _mediador.Send(new CerrarPeriodo(anio, mes, usuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.ShowSuccess($"Período {anio}-{mes:D2} cerrado.");
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Cerrando período...");
    }
}
