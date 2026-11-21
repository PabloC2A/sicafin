using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Aportes.Comandos;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Productos.Consultas;
using SICAFIN.Application.Productos.Dtos;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Dialogs;

namespace SICAFIN.Desktop.ViewModels.Captaciones.Aportes;

/// <summary>
/// Apertura de cuenta de aportaciones vinculada a socio y producto.
/// </summary>
public sealed partial class AporteAperturaViewModel : ViewModelBase
{
    private Func<bool> CapturarContexto(bool incluirSeleccion = true)
    {
        var vida = TokenVida;
        var version = _sesion.Version;
        var socio = Socio?.Id;
        var producto = ProductoId;
        return () => !vida.IsCancellationRequested && version == _sesion.Version && (!incluirSeleccion || (socio == Socio?.Id && producto == ProductoId));
    }

    private Task<T> EnviarAsync<T>(IRequest<T> solicitud, CancellationToken ct)
    {
        var contexto = CapturarContexto(solicitud is not ListarProductosAporte);
        var modal = _navigationStore.CurrentModalViewModel;
        return SolicitudVigente.EnviarAsync(_mediador, solicitud, _sesion,
            () => contexto() && ReferenceEquals(modal, _navigationStore.CurrentModalViewModel), TokenVida, ct);
    }

    private IAsyncRelayCommand CrearConfirmacionVigente(Func<CancellationToken, Task> ejecutar)
    {
        var contexto = CapturarContexto();
        return ConfirmacionVigente.Crear(_sesion, ejecutar, () => contexto() && !IsBusy, TokenVida);
    }

    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly NavigationStore _navigationStore;
    private readonly IDialogService _dialogos;

    [ObservableProperty]
    private SocioOperativoDto? _socio;

    [ObservableProperty]
    private Guid _productoId;

    private bool _registroCompletado;
    [ObservableProperty] private string? _errorCatalogos;
    public bool HayErrorCatalogos => !string.IsNullOrWhiteSpace(ErrorCatalogos);
    partial void OnErrorCatalogosChanged(string? value) { OnPropertyChanged(nameof(HayErrorCatalogos)); RegistrarCommand.NotifyCanExecuteChanged(); }
    public ObservableCollection<ProductoAporteDto> Productos { get; } = [];
    public ProductoAporteDto? ProductoSeleccionado => Productos.FirstOrDefault(p => p.Id == ProductoId);
    public string ProductoResumen => ProductoSeleccionado?.Nombre ?? "Sin seleccionar";
    public string ValorNominalResumen => ProductoSeleccionado is null ? "—" : $"$ {ProductoSeleccionado.ValorNominal:N2}";
    public string MinimoCertificadosResumen => ProductoSeleccionado is null
        ? "—"
        : ProductoSeleccionado.MinimoCertificados.ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Texto inline bajo el selector de socio (sin control bindeado).</summary>
    public string? ErrorSocio => ObtenerError(nameof(Socio));

