using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Application.Productos.Consultas;
using SICAFIN.Application.Productos.Dtos;
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Dialogs;

namespace SICAFIN.Desktop.ViewModels.Creditos;

public sealed record GaranteSolicitudItem(Guid ClienteId, string Nombres, string Cedula, decimal Monto);
public sealed record GarantiaSolicitudItem(string Descripcion, decimal Valor);

/// <summary>
/// Solicitud de crédito con garante solidario y garantías prendarias.
/// </summary>
public sealed partial class CreditoSolicitudViewModel : ViewModelBase, IBusyState
{
    private readonly IMediator _mediador = null!;
    private readonly SesionActual _sesion = null!;
    private NavigationStore? _navigationStore;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBusy))]
    private bool _ocupado;

    public bool IsBusy => Ocupado;

    [ObservableProperty]
    private string _busyMessage = "Registrando solicitud de crédito...";

    [ObservableProperty]
    private ClienteDto? _clienteSolicitante;

    [ObservableProperty]
    private Guid _productoId;

    [ObservableProperty]
    private decimal _montoSolicitado = 1000m;

    [ObservableProperty]
    private int _plazoMeses = 12;

    [ObservableProperty]
    private string _descripcionGarantia = string.Empty;

    [ObservableProperty]
    private decimal? _valorDeclaradoGarantia;

    public ObservableCollection<ProductoCreditoDto> Productos { get; } = [];
    public ObservableCollection<GaranteSolicitudItem> Garantes { get; } = [];
    public ObservableCollection<GarantiaSolicitudItem> Garantias { get; } = [];

    public ProductoCreditoDto? ProductoSeleccionado => Productos.FirstOrDefault(p => p.Id == ProductoId);

    public CreditoSolicitudViewModel(IMediator mediador, SesionActual sesion)
    {
        _mediador = mediador;
        _sesion = sesion;
        _ = CargarAsync(CancellationToken.None);
    }

    public CreditoSolicitudViewModel() : this(
        App.Servicios != null ? App.Servicios.GetService<IMediator>()! : null!,
        App.Servicios != null ? App.Servicios.GetService<SesionActual>()! : null!) { }

    public void SetNavigationStore(NavigationStore navigationStore)
    {
        _navigationStore = navigationStore;
    }

    partial void OnProductoIdChanged(Guid value) => OnPropertyChanged(nameof(ProductoSeleccionado));

    [RelayCommand]
    private void AbrirSelectorSolicitante()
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
                    _navigationStore.ShowError($"El socio '{cliente.NombreCompleto}' se encuentra en estado '{cliente.Estado}'. Solo se admiten socios activos o aprobados.");
                    return;
                }

                ClienteSolicitante = cliente;
            },
            string.Empty));
    }

    [RelayCommand]
    private void AbrirSelectorGarante()
    {
        if (_navigationStore is null || _mediador is null)
        {
            return;
        }

        _navigationStore.ShowModal(new ClienteSelectorDialogViewModel(
            _mediador,
            _navigationStore,
            garante =>
            {
                if (garante.Id == ClienteSolicitante?.Id)
                {
                    _navigationStore.ShowError("El solicitante no puede ser su propio garante solidario.");
                    return;
                }

                if (Garantes.Any(g => g.ClienteId == garante.Id))
                {
                    _navigationStore.ShowError("Este socio ya está agregado como garante a la solicitud.");
                    return;
                }

                Garantes.Add(new GaranteSolicitudItem(
                    garante.Id,
                    garante.NombreCompleto,
                    garante.NumeroDocumento,
                    MontoSolicitado));
            },
            string.Empty));
    }

    [RelayCommand]
    private void QuitarGarante(GaranteSolicitudItem item)
    {
        if (item != null)
        {
            Garantes.Remove(item);
        }
    }

    [RelayCommand]
    private void AgregarGarantia()
    {
        if (string.IsNullOrWhiteSpace(DescripcionGarantia))
        {
            _navigationStore?.ShowError("Ingrese la descripción de la garantía (ej: Pagaré, Hipoteca, Vehículo).");
            return;
        }

        if (ValorDeclaradoGarantia is null or <= 0)
        {
            _navigationStore?.ShowError("El valor declarado de la garantía debe ser mayor a $ 0.00.");
            return;
        }

        Garantias.Add(new GarantiaSolicitudItem(DescripcionGarantia.Trim(), ValorDeclaradoGarantia.Value));
        DescripcionGarantia = string.Empty;
        ValorDeclaradoGarantia = null;
    }

    [RelayCommand]
    private void QuitarGarantia(GarantiaSolicitudItem item)
    {
        if (item != null)
        {
            Garantias.Remove(item);
        }
    }

    [RelayCommand]
    private async Task RegistrarAsync(CancellationToken ct)
    {
        if (ClienteSolicitante is null)
        {
            _navigationStore?.ShowError("Debe seleccionar un socio solicitante.");
            return;
        }

        var producto = ProductoSeleccionado;
        if (producto is null)
        {
            _navigationStore?.ShowError("Debe seleccionar una línea de crédito regulada por la SEPS.");
            return;
        }

        if (MontoSolicitado < producto.MontoMinimo || MontoSolicitado > producto.MontoMaximo)
        {
            _navigationStore?.ShowError($"El monto debe estar entre $ {producto.MontoMinimo:N2} y $ {producto.MontoMaximo:N2} para el producto '{producto.Nombre}'.");
            return;
        }

        if (PlazoMeses <= 0 || PlazoMeses > producto.PlazoMaximoMeses)
        {
            _navigationStore?.ShowError($"El plazo debe ser de 1 a {producto.PlazoMaximoMeses} meses.");
            return;
        }

        if (producto.RequiereGarante && Garantes.Count == 0)
        {
            _navigationStore?.ShowError($"El producto '{producto.Nombre}' exige al menos un garante solidario registrado.");
            return;
        }

        try
        {
            Ocupado = true;
            var usuarioId = _sesion?.UsuarioId ?? "admin";
            var r = await _mediador.Send(new SolicitarCredito(
                ClienteSolicitante.Id, producto.Id, MontoSolicitado, PlazoMeses, usuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            var nuevoCreditoId = r.Valor;
            foreach (var g in Garantes)
            {
                await _mediador.Send(new AgregarGarante(nuevoCreditoId, g.ClienteId, g.Monto, usuarioId), ct);
            }

            foreach (var gar in Garantias)
            {
                await _mediador.Send(new AgregarGarantia(nuevoCreditoId, gar.Descripcion, gar.Valor, usuarioId), ct);
            }

            _navigationStore?.ShowSuccess("¡Solicitud de crédito ingresada exitosamente! Lista para revisión gerencial.", "Solicitud Registrada");
            _navigationStore?.SolicitarNavegacion("Prestamos", new CreditoParams(nuevoCreditoId));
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
        _navigationStore?.SolicitarNavegacion("Prestamos");
    }

    private async Task CargarAsync(CancellationToken ct)
    {
        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new ListarProductosCredito(SoloActivos: true), ct);
            if (r.EsExitoso)
            {
                Productos.Clear();
                foreach (var p in r.Valor)
                {
                    Productos.Add(p);
                }

                if (ProductoId == Guid.Empty && Productos.Count > 0)
                {
                    ProductoId = Productos[0].Id;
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
}
