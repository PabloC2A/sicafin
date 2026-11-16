using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Application.Contabilidad.Consultas;
using SICAFIN.Application.Contabilidad.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.Presentation.Pagination;
using SICAFIN.Desktop.Presentation.Validation;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Contabilidad;

/// <summary>
/// Plan de cuentas SEPS y amarres contables: cuentas y cuenta de cada medio de pago.
/// </summary>
public sealed partial class PlanCuentasViewModel : ViewModelBase
{
    private long _revisionContexto;
    private Func<bool> CapturarContexto()
    {
        var vida = TokenVida; var version = _sesion.Version; var revision = _revisionContexto;
        return () => !vida.IsCancellationRequested && version == _sesion.Version && revision == _revisionContexto;
    }

    private Task<T> EnviarAsync<T>(IRequest<T> solicitud, CancellationToken ct)
        => SolicitudVigente.EnviarAsync(_mediador, solicitud, _sesion, CapturarContexto(), TokenVida, ct);

    private IAsyncRelayCommand CrearConfirmacionVigente(Func<CancellationToken, Task> ejecutar)
    {
        var vigente = CapturarContexto(); var cuenta = CuentaSeleccionada?.Codigo;
        return ConfirmacionVigente.Crear(_sesion, ejecutar, () => vigente() && !IsBusy && cuenta == CuentaSeleccionada?.Codigo, TokenVida);
    }

    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly NavigationStore _navigationStore;

    [ObservableProperty]
    private int _selectedTabIndex;

    public ObservableCollection<CuentaDto> Cuentas { get; } = [];
    public ObservableCollection<MapeoMedioPagoDto> MapeosMedios { get; } = [];
    public ObservableCollection<MedioPagoDto> MediosPago { get; } = [];

    [ObservableProperty]
    private string _searchText = string.Empty;

    public PaginadorLista<CuentaDto> PaginadorCuentas { get; } = new(8);

    public IEnumerable<CuentaDto> CuentasVisibles => string.IsNullOrWhiteSpace(SearchText)
        ? Cuentas
        : Cuentas.Where(c =>
            c.Codigo.Contains(SearchText.Trim(), StringComparison.OrdinalIgnoreCase) ||
            c.Nombre.Contains(SearchText.Trim(), StringComparison.OrdinalIgnoreCase) ||
            c.Tipo.Contains(SearchText.Trim(), StringComparison.OrdinalIgnoreCase));

    [ObservableProperty] private CuentaDto? _cuentaSeleccionada;

    // ── Nueva cuenta ──
    [ObservableProperty] private string _nuevaCuentaCodigo = string.Empty;
    [ObservableProperty] private string _nuevaCuentaNombre = string.Empty;
    [ObservableProperty] private bool _nuevaCuentaPosteable = true;
    [ObservableProperty] private bool _nuevaCuentaPermiteAsientoManual = true;

    // ── Nuevo mapeo medio de pago ──
    [ObservableProperty] private Guid _nuevoMapeoMedioId;
    [ObservableProperty] private string _nuevoMapeoCuenta = string.Empty;

