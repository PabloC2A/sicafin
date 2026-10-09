using System.Collections.ObjectModel;
using System.Threading.Tasks;
using System.Threading;
using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Application.Productos.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Configuracion.Productos;

public sealed partial class EditorProductoAhorroViewModel : ViewModelBase
{
    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly NavigationStore _navigationStore;
    private readonly Func<CancellationToken, Task> _alGuardar;

    public EditorProductoAhorroViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore, Func<CancellationToken, Task> alGuardar)
    {
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
        _alGuardar = alGuardar;
    }

    [RelayCommand]
    private void CancelarDialogo() => _navigationStore.CloseModal();

    // --- Formulario de Ahorro (vive en diálogo modal) ---
    [ObservableProperty]
    private bool _esEdicionAhorro;

    private Guid _ahorroIdEdicion;

    [ObservableProperty]
    private string _nuevoAhorroNombre = string.Empty;

    [ObservableProperty]
    private string? _nuevoAhorroDescripcion;

    [ObservableProperty]
    private string _nuevoAhorroTipo = "Vista";

    [ObservableProperty]
    private decimal? _nuevoAhorroTasaInteres = 3.50m;

    [ObservableProperty]
    private decimal? _nuevoAhorroSaldoMinimo = 5.00m;

    [ObservableProperty]
    private int? _nuevoAhorroPlazoMeses;

    public ObservableCollection<string> TiposAhorro { get; } = ["Vista", "Programado", "PlazoFijo", "Infantil"];

    public void PrepararNuevo()
    {
        LimpiarErrores();
        EsEdicionAhorro = false;
        _ahorroIdEdicion = Guid.Empty;
        NuevoAhorroNombre = string.Empty;
        NuevoAhorroDescripcion = string.Empty;
        NuevoAhorroTipo = "Vista";
        NuevoAhorroTasaInteres = 3.50m;
        NuevoAhorroSaldoMinimo = 5.00m;
        NuevoAhorroPlazoMeses = null;
        GuardarProductoAhorroCommand.NotifyCanExecuteChanged();
    }

    public void PrepararEdicion(ProductoAhorroDto item)
    {
        LimpiarErrores();
        EsEdicionAhorro = true;
        _ahorroIdEdicion = item.Id;
        NuevoAhorroNombre = item.Nombre;
        NuevoAhorroDescripcion = item.Descripcion;
        NuevoAhorroTipo = item.Tipo;
        NuevoAhorroTasaInteres = item.TasaInteresAnual;
        NuevoAhorroSaldoMinimo = item.SaldoMinimoApertura;
        NuevoAhorroPlazoMeses = item.PlazoMeses;
        GuardarProductoAhorroCommand.NotifyCanExecuteChanged();
    }

    partial void OnNuevoAhorroNombreChanged(string value)
    {
        RevalidarSiTieneError(nameof(NuevoAhorroNombre), ValidarProductoAhorro);
        GuardarProductoAhorroCommand.NotifyCanExecuteChanged();
    }

    partial void OnNuevoAhorroTasaInteresChanged(decimal? value)
    {
        RevalidarSiTieneError(nameof(NuevoAhorroTasaInteres), ValidarProductoAhorro);
        GuardarProductoAhorroCommand.NotifyCanExecuteChanged();
    }

    private bool PuedeGuardarProductoAhorro() =>
        ObtenerError(nameof(NuevoAhorroNombre)) is null
        && ObtenerError(nameof(NuevoAhorroTasaInteres)) is null;

    private bool ValidarProductoAhorro()
    {
        bool valido = ValidarRequerido(NuevoAhorroNombre, nameof(NuevoAhorroNombre), "nombre");
        if (NuevoAhorroTasaInteres is null or < 0)
        {
            AsignarError(nameof(NuevoAhorroTasaInteres), "La tasa de interés no puede ser negativa.");
            valido = false;
        }
        else
        {
            AsignarError(nameof(NuevoAhorroTasaInteres), null);
        }

        return valido;
    }

    [RelayCommand(CanExecute = nameof(PuedeGuardarProductoAhorro))]
    public async Task GuardarProductoAhorroAsync(CancellationToken ct)
    {
        if (!ValidarProductoAhorro())
        {
            GuardarProductoAhorroCommand.NotifyCanExecuteChanged();
            return;
        }

        var tasa = NuevoAhorroTasaInteres;
        if (tasa is null)
        {
            return;
        }

        decimal tasaValor = tasa.Value;
        await EjecutarOperacionAsync(async () =>
        {
            BusyMessage = EsEdicionAhorro ? "Actualizando tasa del producto de ahorro..." : "Creando producto de ahorro...";

            if (EsEdicionAhorro)
            {
                var comando = new ActualizarTasaAhorro(_ahorroIdEdicion, tasaValor, _sesion.UsuarioId);
                var r = await _mediador.Send(comando, ct);
                if (!r.EsExitoso)
                {
                    _navigationStore.MostrarErrores(r.Errores);
                    return;
                }

                _navigationStore.MostrarExito("Tasa de interés de ahorro actualizada exitosamente.");
            }
            else
            {
                var comando = new CrearProductoAhorro(
                    NuevoAhorroNombre.Trim(),
                    NuevoAhorroTipo,
                    tasaValor,
                    _sesion.UsuarioId,
                    NuevoAhorroSaldoMinimo ?? 0,
                    NuevoAhorroPlazoMeses,
                    NuevoAhorroDescripcion?.Trim());

                var r = await _mediador.Send(comando, ct);
                if (!r.EsExitoso)
                {
                    _navigationStore.MostrarErrores(r.Errores);
                    return;
                }

                _navigationStore.MostrarExito("Producto de ahorro creado exitosamente.");
            }

            _navigationStore.CloseModal();
            await _alGuardar(ct);
        }, ex => _navigationStore.MostrarErrorInesperado(ex, "Error al guardar producto de ahorro"));
    }

}
