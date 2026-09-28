using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Application.Productos.Consultas;
using SICAFIN.Application.Productos.Dtos;
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Dialogs;

namespace SICAFIN.Desktop.ViewModels.Creditos;

public sealed record GaranteSolicitudItem(Guid SocioId, string Nombres, string Cedula, decimal Monto);
public sealed record GarantiaSolicitudItem(string Descripcion, decimal Valor);

/// <summary>
/// Solicitud de crédito con garante solidario y garantías prendarias.
/// </summary>
public sealed partial class CreditoSolicitudViewModel : ViewModelBase
{
    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly NavigationStore _navigationStore;

    [ObservableProperty]
    private ClienteDto? _socioSolicitante;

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

    public CreditoSolicitudViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore)
    {
        BusyMessage = "Registrando solicitud de crédito...";
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
        IniciarCarga(CargarAsync, _navigationStore.MostrarErrorInesperado);
    }

    partial void OnProductoIdChanged(Guid value) => OnPropertyChanged(nameof(ProductoSeleccionado));

    [RelayCommand]
    private void AbrirSelectorSolicitante()
    {
        _navigationStore.ShowModal(new SocioSelectorDialogViewModel(
            _mediador,
            _navigationStore,
            socio =>
            {
                if (!socio.EstaActivo)
                {
                    _navigationStore.ShowError($"El socio '{socio.NombreCompleto}' se encuentra en estado '{socio.Estado}'. Solo se admiten socios activos o aprobados.");
                    return;
                }

                SocioSolicitante = socio;
            },
            string.Empty));
    }

    [RelayCommand]
    private void AbrirSelectorGarante()
    {
        _navigationStore.ShowModal(new SocioSelectorDialogViewModel(
            _mediador,
            _navigationStore,
            garante =>
            {
                if (garante.Id == SocioSolicitante?.Id)
                {
                    _navigationStore.ShowError("El solicitante no puede ser su propio garante solidario.");
                    return;
                }

                if (Garantes.Any(g => g.SocioId == garante.Id))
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
            _navigationStore.ShowError("Ingrese la descripción de la garantía (ej: Pagaré, Hipoteca, Vehículo).");
            return;
        }

        if (ValorDeclaradoGarantia is null or <= 0)
        {
            _navigationStore.ShowError("El valor declarado de la garantía debe ser mayor a $ 0.00.");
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
        if (SocioSolicitante is null)
        {
            _navigationStore.ShowError("Debe seleccionar un socio solicitante.");
            return;
        }

        var producto = ProductoSeleccionado;
        if (producto is null)
        {
            _navigationStore.ShowError("Debe seleccionar una línea de crédito regulada por la SEPS.");
            return;
        }

        if (MontoSolicitado < producto.MontoMinimo || MontoSolicitado > producto.MontoMaximo)
        {
            _navigationStore.ShowError($"El monto debe estar entre $ {producto.MontoMinimo:N2} y $ {producto.MontoMaximo:N2} para el producto '{producto.Nombre}'.");
            return;
        }

        if (PlazoMeses <= 0 || PlazoMeses > producto.PlazoMaximoMeses)
        {
            _navigationStore.ShowError($"El plazo debe ser de 1 a {producto.PlazoMaximoMeses} meses.");
            return;
        }

        if (producto.RequiereGarante && Garantes.Count == 0)
        {
            _navigationStore.ShowError($"El producto '{producto.Nombre}' exige al menos un garante solidario registrado.");
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            // Solicitud + garantes + garantías en UN solo comando (una transacción):
            // un garante inválido rechaza la solicitud completa en vez de dejarla a medias.
            var r = await _mediador.Send(new SolicitarCredito(
                SocioSolicitante.Id, producto.Id, MontoSolicitado, PlazoMeses, _sesion.UsuarioId,
                [.. Garantes.Select(g => new GaranteSolicitado(g.SocioId, g.Monto))],
                [.. Garantias.Select(g => new GarantiaSolicitada(g.Descripcion, g.Valor))]), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            var nuevoCreditoId = r.Valor;

            _navigationStore.ShowSuccess("¡Solicitud de crédito ingresada exitosamente! Lista para revisión gerencial.", "Solicitud Registrada");
            _navigationStore.SolicitarNavegacion(Rutas.Prestamos, new CreditoParams(nuevoCreditoId));
        }, _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand]
    private void Cancelar()
    {
        _navigationStore.SolicitarNavegacion(Rutas.Prestamos);
    }

    private async Task CargarAsync(CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {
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
        }, _navigationStore.MostrarErrorInesperado);
    }
}
