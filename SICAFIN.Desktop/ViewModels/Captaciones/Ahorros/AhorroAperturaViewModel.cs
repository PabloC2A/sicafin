using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Common;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Ahorros.Consultas;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Productos.Consultas;
using SICAFIN.Application.Productos.Dtos;
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Dialogs;

namespace SICAFIN.Desktop.ViewModels.Captaciones.Ahorros;

/// <summary>
/// Apertura de libreta (equivale al create de savings-account de Mifos):
/// socio + producto + depósito inicial opcional.
/// </summary>
public sealed partial class AhorroAperturaViewModel : ViewModelBase
{
    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly NavigationStore _navigationStore;
    private readonly IDialogService _dialogos;
    private readonly IFechaOperativa _fecha;

    [ObservableProperty]
    private ClienteDto? _socio;

    [ObservableProperty]
    private Guid _productoId;

    [ObservableProperty]
    private decimal? _depositoInicial;

    [ObservableProperty]
    private int? _plazoDias;

    [ObservableProperty]
    private TurnoCajaDto? _turnoActivo;

    public ObservableCollection<ProductoAhorroDto> Productos { get; } = [];

    public ProductoAhorroDto? ProductoSeleccionado =>
        Productos.FirstOrDefault(p => p.Id == ProductoId);

    public bool EsPlazoFijo => ProductoSeleccionado?.Tipo == "PlazoFijo";

    public int PlazoSugerido => (ProductoSeleccionado?.PlazoMeses ?? 0) * 30;

    public string VencimientoTexto => !EsPlazoFijo || PlazoDias is null or <= 0
        ? string.Empty
        : $"Vence el {_fecha.Hoy.AddDays(PlazoDias.Value):dd/MM/yyyy} ({PlazoDias} días)";

    public string TurnoTexto => TurnoActivo is null
        ? "Sin turno abierto (el depósito inicial en efectivo exige abrir turno de caja)"
        : "Turno de caja abierto";

    /// <summary>Texto inline bajo el selector de socio (sin control bindeado).</summary>
    public string? ErrorSocio => ObtenerError(nameof(Socio));

