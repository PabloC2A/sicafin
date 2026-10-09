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
/// Plan de cuentas SEPS y amarres contables: cuentas, mapeos
/// producto/operación y mapeos de medios de pago.
/// </summary>
public sealed partial class PlanCuentasViewModel : ViewModelBase
{
    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly NavigationStore _navigationStore;

    [ObservableProperty]
    private int _selectedTabIndex;

    public ObservableCollection<CuentaDto> Cuentas { get; } = [];
    public ObservableCollection<MapeoContableDto> Mapeos { get; } = [];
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

    // ── Nuevo mapeo producto/operación ──
    [ObservableProperty] private string _nuevoMapeoOperacion = string.Empty;
    [ObservableProperty] private string? _nuevoMapeoProductoId;
    [ObservableProperty] private string _nuevoMapeoDebe = string.Empty;
    [ObservableProperty] private string _nuevoMapeoHaber = string.Empty;
    [ObservableProperty] private string? _nuevoMapeoDescripcion;

    // ── Nuevo mapeo medio de pago ──
    [ObservableProperty] private Guid _nuevoMapeoMedioId;
    [ObservableProperty] private string _nuevoMapeoCuenta = string.Empty;

    public PlanCuentasViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore)
    {
        BusyMessage = "Cargando plan de cuentas...";
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
        Cuentas.CollectionChanged += (_, _) => NotificarFiltroCuentas();
        Mapeos.CollectionChanged += (_, _) => NotificarEstadosCatalogos();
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

    partial void OnNuevoMapeoOperacionChanged(string value)
    {
        RevalidarSiTieneError(nameof(NuevoMapeoOperacion), ValidarMapeo);
        CrearMapeoCommand.NotifyCanExecuteChanged();
    }

    partial void OnNuevoMapeoProductoIdChanged(string? value)
    {
        RevalidarSiTieneError(nameof(NuevoMapeoProductoId), ValidarMapeo);
        CrearMapeoCommand.NotifyCanExecuteChanged();
    }

    partial void OnNuevoMapeoDebeChanged(string value)
    {
        RevalidarSiTieneError(nameof(NuevoMapeoDebe), ValidarMapeo);
        CrearMapeoCommand.NotifyCanExecuteChanged();
    }

    partial void OnNuevoMapeoHaberChanged(string value)
    {
        RevalidarSiTieneError(nameof(NuevoMapeoHaber), ValidarMapeo);
        CrearMapeoCommand.NotifyCanExecuteChanged();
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
        ObtenerError(nameof(NuevaCuentaCodigo)) is null
        && ObtenerError(nameof(NuevaCuentaNombre)) is null;

    private bool PuedeCrearMapeo() =>
        ObtenerError(nameof(NuevoMapeoOperacion)) is null
        && ObtenerError(nameof(NuevoMapeoProductoId)) is null
        && ObtenerError(nameof(NuevoMapeoDebe)) is null
        && ObtenerError(nameof(NuevoMapeoHaber)) is null;

    private bool PuedeCrearMapeoMedio() =>
        ObtenerError(nameof(NuevoMapeoMedioId)) is null
        && ObtenerError(nameof(NuevoMapeoCuenta)) is null;

    private bool ValidarNuevaCuenta()
    {
        bool valido = ValidarRequerido(NuevaCuentaCodigo, nameof(NuevaCuentaCodigo), "código");
        valido &= ValidarRequerido(NuevaCuentaNombre, nameof(NuevaCuentaNombre), "nombre");
        return valido;
    }

    private bool ValidarMapeo()
    {
        bool valido = ValidarRequerido(NuevoMapeoOperacion, nameof(NuevoMapeoOperacion), "operación");
        valido &= ValidarRequerido(NuevoMapeoDebe, nameof(NuevoMapeoDebe), "cuenta al debe");
        valido &= ValidarRequerido(NuevoMapeoHaber, nameof(NuevoMapeoHaber), "cuenta al haber");
        valido &= ValidarProductoIdMapeo();
        return valido;
    }

    private bool ValidarProductoIdMapeo()
    {
        if (string.IsNullOrWhiteSpace(NuevoMapeoProductoId))
        {
            AsignarError(nameof(NuevoMapeoProductoId), null);
            return true;
        }

        bool valido = Guid.TryParse(NuevoMapeoProductoId.Trim(), out _);
        AsignarError(
            nameof(NuevoMapeoProductoId),
            valido ? null : "Código de tipo de cuenta inválido (vacío = aplica a todos).");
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

        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new CrearCuentaContable(
                NuevaCuentaCodigo.Trim(), NuevaCuentaNombre.Trim(),
                NuevaCuentaPosteable, UsuarioActual()), ct);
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

    [RelayCommand]
    private async Task DesactivarCuentaAsync(string codigo, CancellationToken ct)
    {
        var cod = codigo;
        _navigationStore.ConfirmarDesactivar(
            title: "Desactivar cuenta",
            message: $"¿Confirma desactivar la cuenta {cod}? Solo se permite sin movimientos.",
            confirmCommand: new AsyncRelayCommand(async token => await EjecutarDesactivarCuentaAsync(cod, token)),
            details:
            [
                ("Cuenta:", cod),
            ]);
        await Task.CompletedTask;
    }

    private async Task EjecutarDesactivarCuentaAsync(string codigo, CancellationToken ct)
    {
        _navigationStore.CloseModal();

        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new DesactivarCuentaContable(codigo, UsuarioActual()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.MostrarExito($"Cuenta {codigo} desactivada.");
            await CargarCuentasAsync(ct);
        }, _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand(CanExecute = nameof(PuedeCrearMapeo))]
    private async Task CrearMapeoAsync(CancellationToken ct)
    {
        if (!ValidarMapeo())
        {
            CrearMapeoCommand.NotifyCanExecuteChanged();
            return;
        }

        // ValidarMapeo ya garantizó el formato; vacío = mapeo global.
        Guid productoId = Guid.Empty;
        if (!string.IsNullOrWhiteSpace(NuevoMapeoProductoId)
            && !Guid.TryParse(NuevoMapeoProductoId.Trim(), out productoId))
        {
            productoId = Guid.Empty;
        }

        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new CrearMapeoContable(
                productoId, NuevoMapeoOperacion.Trim(),
                NuevoMapeoDebe.Trim(), NuevoMapeoHaber.Trim(),
                string.IsNullOrWhiteSpace(NuevoMapeoDescripcion) ? null : NuevoMapeoDescripcion.Trim(),
                UsuarioActual()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.MostrarExito($"Equivalencia {NuevoMapeoOperacion.Trim().ToUpperInvariant()} creada.");
            NuevoMapeoOperacion = string.Empty;
            NuevoMapeoProductoId = null;
            NuevoMapeoDebe = string.Empty;
            NuevoMapeoHaber = string.Empty;
            NuevoMapeoDescripcion = null;
            await CargarMapeosAsync(ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Creando equivalencia contable...");
    }

    [RelayCommand(CanExecute = nameof(PuedeCrearMapeoMedio))]
    private async Task CrearMapeoMedioAsync(CancellationToken ct)
    {
        if (!ValidarMapeoMedio())
        {
            CrearMapeoMedioCommand.NotifyCanExecuteChanged();
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new CrearMapeoMedioPago(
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
        await EjecutarOperacionAsync(async () =>
        {
            await CargarCuentasAsync(ct);
            await CargarMapeosAsync(ct);
            await CargarMapeosMediosAsync(ct);
        }, _navigationStore.MostrarErrorInesperado);
    }

    private Task<bool> CargarCuentasAsync(CancellationToken ct) => CargarCatalogoAsync(
        Cuentas, () => _mediador.Send(new ListarPlanCuentas(false), ct),
        error => ErrorCuentas = error, "No se pudieron consultar las cuentas contables.", ct);

    private Task<bool> CargarMapeosAsync(CancellationToken ct) => CargarCatalogoAsync(
        Mapeos, () => _mediador.Send(new ListarMapeosContables(), ct),
        error => ErrorEquivalencias = error, "No se pudieron consultar las equivalencias contables.", ct);

    private async Task CargarMapeosMediosAsync(CancellationToken ct)
    {
        await CargarCatalogoAsync(MapeosMedios, () => _mediador.Send(new ListarMapeosMediosPago(), ct),
            error => ErrorMapeosMedios = error, "No se pudieron consultar las cuentas asignadas a medios de pago.", ct);
        var cargado = await CargarCatalogoAsync(MediosPago, () => _mediador.Send(new ListarMediosPago(SoloActivos: true), ct),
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
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            asignarError(mensaje + " Intente actualizar nuevamente.");
            _navigationStore.MostrarErrorInesperado(ex);
            return false;
        }
    }
}