    public AporteAperturaViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore, IDialogService dialogos)
    {
        BusyMessage = "Aperturando cuenta de aportaciones...";
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
        _dialogos = dialogos;
        IniciarCarga(CargarAsync, _navigationStore.MostrarErrorInesperado);
    }

    protected override void AlCambiarError(string propiedad)
    {
        OnPropertyChanged(nameof(ErrorSocio));
    }

    partial void OnSocioChanged(SocioOperativoDto? value)
    {
        RevalidarSiTieneError(nameof(Socio), ValidarSocio);
        RegistrarCommand.NotifyCanExecuteChanged();
    }

    partial void OnProductoIdChanged(Guid value)
    {
        OnPropertyChanged(nameof(ProductoSeleccionado));
        OnPropertyChanged(nameof(ProductoResumen));
        OnPropertyChanged(nameof(ValorNominalResumen));
        OnPropertyChanged(nameof(MinimoCertificadosResumen));
        RevalidarSiTieneError(nameof(ProductoId), ValidarProducto);
        RegistrarCommand.NotifyCanExecuteChanged();
    }

    private bool PuedeRegistrar() => !IsBusy && !_registroCompletado && !HayErrorCatalogos && !HasErrors && _sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.AhorrosOperar);

    private bool ValidarSocio()
    {
        bool valido = Socio is { EstaActivo: true };
        AsignarError(nameof(Socio), valido ? null : "Elija un socio titular activo.");
        return valido;
    }

    private bool ValidarProducto()
    {
        return ValidarSeleccion(Productos.Select(p => p.Id), ProductoId, nameof(ProductoId), "Elija el tipo de aporte.");
    }

    [RelayCommand]
    private void AbrirSelectorSocio()
    {
        var vigente = CapturarContexto();
        _dialogos.MostrarSelectorSocio(
            socio => { if (vigente()) Socio = socio; },
            Socio?.NumeroDocumento ?? string.Empty);
    }

    [RelayCommand(CanExecute = nameof(PuedeRegistrar))]
    private async Task RegistrarAsync(CancellationToken ct)
    {
        if (!PuedeRegistrar()) return;
        LimpiarErrores();

        bool valido = ValidarSocio();
        valido &= ValidarProducto();
        if (!valido)
        {
            RegistrarCommand.NotifyCanExecuteChanged();
            return;
        }

        var socio = Socio;
        if (socio is null)
        {
            return;
        }

        var socioId = socio.Id;
        var socioNombre = socio.NombreCompleto;
        var productoId = ProductoId;
        var producto = ProductoResumen;
        _navigationStore.ShowConfirmation(
            title: "Confirmar apertura de aportes",
            message: $"¿Abrir una cuenta de aportes para {socioNombre} con el producto {producto}?",
            confirmText: "Abrir cuenta",
            confirmCommand: CrearConfirmacionVigente(async token => await EjecutarAperturaAsync(socioId, productoId, token)),
            isDanger: false,
            details:
            [
                ("Socio titular:", socioNombre),
                ("Producto:", producto),
                ("Valor nominal:", ValorNominalResumen),
                ("Mínimo de certificados:", MinimoCertificadosResumen),
            ]);
        await Task.CompletedTask;
    }

    private async Task EjecutarAperturaAsync(Guid socioId, Guid productoId, CancellationToken ct)
    {
        if (!PuedeRegistrar() || TokenVida.IsCancellationRequested) return;
        _navigationStore.CloseModal();
        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = _sesion.UsuarioId;
            var r = await EnviarAsync(new AbrirCuentaAporte(socioId, productoId, usuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _registroCompletado = true; RegistrarCommand.NotifyCanExecuteChanged();
            _navigationStore.MostrarExito("Cuenta de aportes abierta exitosamente.");
            _navigationStore.IrAAportes(socioId);
        }, _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand]
    private void Cancelar()
    {
        _navigationStore.IrAAportes();
    }

    [RelayCommand] private Task RecargarCatalogosAsync(CancellationToken ct) => IsBusy ? Task.CompletedTask : CargarAsync(ct);

    private async Task CargarAsync(CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {
            ErrorCatalogos = null; Productos.Clear();
            var r = await EnviarAsync(new ListarProductosAporte(SoloActivos: true), ct); ct.ThrowIfCancellationRequested();
            if (!r.EsExitoso) { ErrorCatalogos = "No se pudieron cargar los productos. Actualice el catálogo antes de abrir la cuenta."; _navigationStore.MostrarErrores(r.Errores); return; }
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
                OnPropertyChanged(nameof(ProductoSeleccionado));
                OnPropertyChanged(nameof(ProductoResumen));
                OnPropertyChanged(nameof(ValorNominalResumen));
                OnPropertyChanged(nameof(MinimoCertificadosResumen));
            }
        }, ex => { ErrorCatalogos = "No se pudieron cargar los productos."; _navigationStore.MostrarErrorInesperado(ex); });
    }
    protected override void OnPropertyChanged(System.ComponentModel.PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName == nameof(IsBusy)) RegistrarCommand.NotifyCanExecuteChanged();
    }
}
