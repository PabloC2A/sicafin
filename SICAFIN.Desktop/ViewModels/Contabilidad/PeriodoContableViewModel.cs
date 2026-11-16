using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Desktop.Navigation.Routes;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Contabilidad;

/// <summary>
/// Cierre de período mensual y candado contable por agencia.
/// </summary>
public sealed partial class PeriodoContableViewModel : ViewModelBase
{
    private Func<bool> CapturarContexto(bool incluirSeleccion = true)
    {
        var vida = TokenVida; var version = _sesion.Version; var anio = Anio; var mes = Mes; var agencia = SucursalId;
        return () => !vida.IsCancellationRequested && version == _sesion.Version && (!incluirSeleccion || (anio == Anio && mes == Mes && agencia == SucursalId));
    }

    private Task<T> EnviarAsync<T>(IRequest<T> solicitud, CancellationToken ct)
        => SolicitudVigente.EnviarAsync(_mediador, solicitud, _sesion, CapturarContexto(solicitud is not ListarSucursales), TokenVida, ct);

    private IAsyncRelayCommand CrearConfirmacionVigente(Func<CancellationToken, Task> ejecutar)
    {
        var vigente = CapturarContexto();
        return ConfirmacionVigente.Crear(_sesion, ejecutar, () => vigente() && !IsBusy, TokenVida);
    }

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
        Sucursales.CollectionChanged += (_, _) => NotificarEstadoSucursal();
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

