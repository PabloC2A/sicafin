using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Aportes.Comandos;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Productos.Consultas;
using SICAFIN.Application.Productos.Dtos;
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Dialogs;

namespace SICAFIN.Desktop.ViewModels.Captaciones.Aportes;

/// <summary>
/// Apertura de cuenta de aportaciones vinculada a socio y producto.
/// </summary>
public sealed partial class AporteAperturaViewModel : ViewModelBase
{
    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly NavigationStore _navigationStore;
    private readonly IDialogService _dialogos;

    [ObservableProperty]
    private ClienteDto? _socio;

    [ObservableProperty]
    private Guid _productoId;

    public ObservableCollection<ProductoAporteDto> Productos { get; } = [];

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

    partial void OnSocioChanged(ClienteDto? value)
    {
        RevalidarSiTieneError(nameof(Socio), ValidarSocio);
        RegistrarCommand.NotifyCanExecuteChanged();
    }

    partial void OnProductoIdChanged(Guid value)
    {
        RevalidarSiTieneError(nameof(ProductoId), ValidarProducto);
        RegistrarCommand.NotifyCanExecuteChanged();
    }

    private bool PuedeRegistrar() => !HasErrors;

    private bool ValidarSocio()
    {
        bool valido = Socio is not null;
        AsignarError(nameof(Socio), valido ? null : "Debe seleccionar un socio titular del padrón.");
        return valido;
    }

    private bool ValidarProducto()
    {
        bool valido = ProductoId != Guid.Empty;
        AsignarError(nameof(ProductoId), valido ? null : "Debe seleccionar un producto de aportación financiero.");
        return valido;
    }

    [RelayCommand]
    private void AbrirSelectorSocio()
    {
        _dialogos.MostrarSelectorSocio(
            socio => Socio = socio,
            Socio?.NumeroDocumento ?? string.Empty);
    }

    [RelayCommand(CanExecute = nameof(PuedeRegistrar))]
    private async Task RegistrarAsync(CancellationToken ct)
    {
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

        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = _sesion.UsuarioId;
            var r = await _mediador.Send(new AbrirCuentaAporte(socio.Id, ProductoId, usuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.ShowSuccess("¡Cuenta de aportaciones aperturada exitosamente!");
            _navigationStore.SolicitarNavegacion(Rutas.Aportes, socio.Id);
        }, _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand]
    private void Cancelar()
    {
        _navigationStore.SolicitarNavegacion(Rutas.Aportes);
    }

    private async Task CargarAsync(CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new ListarProductosAporte(SoloActivos: true), ct);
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
