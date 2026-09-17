using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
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
public sealed partial class AhorroAperturaViewModel : ViewModelBase, IBusyState
{
    private readonly IMediator _mediador = null!;
    private readonly SesionActual _sesion = null!;
    private NavigationStore? _navigationStore;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBusy))]
    private bool _ocupado;

    public bool IsBusy => Ocupado;

    [ObservableProperty]
    private string _busyMessage = "Abriendo libreta...";

    [ObservableProperty]
    private ClienteDto? _cliente;

    [ObservableProperty]
    private Guid _productoId;

    [ObservableProperty]
    private decimal? _depositoInicial;

    [ObservableProperty]
    private TurnoCajaDto? _turnoActivo;

    public ObservableCollection<ProductoAhorroDto> Productos { get; } = [];

    public string TurnoTexto => TurnoActivo is null
        ? "Sin turno abierto (el depósito inicial quedará pendiente de medio efectivo)"
        : "Turno de caja abierto";

    public AhorroAperturaViewModel(IMediator mediador, SesionActual sesion)
    {
        _mediador = mediador;
        _sesion = sesion;
        if (_mediador != null)
        {
            _ = CargarCatalogosAsync(CancellationToken.None);
        }
    }

    public AhorroAperturaViewModel() : this(
        App.Servicios != null ? App.Servicios.GetService<IMediator>()! : null!,
        App.Servicios != null ? App.Servicios.GetService<SesionActual>()! : null!) { }

    public void SetNavigationStore(NavigationStore navigationStore)
    {
        _navigationStore = navigationStore;
    }

    partial void OnTurnoActivoChanged(TurnoCajaDto? value) => OnPropertyChanged(nameof(TurnoTexto));

    [RelayCommand]
    private void AbrirSelectorSocio()
    {
        if (_navigationStore is null || _mediador is null)
        {
            return;
        }

        _navigationStore.ShowModal(new ClienteSelectorDialogViewModel(
            _mediador,
            _navigationStore,
            cliente =>
            {
                if (cliente.Estado != "Aprobado" && cliente.Estado != "Activo")
                {
                    _navigationStore.ShowError($"El socio está en estado '{cliente.Estado}'. Solo socios aprobados.");
                    return;
                }

                Cliente = cliente;
            },
            string.Empty));
    }

    [RelayCommand]
    private async Task RegistrarAsync(CancellationToken ct)
    {
        if (Cliente is null)
        {
            _navigationStore?.ShowError("Debe seleccionar un socio aprobado.");
            return;
        }

        if (ProductoId == Guid.Empty)
        {
            _navigationStore?.ShowError("Debe seleccionar un producto de ahorro.");
            return;
        }

        if (DepositoInicial is < 0)
        {
            _navigationStore?.ShowError("El depósito inicial no puede ser negativo.");
            return;
        }

        try
        {
            Ocupado = true;
            var usuarioId = _sesion?.UsuarioId ?? "admin";
            var r = await _mediador.Send(new AbrirCuentaAhorro(Cliente.Id, ProductoId, usuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            var nuevaCuentaId = r.Valor;

            if (DepositoInicial is > 0)
            {
                await CargarTurnoAsync(ct);
                var medios = await _mediador.Send(new ListarMediosPago(SoloActivos: true), ct);
                var medioEfectivo = medios.EsExitoso
                    ? medios.Valor.FirstOrDefault(m => m.EsEfectivo)?.Id ?? medios.Valor.FirstOrDefault()?.Id ?? Guid.Empty
                    : Guid.Empty;
                if (medioEfectivo != Guid.Empty)
                {
                    await _mediador.Send(new DepositarAhorro(
                        nuevaCuentaId, DepositoInicial.Value, medioEfectivo, usuarioId, TurnoActivo?.Id), ct);
                }
            }

            _navigationStore?.ShowSuccess("Libreta de ahorro creada exitosamente.", "Apertura exitosa");

            var cuentas = await _mediador.Send(new ListarCuentasAhorro(Cliente.Id), ct);
            var nueva = cuentas.EsExitoso
                ? cuentas.Valor.FirstOrDefault(c => c.Id == nuevaCuentaId) ?? cuentas.Valor.LastOrDefault()
                : null;
            if (nueva is null)
            {
                _navigationStore?.SolicitarNavegacion("Ahorros");
                return;
            }

            _navigationStore?.SolicitarNavegacion("Ahorros", nueva.NumeroCuenta);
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
    private void Cancelar()
    {
        _navigationStore?.SolicitarNavegacion("Ahorros");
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
        catch
        {
        }
    }

    private async Task CargarTurnoAsync(CancellationToken ct)
    {
        try
        {
            var t = await _mediador.Send(new ListarTurnos(SoloAbiertos: true), ct);
            if (t.EsExitoso)
            {
                TurnoActivo = t.Valor.FirstOrDefault(x => x.Estado == "Abierto");
            }
        }
        catch (OperationCanceledException) { }
        catch
        {
        }
    }
}
