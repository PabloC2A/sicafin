using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Application.Productos.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Controls.Dialogs;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Configuracion.Productos;

/// <summary>Administra las definiciones de cargos que heredarán las cuentas nuevas de un producto.</summary>
public sealed partial class CargosProductoAhorroViewModel : ViewModelBase, IDrawerDialog
{

    private Task<T> EnviarAsync<T>(IRequest<T> solicitud, CancellationToken ct)
    {
        var modal = _navigationStore.CurrentModalViewModel;
        var vigilarModal = ReferenceEquals(modal, this);
        return SolicitudVigente.EnviarAsync(
            _mediador, solicitud, _sesion,
            () => !vigilarModal || ReferenceEquals(modal, _navigationStore.CurrentModalViewModel), TokenVida, ct);
    }

    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly NavigationStore _navigationStore;
    private readonly Func<CancellationToken, Task> _alCambiar;
    private readonly Guid _productoId;
    private readonly CancellationToken _vidaPadre;
    private readonly HashSet<Guid> _idsAsociados;

    public bool UseDrawer => true;
    public string Titulo => $"Cargos · {NombreProducto}";
    public string Subtitulo => $"Las cuentas nuevas de {NombreProducto} recibirán una copia de estos cargos al abrirse.";
    public string NombreProducto { get; }
    public ObservableCollection<CargoDto> CargosDisponibles { get; } = [];
    public ObservableCollection<CargoDto> CargosAsociados { get; } = [];

    [ObservableProperty] private CargoDto? _cargoSeleccionado;
    [ObservableProperty] private bool _catalogoCargado;
    [ObservableProperty] private string? _errorCarga;
    public bool HayErrorCarga => !string.IsNullOrWhiteSpace(ErrorCarga);
    partial void OnErrorCargaChanged(string? value) => OnPropertyChanged(nameof(HayErrorCarga));

    public bool HayDisponibles => CargosDisponibles.Count != 0;
    public bool HayAsociados => CargosAsociados.Count != 0;
    public string Resumen => CargosAsociados.Count == 1
        ? "1 cargo asociado"
        : $"{CargosAsociados.Count} cargos asociados";

    public CargosProductoAhorroViewModel(
        IMediator mediador,
        SesionActual sesion,
        NavigationStore navigationStore,
        ProductoAhorroDto producto,
        Func<CancellationToken, Task> alCambiar, CancellationToken vidaPadre = default)
    {
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
        _alCambiar = alCambiar;
        _vidaPadre = vidaPadre;
        _productoId = producto.Id;
        _idsAsociados = producto.CargoIds?.ToHashSet() ?? [];
        NombreProducto = producto.Nombre;
        IniciarCarga(CargarAsync, ex => navigationStore.MostrarErrorInesperado(ex, "Error al cargar los cargos del producto"));
    }

    partial void OnCargoSeleccionadoChanged(CargoDto? value) => AsociarCargoCommand.NotifyCanExecuteChanged();

    private bool PuedeAsociarCargo() => CargoSeleccionado is not null;

    [RelayCommand(CanExecute = nameof(PuedeAsociarCargo))]
    private async Task AsociarCargoAsync(CancellationToken ct)
    {
        if (CargoSeleccionado is not { } cargo) return;
        await EjecutarOperacionAsync(async () =>
        {
            var resultado = await EnviarAsync(new AsociarCargoAProductoAhorro(_productoId, cargo.Id, _sesion.UsuarioId), ct);
            if (!resultado.EsExitoso)
            {
                _navigationStore.MostrarErrores(resultado.Errores);
                return;
            }

            _idsAsociados.Add(cargo.Id);
            ReconstruirListas(_catalogo);
            _navigationStore.MostrarExito($"{cargo.Nombre} se aplicará a las cuentas nuevas.");
            await _alCambiar(ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Asociando cargo al producto...");
    }

    [RelayCommand]
    private void QuitarCargo(CargoDto cargo)
    {
        if (cargo is null) return;
        _navigationStore.ShowConfirmation(
            "Quitar cargo del producto",
            $"{cargo.Nombre} dejará de copiarse a las cuentas nuevas. Las cuentas existentes conservan lo pactado.",
            "Quitar",
            ConfirmacionVigente.Crear(_sesion, async ct =>
            {
                _navigationStore.ShowModal(this);
                await EjecutarQuitarCargoAsync(cargo, ct);
            }, () => !Ocupado, _vidaPadre),
            isDanger: true);
    }

    private async Task EjecutarQuitarCargoAsync(CargoDto cargo, CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {
            var resultado = await EnviarAsync(new QuitarCargoDeProductoAhorro(_productoId, cargo.Id, _sesion.UsuarioId), ct);
            if (!resultado.EsExitoso)
            {
                _navigationStore.MostrarErrores(resultado.Errores);
                return;
            }

            _idsAsociados.Remove(cargo.Id);
            ReconstruirListas(_catalogo);
            _navigationStore.MostrarExito("Cargo retirado del producto.");
            await _alCambiar(ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Quitando cargo del producto...");
    }

    [RelayCommand]
    private void Cerrar() => _navigationStore.CloseModal();

    private IReadOnlyList<CargoDto> _catalogo = [];

    private async Task CargarAsync(CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {
            var resultado = await EnviarAsync(new ListarCargos(), ct);
            if (!resultado.EsExitoso)
            {
                ErrorCarga = "No se pudieron cargar los cargos. Cierre y vuelva a abrir esta pantalla.";
                _navigationStore.MostrarErrores(resultado.Errores);
                return;
            }

            _catalogo = resultado.Valor;
            ReconstruirListas(_catalogo);
            CatalogoCargado = true;
        }, ex =>
        {
            ErrorCarga = "No se pudieron cargar los cargos. Cierre y vuelva a abrir esta pantalla.";
            _navigationStore.MostrarErrorInesperado(ex);
        }, mensaje: "Cargando cargos del producto...");
    }

    private void ReconstruirListas(IEnumerable<CargoDto> catalogo)
    {
        CargoSeleccionado = null;
        CargosAsociados.Clear();
        CargosDisponibles.Clear();
        foreach (var cargo in catalogo.Where(c => c.AplicaA == "Ahorro").OrderBy(c => c.Nombre))
        {
            if (_idsAsociados.Contains(cargo.Id)) CargosAsociados.Add(cargo);
            else if (cargo.Activo) CargosDisponibles.Add(cargo);
        }

        OnPropertyChanged(nameof(HayDisponibles));
        OnPropertyChanged(nameof(HayAsociados));
        OnPropertyChanged(nameof(Resumen));
    }
}