        ValidarAnioMes("Elija un año y mes válidos.");
        CerrarPeriodoCommand.NotifyCanExecuteChanged();
        AbrirPeriodoCommand.NotifyCanExecuteChanged();
    }

    private bool PuedeCerrarPeriodo() =>
        PuedeGestionar && ObtenerError(nameof(Anio)) is null && ObtenerError(nameof(Mes)) is null;

    [ObservableProperty] private bool _fechaCierreInvalida;
    partial void OnFechaCierreInvalidaChanged(bool value) => CerrarAgenciaCommand.NotifyCanExecuteChanged();

    private bool PuedeCerrarAgencia() =>
        PuedeGestionar && PuedeEditarSucursal && !FechaCierreInvalida && ObtenerError(nameof(SucursalId)) is null && ObtenerError(nameof(FechaCierre)) is null;

    private bool PuedeAbrirPeriodo() =>
        PuedeGestionar && ObtenerError(nameof(Anio)) is null && ObtenerError(nameof(Mes)) is null;

    private bool ValidarAnioMes(string mensaje)
    {
        bool valido = Anio >= 2000 && Anio <= 2100 && Mes >= 1 && Mes <= 12;
        AsignarError(nameof(Anio), valido ? null : mensaje);
        AsignarError(nameof(Mes), valido ? null : mensaje);
        return valido;
    }

    private bool ValidarSucursal()
    {
        return ValidarSeleccion(SucursalId, nameof(SucursalId), "Elija la sucursal para el cierre.");
    }

    private bool ValidarFechaCierre()
    {
        bool valido = FechaCierre is not null && !FechaCierreInvalida;
        AsignarError(nameof(FechaCierre), valido ? null : "Elija la fecha del cierre.");
        return valido;
    }

    [RelayCommand(CanExecute = nameof(PuedeCerrarPeriodo))]
    private async Task CerrarPeriodoAsync(CancellationToken ct)
    {
        if (!ValidarAnioMes("Elija un año y mes válidos."))
        {
            CerrarPeriodoCommand.NotifyCanExecuteChanged();
            AbrirPeriodoCommand.NotifyCanExecuteChanged();
            return;
        }

        if (!PuedeGestionar) return;
        var anio = Anio;
        var mes = Mes;
        _navigationStore.ShowConfirmation(
            title: "Cierre de período",
            message: $"¿Confirma cerrar el período {anio}-{mes:D2}? No se podrán registrar movimientos en ese mes.",
            confirmText: "Cerrar período",
            confirmCommand: ConfirmarUnaVez(token => EjecutarCierrePeriodoAsync(anio, mes, token)),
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

        if (!PuedeGestionar || !PuedeEditarSucursal || !Sucursales.Any(s => s.Id == SucursalId)) return;
        var agencia = Sucursales.First(s => s.Id == SucursalId);
        var comando = new RegistrarCierreContable(agencia.Id, DateOnly.FromDateTime(fecha.Value.Date), _sesion.UsuarioId,
            string.IsNullOrWhiteSpace(ComentarioCierre) ? null : ComentarioCierre.Trim());
        var registrado = false;
        _navigationStore.ShowConfirmation("Registrar cierre contable por agencia",
            "Se bloquearán las operaciones de esta agencia con fecha valor hasta la fecha indicada, inclusive. Esta acción es independiente del período mensual y del cierre operativo diario.",
            "Registrar cierre", CrearConfirmacionVigente(async token =>
            {
                if (registrado || !PuedeGestionar || SucursalId != comando.SucursalId || _sesion.UsuarioId != comando.UsuarioId) return;
                _navigationStore.CloseModal();
                await EjecutarOperacionAsync(async () =>
                {
                    var resultado = await EnviarAsync(comando, token);
                    if (!resultado.EsExitoso) { _navigationStore.MostrarErrores(resultado.Errores); return; }
                    registrado = true;
                    ResultadoCierre = $"Cierre al {comando.FechaCierre:yyyy-MM-dd} registrado para {agencia.Nombre}. Consulte el historial para revisar el bloqueo vigente.";
                    _navigationStore.MostrarExito($"Cierre al {comando.FechaCierre:yyyy-MM-dd} registrado.");
                }, _navigationStore.MostrarErrorInesperado, mensaje: "Registrando cierre contable…");
            }), true, [("Agencia:", agencia.Nombre), ("Fecha del cierre:", comando.FechaCierre.ToString("dd/MM/yyyy", System.Globalization.CultureInfo.CurrentCulture)), ("Comentario:", comando.Comentario ?? "Sin comentario")]);
    }

    private async Task CargarSucursalesAsync(CancellationToken ct)
    {
        if (IsBusy) return;
        ErrorSucursales = null;
        await EjecutarOperacionAsync(async () =>
        {
            var r = await EnviarAsync(new ListarSucursales(), ct);
            ct.ThrowIfCancellationRequested();
            if (!r.EsExitoso)
            {
                ErrorSucursales = "No se pudieron consultar las sucursales. Intente actualizar nuevamente.";
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }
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
        }, ex =>
        {
            ErrorSucursales = "No se pudieron consultar las sucursales. Intente actualizar nuevamente.";
            _navigationStore.MostrarErrorInesperado(ex);
        });
    }

    [RelayCommand(CanExecute = nameof(PuedeAbrirPeriodo))]
    private async Task AbrirPeriodoAsync(CancellationToken ct)
    {
        if (!ValidarAnioMes("Elija un año y mes válidos."))
        {
            CerrarPeriodoCommand.NotifyCanExecuteChanged();
            AbrirPeriodoCommand.NotifyCanExecuteChanged();
            return;
        }

        if (!PuedeGestionar) return;
        var anio = Anio;
        var mes = Mes;
        _navigationStore.ShowConfirmation(
            title: "Reabrir período",
            message: $"¿Confirma reabrir el período {anio}-{mes:D2}? Se podrán registrar movimientos en ese mes nuevamente.",
            confirmText: "Reabrir período",
            confirmCommand: ConfirmarUnaVez(token => EjecutarAperturaPeriodoAsync(anio, mes, token)),
            isDanger: false,
            details:
            [
                ("Período:", $"{anio}-{mes:D2}"),
            ]);
        await Task.CompletedTask;
    }

    private async Task<bool> EjecutarAperturaPeriodoAsync(int anio, int mes, CancellationToken ct)
    {
        if (!PuedeGestionar) return false;
        _navigationStore.CloseModal();

        var registrado = false;
        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = _sesion.UsuarioId;
            var r = await EnviarAsync(new AbrirPeriodo(anio, mes, usuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            registrado = true;
            _navigationStore.MostrarExito($"Período {anio}-{mes:D2} reabierto.");
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Reabriendo período...");
        return registrado;
    }

    private async Task<bool> EjecutarCierrePeriodoAsync(int anio, int mes, CancellationToken ct)
    {
        if (!PuedeGestionar) return false;
        _navigationStore.CloseModal();

        var registrado = false;
        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = _sesion.UsuarioId;
            var r = await EnviarAsync(new CerrarPeriodo(anio, mes, usuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            registrado = true;
            _navigationStore.MostrarExito($"Período {anio}-{mes:D2} cerrado.");
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Cerrando período...");
        return registrado;
    }
    public bool PuedeGestionar => !TokenVida.IsCancellationRequested && !IsBusy && _sesion.Tiene(Permisos.ContabilidadCerrar);
    public bool PuedeVerHistorial => _sesion.Tiene(Permisos.ContabilidadConsultar);
    [ObservableProperty] private string? _resultadoCierre;
    public bool HayResultadoCierre => !string.IsNullOrWhiteSpace(ResultadoCierre);
    partial void OnResultadoCierreChanged(string? value) => OnPropertyChanged(nameof(HayResultadoCierre));
    [RelayCommand]
    private void VerHistorial()
    {
        if (PuedeVerHistorial) _navigationStore.SolicitarNavegacion(Rutas.CierresContables, SucursalId);
    }
    private IAsyncRelayCommand ConfirmarUnaVez(Func<CancellationToken, Task<bool>> operacion)
        => CrearConfirmacionVigente(async token => { await operacion(token); });

}
