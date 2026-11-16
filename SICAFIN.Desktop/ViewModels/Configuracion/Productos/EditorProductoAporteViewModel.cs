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

public sealed partial class EditorProductoAporteViewModel : ViewModelBase
{

    private Task<T> EnviarAsync<T>(IRequest<T> solicitud, CancellationToken ct)
    {
        var modal = _navigationStore.CurrentModalViewModel;
        var vigilarModal = modal is null || modal is ProductoDialogViewModel d && ReferenceEquals(d.Padre.EditorAporte, this);
        return SolicitudVigente.EnviarAsync(
            _mediador, solicitud, _sesion,
            () => !vigilarModal || ReferenceEquals(modal, _navigationStore.CurrentModalViewModel), TokenVida, ct);
    }

    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly NavigationStore _navigationStore;
    private readonly Func<CancellationToken, Task> _alGuardar;

    public EditorProductoAporteViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore, Func<CancellationToken, Task> alGuardar)
    {
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
        _alGuardar = alGuardar;
    }

    [RelayCommand]
    private void CancelarDialogo() => _navigationStore.CloseModal();

    // --- Formulario de Aporte (vive en diálogo modal) ---
    [ObservableProperty]
    private bool _esEdicionAporte;

    private Guid _aporteIdEdicion;

    [ObservableProperty]
    private string _nuevoAporteNombre = string.Empty;

    [ObservableProperty]
    private string? _nuevoAporteDescripcion;

    [ObservableProperty]
    private decimal? _nuevoAporteValorNominal = 10.00m;

    [ObservableProperty]
    private int? _nuevoAporteMinimoCertificados = 1;

    public void PrepararNuevo()
    {
        Desactivar();
        Activar();
        LimpiarErrores();
        EsEdicionAporte = false;
        _aporteIdEdicion = Guid.Empty;
        NuevoAporteNombre = string.Empty;
        NuevoAporteDescripcion = string.Empty;
        NuevoAporteValorNominal = 10.00m;
        NuevoAporteMinimoCertificados = 1;
        GuardarProductoAporteCommand.NotifyCanExecuteChanged();
    }

    public void PrepararEdicion(ProductoAporteDto item)
    {
        Desactivar();
        Activar();
        LimpiarErrores();
        EsEdicionAporte = true;
        _aporteIdEdicion = item.Id;
        NuevoAporteNombre = item.Nombre;
        NuevoAporteDescripcion = item.Descripcion;
        NuevoAporteValorNominal = item.ValorNominal;
        NuevoAporteMinimoCertificados = item.MinimoCertificados;
        GuardarProductoAporteCommand.NotifyCanExecuteChanged();
    }

    partial void OnNuevoAporteNombreChanged(string value)
    {
        RevalidarSiTieneError(nameof(NuevoAporteNombre), ValidarProductoAporte);
        GuardarProductoAporteCommand.NotifyCanExecuteChanged();
    }

    partial void OnNuevoAporteValorNominalChanged(decimal? value)
    {
        RevalidarSiTieneError(nameof(NuevoAporteValorNominal), ValidarProductoAporte);
        GuardarProductoAporteCommand.NotifyCanExecuteChanged();
    }

    partial void OnNuevoAporteMinimoCertificadosChanged(int? value)
    {
        RevalidarSiTieneError(nameof(NuevoAporteMinimoCertificados), ValidarProductoAporte);
        GuardarProductoAporteCommand.NotifyCanExecuteChanged();
    }

    private bool PuedeGuardarProductoAporte() =>
        ObtenerError(nameof(NuevoAporteNombre)) is null
        && ObtenerError(nameof(NuevoAporteValorNominal)) is null
        && ObtenerError(nameof(NuevoAporteMinimoCertificados)) is null;

    private bool ValidarProductoAporte()
    {
        bool valido = ValidarRequerido(NuevoAporteNombre, nameof(NuevoAporteNombre), "nombre");
        if (!ValidarMontoPositivo(NuevoAporteValorNominal, nameof(NuevoAporteValorNominal), "valor nominal unitario"))
        {
            valido = false;
        }

        if (!ValidarEnteroPositivo(NuevoAporteMinimoCertificados, nameof(NuevoAporteMinimoCertificados), "mínimo de certificados"))
        {
            valido = false;
        }

        return valido;
    }

    [RelayCommand(CanExecute = nameof(PuedeGuardarProductoAporte))]
    public async Task GuardarProductoAporteAsync(CancellationToken ct)
    {
        if (!ValidarProductoAporte())
        {
            GuardarProductoAporteCommand.NotifyCanExecuteChanged();
            return;
        }

        var nominal = NuevoAporteValorNominal;
        var minimo = NuevoAporteMinimoCertificados;
        if (nominal is null || minimo is null)
        {
            return;
        }

        decimal nominalValor = nominal.Value;
        int minimoValor = minimo.Value;
        await EjecutarOperacionAsync(async () =>
        {
            BusyMessage = EsEdicionAporte ? "Actualizando valor nominal de certificado..." : "Creando producto de aportación...";

            if (EsEdicionAporte)
            {
                var comando = new ActualizarValorAporte(_aporteIdEdicion, nominalValor, _sesion.UsuarioId);
                var r = await EnviarAsync(comando, ct);
                if (!r.EsExitoso)
                {
                    _navigationStore.MostrarErrores(r.Errores);
                    return;
                }

                _navigationStore.MostrarExito("Valor nominal del certificado actualizado exitosamente.");
            }
            else
            {
                var comando = new CrearProductoAporte(
                    NuevoAporteNombre.Trim(),
                    nominalValor,
                    _sesion.UsuarioId,
                    minimoValor,
                    NuevoAporteDescripcion?.Trim());

                var r = await EnviarAsync(comando, ct);
                if (!r.EsExitoso)
                {
                    _navigationStore.MostrarErrores(r.Errores);
                    return;
                }

                _navigationStore.MostrarExito("Producto de aportación creado exitosamente.");
            }

            _navigationStore.CloseModal();
            await _alGuardar(ct);
        }, ex => _navigationStore.MostrarErrorInesperado(ex, "Error al guardar producto de aporte"));
    }

}