    public AhorroAperturaViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore, IFechaOperativa fecha, IDialogService dialogos)
    {
        BusyMessage = "Abriendo libreta...";
        _fecha = fecha;
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
        _dialogos = dialogos;
        IniciarCarga(CargarCatalogosAsync, _navigationStore.MostrarErrorInesperado);
    }

    partial void OnTurnoActivoChanged(TurnoCajaDto? value) => OnPropertyChanged(nameof(TurnoTexto));

    partial void OnProductoIdChanged(Guid value)
    {
        OnPropertyChanged(nameof(ProductoSeleccionado));
        OnPropertyChanged(nameof(EsPlazoFijo));
        OnPropertyChanged(nameof(PlazoSugerido));
        OnPropertyChanged(nameof(VencimientoTexto));
        if (EsPlazoFijo && PlazoDias is null && PlazoSugerido > 0)
            PlazoDias = PlazoSugerido;
        RevalidarSiTieneError(nameof(ProductoId), ValidarProducto);
        RevalidarSiTieneError(nameof(DepositoInicial), ValidarDeposito);
        if (EsPlazoFijo)
        {
            RevalidarSiTieneError(nameof(PlazoDias), ValidarPlazoDpf);
        }

        RegistrarCommand.NotifyCanExecuteChanged();
    }

    partial void OnSocioChanged(ClienteDto? value)
    {
        RevalidarSiTieneError(nameof(Socio), ValidarSocio);
        RegistrarCommand.NotifyCanExecuteChanged();
    }

    partial void OnDepositoInicialChanged(decimal? value)
    {
        RevalidarSiTieneError(nameof(DepositoInicial), ValidarDeposito);
        if (EsPlazoFijo)
        {
            RevalidarSiTieneError(nameof(DepositoInicial), ValidarMontoDpf);
        }

        RegistrarCommand.NotifyCanExecuteChanged();
    }

    partial void OnPlazoDiasChanged(int? value)
    {
        OnPropertyChanged(nameof(VencimientoTexto));
        RevalidarSiTieneError(nameof(PlazoDias), ValidarPlazoDpf);
        RegistrarCommand.NotifyCanExecuteChanged();
    }

    protected override void AlCambiarError(string propiedad)
    {
        OnPropertyChanged(nameof(ErrorSocio));
    }

    private bool PuedeRegistrar() => !HasErrors;

    private bool ValidarFormulario()
    {
        LimpiarErrores();

        bool valido = ValidarSocio();
        valido &= ValidarProducto();
        valido &= ValidarDeposito();
        if (EsPlazoFijo)
        {
            valido &= ValidarMontoDpf();
            valido &= ValidarPlazoDpf();
        }

        return valido;
    }

    private bool ValidarSocio()
    {
        bool valido = Socio is not null;
        AsignarError(nameof(Socio), valido ? null : "Debe seleccionar un socio aprobado.");
        return valido;
    }

    private bool ValidarProducto()
    {
        bool valido = ProductoId != Guid.Empty;
        AsignarError(nameof(ProductoId), valido ? null : "Debe seleccionar un producto de ahorro.");
        return valido;
    }

    private bool ValidarDeposito()
    {
        bool valido = DepositoInicial is null or >= 0;
        AsignarError(nameof(DepositoInicial), valido ? null : "El depósito inicial no puede ser negativo.");
        return valido;
    }

    private bool ValidarMontoDpf()
    {
        bool valido = DepositoInicial is > 0;
        AsignarError(nameof(DepositoInicial), valido ? null : "El DPF exige un monto mayor a cero.");
        return valido;
    }

    private bool ValidarPlazoDpf()
    {
        bool valido = PlazoDias is > 0;
        AsignarError(nameof(PlazoDias), valido ? null : "El DPF exige el plazo en días.");
        return valido;
    }

    [RelayCommand]
    private void AbrirSelectorSocio()
    {
        _dialogos.MostrarSelectorSocio(
            socio =>
            {
                if (!socio.EstaActivo)
                {
                    _navigationStore.ShowError($"El socio está en estado '{socio.Estado}'. Solo se admiten socios activos.");
                    return;
                }

                Socio = socio;
            },
            string.Empty);
    }

    [RelayCommand(CanExecute = nameof(PuedeRegistrar))]
    private async Task RegistrarAsync(CancellationToken ct)
    {
        if (!ValidarFormulario())
        {
            RegistrarCommand.NotifyCanExecuteChanged();
            return;
        }

        var socio = Socio;
        if (socio is null)
        {
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = _sesion.UsuarioId;
            if (EsPlazoFijo)
            {
                await RegistrarDpfAsync(usuarioId, ct);
                return;
            }

            // Apertura y depósito inicial van en UN solo comando (una transacción):
            // si el depósito no procede, la libreta no se abre.
            Guid? medioEfectivo = null;
            if (DepositoInicial is > 0)
            {
                await CargarTurnoAsync(ct);
                medioEfectivo = await ResolverMedioEfectivoAsync(ct);
                if (medioEfectivo is null)
                {
                    return;
                }
            }

            var r = await _mediador.Send(new AbrirCuentaAhorro(
                socio.Id, ProductoId, usuarioId,
                DepositoInicial is > 0 ? DepositoInicial : null,
                medioEfectivo,
                TurnoActivo?.Id), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            var nuevaCuentaId = r.Valor;
            _navigationStore.ShowSuccess(
                DepositoInicial is > 0
                    ? $"Libreta de ahorro creada con depósito inicial de $ {DepositoInicial.Value:N2}."
                    : "Libreta de ahorro creada exitosamente.",
                "Apertura exitosa");

        var cuentas = await _mediador.Send(new ListarCuentasAhorro(Socio!.Id), ct);
            var nueva = cuentas.EsExitoso
                ? cuentas.Valor.FirstOrDefault(c => c.Id == nuevaCuentaId)
                    ?? (cuentas.Valor.Count > 0 ? cuentas.Valor[^1] : null)
                : null;
            if (nueva is null)
            {
                _navigationStore.SolicitarNavegacion(Rutas.Ahorros);
                return;
            }

            _navigationStore.SolicitarNavegacion(Rutas.Ahorros, nueva.NumeroCuenta);
        }, _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand]
    private void Cancelar()
    {
        _navigationStore.SolicitarNavegacion(Rutas.Ahorros);
    }

    private async Task RegistrarDpfAsync(string usuarioId, CancellationToken ct)
    {
        if (DepositoInicial is null or <= 0)
        {
            AsignarError(nameof(DepositoInicial), "El DPF exige un monto mayor a cero.");
            RegistrarCommand.NotifyCanExecuteChanged();
            return;
        }

        if (PlazoDias is null or <= 0)
        {
            AsignarError(nameof(PlazoDias), "El DPF exige el plazo en días.");
            RegistrarCommand.NotifyCanExecuteChanged();
            return;
        }

        await CargarTurnoAsync(ct);
        if (await ResolverMedioEfectivoAsync(ct) is not { } medioEfectivo)
        {
            return;
        }

        var r = await _mediador.Send(new ConstituirDpf(
            Socio!.Id, ProductoId, DepositoInicial.Value, PlazoDias.Value,
            medioEfectivo, TurnoActivo?.Id, usuarioId), ct);
        if (!r.EsExitoso)
        {
            _navigationStore.MostrarErrores(r.Errores);
            return;
        }

        _navigationStore.ShowSuccess(
            $"DPF constituido a {PlazoDias} días. {VencimientoTexto}", "DPF constituido");

        var cuentas = await _mediador.Send(new ListarCuentasAhorro(Socio!.Id), ct);
        var nueva = cuentas.EsExitoso
            ? cuentas.Valor.FirstOrDefault(c => c.Id == r.Valor)
                ?? (cuentas.Valor.Count > 0 ? cuentas.Valor[^1] : null)
            : null;
        if (nueva is null)
        {
            _navigationStore.SolicitarNavegacion(Rutas.Ahorros);
            return;
        }

        _navigationStore.SolicitarNavegacion(Rutas.Ahorros, nueva.NumeroCuenta);
    }

    /// <summary>
    /// Medio de pago en efectivo activo (ventanilla). Sin él se informa y se aborta:
    /// nunca se sustituye en silencio por otro medio (transferencia, cheque...).
    /// </summary>
    private async Task<Guid?> ResolverMedioEfectivoAsync(CancellationToken ct)
    {
        var medios = await _mediador.Send(new ListarMediosPago(SoloActivos: true), ct);
        if (!medios.EsExitoso)
        {
            _navigationStore.MostrarErrores(medios.Errores);
            return null;
        }

        var efectivo = medios.Valor.FirstOrDefault(m => m.EsEfectivo);
        if (efectivo is null)
        {
            _navigationStore.ShowError("No hay un medio de pago en efectivo activo para el depósito.");
            return null;
        }

        return efectivo.Id;
    }

    private async Task CargarCatalogosAsync(CancellationToken ct)
    {
        try
        {
            var r = await _mediador.Send(new ListarProductosAhorro(SoloActivos: true), ct);
            if (r.EsExitoso)
            {
                Productos.Clear();
                foreach (var p in r.Valor)
                {
                    Productos.Add(p);
                }

                ProductoId = Productos.FirstOrDefault()?.Id ?? Guid.Empty;
            }

            await CargarTurnoAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore.MostrarErrorInesperado(ex, "No se pudieron cargar los productos de ahorro");
        }
    }

    private async Task CargarTurnoAsync(CancellationToken ct)
    {
        try
        {
            var t = await _mediador.Send(new ObtenerTurnoDelOperador(), ct);
            if (t.EsExitoso)
            {
                TurnoActivo = t.Valor;
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore.MostrarErrorInesperado(ex, "No se pudo consultar el turno de caja");
        }
    }
}