    public PlanCuentasViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore)
    {
        BusyMessage = "Cargando plan de cuentas...";
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
        PrepararActividades();
        Cuentas.CollectionChanged += (_, _) => NotificarFiltroCuentas();
        MapeosMedios.CollectionChanged += (_, _) => NotificarEstadosCatalogos();
        MediosPago.CollectionChanged += (_, _) => NotificarEstadosCatalogos();
        IniciarCarga(CargarTodoAsync, _navigationStore.MostrarErrorInesperado);
    }

    private void NotificarFiltroCuentas()
    {
        PaginadorCuentas.RefrescarFuente(CuentasVisibles);
        OnPropertyChanged(nameof(CuentasVisibles));
        NotificarEstadosCatalogos();
    }

    partial void OnSearchTextChanged(string value) => NotificarFiltroCuentas();

    [RelayCommand]
    private void AplicarFiltro()
    {
        NotificarFiltroCuentas();
    }

    [RelayCommand]
    private void LimpiarFiltros()
    {
        SearchText = string.Empty;
    }

    partial void OnNuevaCuentaCodigoChanged(string value)
    {
        RevalidarSiTieneError(nameof(NuevaCuentaCodigo), ValidarNuevaCuenta);
        CrearCuentaCommand.NotifyCanExecuteChanged();
    }

    partial void OnNuevaCuentaNombreChanged(string value)
    {
        RevalidarSiTieneError(nameof(NuevaCuentaNombre), ValidarNuevaCuenta);
        CrearCuentaCommand.NotifyCanExecuteChanged();
    }

    partial void OnNuevoMapeoMedioIdChanged(Guid value)
    {
        RevalidarSiTieneError(nameof(NuevoMapeoMedioId), ValidarMapeoMedio);
        CrearMapeoMedioCommand.NotifyCanExecuteChanged();
    }

    partial void OnNuevoMapeoCuentaChanged(string value)
    {
        RevalidarSiTieneError(nameof(NuevoMapeoCuenta), ValidarMapeoMedio);
        CrearMapeoMedioCommand.NotifyCanExecuteChanged();
    }

    private bool PuedeCrearCuenta() =>
        PuedeEditarCuentas && ObtenerError(nameof(NuevaCuentaCodigo)) is null
        && ObtenerError(nameof(NuevaCuentaNombre)) is null;

    private bool PuedeCrearMapeoMedio() =>
        PuedeEditarMedios && ObtenerError(nameof(NuevoMapeoMedioId)) is null
        && ObtenerError(nameof(NuevoMapeoCuenta)) is null;

    private bool ValidarNuevaCuenta()
    {
        bool valido = ValidarRequerido(NuevaCuentaCodigo, nameof(NuevaCuentaCodigo), "código");
        valido &= ValidarRequerido(NuevaCuentaNombre, nameof(NuevaCuentaNombre), "nombre");
        return valido;
    }

    private bool ValidarMapeoMedio()
    {
        bool valido = ValidarSeleccion(NuevoMapeoMedioId, nameof(NuevoMapeoMedioId), TextosValidacion.ElijaFormaPago);

        valido &= ValidarRequerido(NuevoMapeoCuenta, nameof(NuevoMapeoCuenta), "cuenta");
        return valido;
    }

    private string UsuarioActual() => _sesion.UsuarioId;

    [RelayCommand]
    private async Task RefrescarAsync(CancellationToken ct)
    {
        await CargarTodoAsync(ct);
    }

    [RelayCommand(CanExecute = nameof(PuedeCrearCuenta))]
    private async Task CrearCuentaAsync(CancellationToken ct)
    {
        if (!ValidarNuevaCuenta())
        {
            CrearCuentaCommand.NotifyCanExecuteChanged();
            return;
        }

        if (!PuedeEditarCuentas) return;
        await EjecutarOperacionAsync(async () =>
        {
            var r = await EnviarAsync(new CrearCuentaContable(
                NuevaCuentaCodigo.Trim(), NuevaCuentaNombre.Trim(),
                NuevaCuentaPosteable, UsuarioActual(), NuevaCuentaPermiteAsientoManual), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.MostrarExito($"Cuenta {NuevaCuentaCodigo.Trim()} creada.");
            NuevaCuentaCodigo = string.Empty;
            NuevaCuentaNombre = string.Empty;
            await CargarCuentasAsync(ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Creando cuenta contable...");
    }

    [RelayCommand(CanExecute = nameof(PuedeEditarCuentas))]
    private async Task DesactivarCuentaAsync(string codigo, CancellationToken ct)
    {
        if (!PuedeEditarCuentas) return;
        var cod = codigo;
        _navigationStore.ConfirmarDesactivar(
            title: "Desactivar cuenta",
            message: $"¿Confirma desactivar la cuenta {cod}? Su historial se conservará; debe estar libre de asignaciones contables.",
            confirmCommand: CrearConfirmacionVigente(async token => await EjecutarDesactivarCuentaAsync(cod, token)),
            details:
            [
                ("Cuenta:", cod),
            ]);
        await Task.CompletedTask;
    }

    private async Task EjecutarDesactivarCuentaAsync(string codigo, CancellationToken ct)
    {
        if (!PuedeEditarCuentas) return;
        _navigationStore.CloseModal();

        await EjecutarOperacionAsync(async () =>
        {
            var r = await EnviarAsync(new DesactivarCuentaContable(codigo, UsuarioActual()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.MostrarExito($"Cuenta {codigo} desactivada.");
            await CargarCuentasAsync(ct);
        }, _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand(CanExecute = nameof(PuedeCrearMapeoMedio))]
    private async Task CrearMapeoMedioAsync(CancellationToken ct)
    {
        if (!ValidarMapeoMedio())
        {
            CrearMapeoMedioCommand.NotifyCanExecuteChanged();
            return;
        }

        if (!PuedeEditarMedios) return;
        await EjecutarOperacionAsync(async () =>
        {
            var r = await EnviarAsync(new CrearMapeoMedioPago(
                NuevoMapeoMedioId, NuevoMapeoCuenta.Trim(), UsuarioActual()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.MostrarExito("Cuenta asignada a la forma de pago.");
            NuevoMapeoCuenta = string.Empty;
            await CargarMapeosMediosAsync(ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Asignando cuenta a la forma de pago...");
    }

    private async Task CargarTodoAsync(CancellationToken ct)
    {
        _revisionContexto++;
        await EjecutarOperacionAsync(async () =>
        {
            await CargarCuentasAsync(ct);
            await CargarMapeosMediosAsync(ct);
            await CargarActividadesAsync(ct);
        }, _navigationStore.MostrarErrorInesperado);
    }

    private Task<bool> CargarCuentasAsync(CancellationToken ct) => CargarCatalogoAsync(
        Cuentas, () => EnviarAsync(new ListarPlanCuentas(false), ct),
        error => ErrorCuentas = error, "No se pudieron consultar las cuentas contables.", ct);

    private async Task CargarMapeosMediosAsync(CancellationToken ct)
    {
        await CargarCatalogoAsync(MapeosMedios, () => EnviarAsync(new ListarMapeosMediosPago(), ct),
            error => ErrorMapeosMedios = error, "No se pudieron consultar las cuentas asignadas a medios de pago.", ct);
        var cargado = await CargarCatalogoAsync(MediosPago, () => EnviarAsync(new ListarMediosPago(SoloActivos: true), ct),
            error => ErrorMediosPago = error, "No se pudieron consultar los medios de pago.", ct);
        if (cargado && !MediosPago.Any(m => m.Id == NuevoMapeoMedioId))
            NuevoMapeoMedioId = MediosPago.FirstOrDefault()?.Id ?? Guid.Empty;
    }

    private async Task<bool> CargarCatalogoAsync<T>(ObservableCollection<T> destino,
        Func<Task<SICAFIN.Domain.Common.Resultado<IReadOnlyList<T>>>> consulta,
        Action<string?> asignarError, string mensaje, CancellationToken ct)
    {
        asignarError(null);
        try
        {
            var resultado = await consulta();
            ct.ThrowIfCancellationRequested();
            if (!resultado.EsExitoso)
            {
                asignarError(mensaje + " Se conservan los datos previos, si existen.");
                _navigationStore.MostrarErrores(resultado.Errores);
                return false;
            }
            destino.Clear();
            foreach (var item in resultado.Valor) destino.Add(item);
            return true;
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            asignarError(mensaje + " Intente actualizar nuevamente.");
            _navigationStore.MostrarErrorInesperado(ex);
            return false;
        }
    }
}
