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

public sealed partial class EditorProductoCreditoViewModel : ViewModelBase
{

    private Task<T> EnviarAsync<T>(IRequest<T> solicitud, CancellationToken ct)
    {
        var modal = _navigationStore.CurrentModalViewModel;
        var vigilarModal = modal is null || modal is ProductoDialogViewModel d && ReferenceEquals(d.Padre.EditorCredito, this);
        return SolicitudVigente.EnviarAsync(
            _mediador, solicitud, _sesion,
            () => !vigilarModal || ReferenceEquals(modal, _navigationStore.CurrentModalViewModel), TokenVida, ct);
    }

    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly NavigationStore _navigationStore;
    private readonly Func<CancellationToken, Task> _alGuardar;

    public EditorProductoCreditoViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore, Func<CancellationToken, Task> alGuardar)
    {
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
        _alGuardar = alGuardar;
    }

    [RelayCommand]
    private void CancelarDialogo() => _navigationStore.CloseModal();

    // --- Formulario de Crédito (vive en diálogo modal) ---
    [ObservableProperty]
    private bool _esEdicionCredito;

    private Guid _creditoIdEdicion;

    [ObservableProperty]
    private string _nuevoCreditoNombre = string.Empty;

    [ObservableProperty]
    private string? _nuevoCreditoDescripcion;

    [ObservableProperty]
    private decimal? _nuevoCreditoTasaInteres = 15.00m;

    [ObservableProperty]
    private decimal? _nuevoCreditoTasaMora = 3.00m;

    [ObservableProperty]
    private decimal? _nuevoCreditoMontoMinimo = 500m;

    [ObservableProperty]
    private decimal? _nuevoCreditoMontoMaximo = 20000m;

    [ObservableProperty]
    private int? _nuevoCreditoPlazoMaximo = 36;

    [ObservableProperty]
    private int? _nuevoCreditoBaseMoraDias = 365;

    [ObservableProperty]
    private bool _nuevoCreditoRequiereGarante = true;

    [ObservableProperty]
    private bool _nuevoCreditoDevengaInteres;

    public void PrepararNuevo()
    {
        Desactivar();
        Activar();
        LimpiarErrores();
        EsEdicionCredito = false;
        _creditoIdEdicion = Guid.Empty;
        NuevoCreditoNombre = string.Empty;
        NuevoCreditoDescripcion = string.Empty;
        NuevoCreditoTasaInteres = 15.00m;
        NuevoCreditoTasaMora = 3.00m;
        NuevoCreditoMontoMinimo = 500m;
        NuevoCreditoMontoMaximo = 20000m;
        NuevoCreditoPlazoMaximo = 36;
        NuevoCreditoBaseMoraDias = 365;
        NuevoCreditoRequiereGarante = true;
        NuevoCreditoDevengaInteres = false;
        GuardarProductoCreditoCommand.NotifyCanExecuteChanged();
    }

    public void PrepararEdicion(ProductoCreditoDto item)
    {
        Desactivar();
        Activar();
        LimpiarErrores();
        EsEdicionCredito = true;
        _creditoIdEdicion = item.Id;
        NuevoCreditoNombre = item.Nombre;
        NuevoCreditoDescripcion = item.Descripcion;
        NuevoCreditoTasaInteres = item.TasaInteresAnual;
        NuevoCreditoTasaMora = item.TasaMoraAnual;
        NuevoCreditoMontoMinimo = item.MontoMinimo;
        NuevoCreditoMontoMaximo = item.MontoMaximo;
        NuevoCreditoPlazoMaximo = item.PlazoMaximoMeses;
        NuevoCreditoBaseMoraDias = item.BaseMoraAnualDias;
        NuevoCreditoRequiereGarante = item.RequiereGarante;
        NuevoCreditoDevengaInteres = item.DevengaInteres;
        GuardarProductoCreditoCommand.NotifyCanExecuteChanged();
    }

    partial void OnNuevoCreditoNombreChanged(string value)
    {
        RevalidarSiTieneError(nameof(NuevoCreditoNombre), ValidarProductoCredito);
        GuardarProductoCreditoCommand.NotifyCanExecuteChanged();
    }

    partial void OnNuevoCreditoTasaInteresChanged(decimal? value)
    {
        RevalidarSiTieneError(nameof(NuevoCreditoTasaInteres), ValidarProductoCredito);
        GuardarProductoCreditoCommand.NotifyCanExecuteChanged();
    }

    partial void OnNuevoCreditoMontoMinimoChanged(decimal? value)
    {
        RevalidarSiTieneError(nameof(NuevoCreditoMontoMinimo), ValidarProductoCredito);
        RevalidarSiTieneError(nameof(NuevoCreditoMontoMaximo), ValidarProductoCredito);
        GuardarProductoCreditoCommand.NotifyCanExecuteChanged();
    }

    partial void OnNuevoCreditoMontoMaximoChanged(decimal? value)
    {
        RevalidarSiTieneError(nameof(NuevoCreditoMontoMinimo), ValidarProductoCredito);
        RevalidarSiTieneError(nameof(NuevoCreditoMontoMaximo), ValidarProductoCredito);
        GuardarProductoCreditoCommand.NotifyCanExecuteChanged();
    }

    partial void OnNuevoCreditoPlazoMaximoChanged(int? value)
    {
        RevalidarSiTieneError(nameof(NuevoCreditoPlazoMaximo), ValidarProductoCredito);
        GuardarProductoCreditoCommand.NotifyCanExecuteChanged();
    }

    partial void OnNuevoCreditoBaseMoraDiasChanged(int? value)
    {
        RevalidarSiTieneError(nameof(NuevoCreditoBaseMoraDias), ValidarProductoCredito);
        GuardarProductoCreditoCommand.NotifyCanExecuteChanged();
    }

    private bool PuedeGuardarProductoCredito() =>
        ObtenerError(nameof(NuevoCreditoNombre)) is null
        && ObtenerError(nameof(NuevoCreditoTasaInteres)) is null
        && ObtenerError(nameof(NuevoCreditoMontoMinimo)) is null
        && ObtenerError(nameof(NuevoCreditoMontoMaximo)) is null
        && ObtenerError(nameof(NuevoCreditoPlazoMaximo)) is null
        && ObtenerError(nameof(NuevoCreditoBaseMoraDias)) is null;

    private bool ValidarProductoCredito()
    {
        bool valido = ValidarRequerido(NuevoCreditoNombre, nameof(NuevoCreditoNombre), "nombre");
        if (NuevoCreditoTasaInteres is null or <= 0)
        {
            AsignarError(nameof(NuevoCreditoTasaInteres), "La tasa de interés debe ser mayor a 0%.");
            valido = false;
        }
        else
        {
            AsignarError(nameof(NuevoCreditoTasaInteres), null);
        }

        if (NuevoCreditoMontoMinimo is null || NuevoCreditoMontoMaximo is null
            || NuevoCreditoMontoMaximo < NuevoCreditoMontoMinimo)
        {
            AsignarError(nameof(NuevoCreditoMontoMinimo), "Revise los montos mínimo y máximo.");
            AsignarError(nameof(NuevoCreditoMontoMaximo), "Revise los montos mínimo y máximo.");
            valido = false;
        }
        else
        {
            AsignarError(nameof(NuevoCreditoMontoMinimo), null);
            AsignarError(nameof(NuevoCreditoMontoMaximo), null);
        }

        if (!ValidarEnteroPositivo(NuevoCreditoPlazoMaximo, nameof(NuevoCreditoPlazoMaximo), "plazo máximo en meses"))
        {
            valido = false;
        }

        if (!ValidarEnteroPositivo(NuevoCreditoBaseMoraDias, nameof(NuevoCreditoBaseMoraDias), "base anual en días"))
        {
            valido = false;
        }

        return valido;
    }

    [RelayCommand(CanExecute = nameof(PuedeGuardarProductoCredito))]
    public async Task GuardarProductoCreditoAsync(CancellationToken ct)
    {
        if (!ValidarProductoCredito())
        {
            GuardarProductoCreditoCommand.NotifyCanExecuteChanged();
            return;
        }

        var tasa = NuevoCreditoTasaInteres;
        var minimo = NuevoCreditoMontoMinimo;
        var maximo = NuevoCreditoMontoMaximo;
        var plazo = NuevoCreditoPlazoMaximo;
        if (tasa is null || minimo is null || maximo is null || plazo is null)
        {
            return;
        }

        decimal tasaValor = tasa.Value;
        decimal minimoValor = minimo.Value;
        decimal maximoValor = maximo.Value;
        int plazoValor = plazo.Value;
        int baseMoraValor = NuevoCreditoBaseMoraDias ?? 365;
        await EjecutarOperacionAsync(async () =>
        {
            BusyMessage = EsEdicionCredito ? "Actualizando línea de crédito..." : "Creando nueva línea de crédito...";

            if (EsEdicionCredito)
            {
                var comando = new ActualizarProductoCredito(
                    _creditoIdEdicion,
                    tasaValor,
                    minimoValor,
                    maximoValor,
                    plazoValor,
                    _sesion.UsuarioId,
                    NuevoCreditoTasaMora ?? 0,
                    baseMoraValor);

                var r = await EnviarAsync(comando, ct);
                if (!r.EsExitoso)
                {
                    _navigationStore.MostrarErrores(r.Errores);
                    return;
                }

                _navigationStore.MostrarExito("Línea de crédito actualizada exitosamente.");
            }
            else
            {
                var comando = new CrearProductoCredito(
                    NuevoCreditoNombre.Trim(),
                    tasaValor,
                    minimoValor,
                    maximoValor,
                    plazoValor,
                    _sesion.UsuarioId,
                    NuevoCreditoTasaMora ?? 0,
                    NuevoCreditoRequiereGarante,
                    NuevoCreditoDescripcion?.Trim(),
                    baseMoraValor,
                    NuevoCreditoDevengaInteres);

                var r = await EnviarAsync(comando, ct);
                if (!r.EsExitoso)
                {
                    _navigationStore.MostrarErrores(r.Errores);
                    return;
                }

                _navigationStore.MostrarExito("Línea de crédito creada exitosamente.");
            }

            _navigationStore.CloseModal();
            await _alGuardar(ct);
        }, ex => _navigationStore.MostrarErrorInesperado(ex, "Error al guardar línea de crédito"));
    }

}
