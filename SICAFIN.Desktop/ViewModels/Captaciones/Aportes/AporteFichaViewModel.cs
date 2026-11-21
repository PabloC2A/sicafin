using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Aportes.Consultas;
using SICAFIN.Application.Aportes.Dtos;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Productos.Consultas;
using SICAFIN.Application.Productos.Dtos;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Messages;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Domain.Aportes;

namespace SICAFIN.Desktop.ViewModels.Captaciones.Aportes;

/// <summary>
/// Parámetro de navegación hacia compra/cierre con la cuenta ya identificada.
/// </summary>
public sealed record AporteCuentaParams(string NumeroCuenta, Guid SocioId);

/// <summary>
/// Ficha de cuenta de aportaciones: buscador, cabecera, movimientos y
/// accesos a comprar certificados, liquidar y excedentes.
/// </summary>
public sealed partial class AporteFichaViewModel : FichaCuentaBase
{
    private long _revisionCarga;
    private Func<bool> CapturarContexto(bool incluirSeleccion = true)
    {
        var vida = TokenVida;
        var version = _sesion.Version;
        var revision = _revisionCarga;
        var cuenta = Cuenta?.Id;
        return () => !vida.IsCancellationRequested && version == _sesion.Version && revision == _revisionCarga && (!incluirSeleccion || cuenta == Cuenta?.Id);
    }

    private Task<T> EnviarAsync<T>(IRequest<T> solicitud, CancellationToken ct)
    {
        var contexto = CapturarContexto();
        var modal = _navigationStore.CurrentModalViewModel;
        return SolicitudVigente.EnviarAsync(_mediador, solicitud, _sesion,
            () => contexto() && ReferenceEquals(modal, _navigationStore.CurrentModalViewModel), TokenVida, ct);
    }

    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly NavigationStore _navigationStore;
    private readonly IDialogService _dialogos;

    [ObservableProperty]
    private CuentaAporteDto? _cuenta;

    [ObservableProperty]
    private ProductoAporteDto? _productoCuenta;

    [ObservableProperty]
    private int _selectedTabIndex;

    public ObservableCollection<CuentaAporteDto> CuentasDelSocio { get; } = [];
    public ObservableCollection<MovimientoAporteFila> Movimientos { get; } = [];
    public ObservableCollection<ProductoAporteDto> ProductosAporte { get; } = [];

    public string EncabezadoNombre => SocioTitular?.NombreCompleto ?? (Cuenta is null ? string.Empty : $"Cuenta {Cuenta.NumeroCuenta}");
    public string EncabezadoInfo => Cuenta is null
        ? string.Empty
        : $"{ProductoCuenta?.Nombre ?? "Aportaciones"} · {Cuenta.Certificados} cert. · Total $ {Cuenta.Total:N2}";

    protected override string InicialesPorDefecto => "AP";

    protected override string MensajeBusquedaVacia => "Ingrese un número de cuenta de aportes o seleccione un socio con la lupa.";

    public string BadgeKind => Cuenta?.Estado switch
    {
        nameof(EstadoCuentaAporte.Activa) => "success",
        nameof(EstadoCuentaAporte.Cerrada) => "cancelled",
        _ => "active",
    };

    public bool PuedeOperar => Cuenta?.EstaActiva == true && !IsBusy && !HayErrorConsulta && _sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.AhorrosOperar);
    public bool PuedeVerExcedentes => _sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.ContabilidadRegistrar);

    public AporteFichaViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore, IDialogService dialogos)
    {
        BusyMessage = "Consultando cuenta de aportes...";
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
        _dialogos = dialogos;
        Movimientos.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HayMovimientos));
    }

    partial void OnCuentaChanged(CuentaAporteDto? value)
    {
        Movimientos.Clear();
        if (value != null)
        {
            foreach (var m in value.Movimientos.OrderByDescending(x => x.Fecha))
            {
                Movimientos.Add(new(m));
            }
        }

        OnPropertyChanged(nameof(EncabezadoNombre));
        OnPropertyChanged(nameof(EncabezadoInfo));
        OnPropertyChanged(nameof(BadgeKind));
        OnPropertyChanged(nameof(PuedeOperar));
    }

    protected override void AlCambiarSocioTitular() => OnPropertyChanged(nameof(EncabezadoNombre));

    protected override void AlCambiarBusqueda() => BuscarCommand.NotifyCanExecuteChanged();

    partial void OnProductoCuentaChanged(ProductoAporteDto? value)
    {
        OnPropertyChanged(nameof(EncabezadoInfo));
    }

    public void CargarPorSocio(Guid socioId)
    {
        IniciarCarga(ct => CargarCuentasDeSocioAsync(socioId, ct), _navigationStore.MostrarErrorInesperado);
    }

    private bool PuedeBuscar() => !HasErrors;

    public void CargarPorNumero(string numeroCuenta)
    {
        BusquedaNumeroCuenta = numeroCuenta;
        IniciarCarga(BuscarAsync, _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand(CanExecute = nameof(PuedeBuscar))]
    private async Task BuscarAsync(CancellationToken ct)
    {
        _revisionCarga++;
        if (!ValidarBusqueda())
        {
            BuscarCommand.NotifyCanExecuteChanged();
            return;
        }

        ErrorConsulta = null;
        await EjecutarOperacionAsync(async () =>
        {
            var numero = BusquedaNumeroCuenta.Trim();
            var consultada = await EnviarAsync(new ObtenerCuentaAporte(numero), ct);
            ct.ThrowIfCancellationRequested();
            if (consultada.EsExitoso)
            {
                await RefrescarCuentaAsync(consultada.Valor, ct);
                return;
            }

            ErrorConsulta = "No se pudo consultar la cuenta indicada. La ficha previa se conserva.";
            _navigationStore.MostrarErrores(consultada.Errores);
        }, ex => { ErrorConsulta = "No se pudo actualizar la cuenta de aportes. Intente nuevamente."; _navigationStore.MostrarErrorInesperado(ex); });
    }

    [RelayCommand]
    private void AbrirSelectorSocio()
    {
        var vigente = CapturarContexto();
        _dialogos.MostrarSelectorSocio(
            socio => { if (vigente()) IniciarCarga(ct => CargarCuentasDeSocioAsync(socio.Id, ct), _navigationStore.MostrarErrorInesperado); },
            SocioTitular?.NumeroDocumento ?? string.Empty);
    }

    [RelayCommand]
    private async Task SeleccionarCuentaAsync(CuentaAporteDto cuenta, CancellationToken ct)
    {
        _revisionCarga++;
        if (cuenta.NumeroCuenta.Equals(Cuenta?.NumeroCuenta, StringComparison.OrdinalIgnoreCase))
        {
            _navigationStore.MostrarInformacion($"Ya está viendo la cuenta {cuenta.NumeroCuenta}.", "Sin cambios");
            return;
        }

        await EjecutarOperacionAsync(() => RefrescarCuentaAsync(cuenta, ct), ex => { ErrorConsulta = "No se pudo actualizar la cuenta de aportes."; _navigationStore.MostrarErrorInesperado(ex); });
    }

    [RelayCommand]
    private void Comprar()
    {
        if (Cuenta is null || !PuedeOperar)
        {
            return;
        }

        _navigationStore.SolicitarNavegacion(Rutas.CompraCertificados, new AporteCuentaParams(Cuenta.NumeroCuenta, Cuenta.ClienteId));
    }

    [RelayCommand]
    private void IrCierre()
    {
        if (Cuenta is null)
        {
            _navigationStore.SolicitarNavegacion(Rutas.CierreAporte);
            return;
        }

        _navigationStore.SolicitarNavegacion(Rutas.CierreAporte, new AporteCuentaParams(Cuenta.NumeroCuenta, Cuenta.ClienteId));
    }

    [RelayCommand]
    private void IrExcedentes()
    {
        if (!PuedeVerExcedentes) return;
        _navigationStore.SolicitarNavegacion(Rutas.ExcedentesAporte);
    }

    private async Task CargarCuentasDeSocioAsync(Guid socioId, CancellationToken ct)
    {
        _revisionCarga++;
        ErrorConsulta = null;
        await EjecutarOperacionAsync(async () =>
        {
            var r = await EnviarAsync(new ListarCuentasAporte(socioId), ct);
            ct.ThrowIfCancellationRequested();
            if (!r.EsExitoso)
            {
                ErrorConsulta = "No se pudieron consultar las cuentas del socio. Intente nuevamente; la ficha previa se conserva si existe.";
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }
            if (r.Valor.Count == 0)
            {
                ErrorConsulta = "El socio seleccionado no posee cuentas de aportación registradas. La ficha previa se conserva si existe.";
                _navigationStore.MostrarError("El socio seleccionado no posee cuentas de aportación registradas.");
                return;
            }

            CuentasDelSocio.Clear();
            foreach (var c in r.Valor)
            {
                CuentasDelSocio.Add(c);
            }

            var primera = r.Valor.FirstOrDefault(c => c.EstaActiva) ?? r.Valor[0];
            await CargarDatosCompletosAsync(primera, ct);
        }, ex => { ErrorConsulta = "No se pudieron consultar las cuentas del socio."; _navigationStore.MostrarErrorInesperado(ex); });
    }

    private async Task RefrescarCuentaAsync(CuentaAporteDto previa, CancellationToken ct)
    {
        var r = await EnviarAsync(new ListarCuentasAporte(previa.ClienteId), ct); ct.ThrowIfCancellationRequested();
        if (!r.EsExitoso) { ErrorConsulta = "No se pudo actualizar la cuenta. La información previa se conserva."; _navigationStore.MostrarErrores(r.Errores); return; }
        var actual = r.Valor.FirstOrDefault(c => c.Id == previa.Id);
        if (actual is null) { ErrorConsulta = "La cuenta ya no está disponible. No se seleccionó otra cuenta."; return; }
        CuentasDelSocio.Clear(); foreach (var cuenta in r.Valor) CuentasDelSocio.Add(cuenta);
        await CargarDatosCompletosAsync(actual, ct);
    }

    private async Task CargarDatosCompletosAsync(CuentaAporteDto dto, CancellationToken ct)
    {
        ErrorConsulta = null;
        // Una consulta parcial no debe conservar el titular de otra cuenta.
        SocioTitular = null;
        ProductoCuenta = null;
        Cuenta = dto;
        BusquedaNumeroCuenta = dto.NumeroCuenta;

        try
        {
            var rSocio = await EnviarAsync(new ConsultarSocioOperativo(dto.ClienteId), ct);
            if (rSocio.EsExitoso)
            {
                SocioTitular = rSocio.Valor;
            }

            if (ProductosAporte.Count == 0)
            {
                var rProd = await EnviarAsync(new ListarProductosAporte(SoloActivos: false), ct);
                if (rProd.EsExitoso)
                {
                    foreach (var p in rProd.Valor)
                    {
                        ProductosAporte.Add(p);
                    }
                }
            }

            ProductoCuenta = ProductosAporte.FirstOrDefault(p => p.Id == dto.ProductoAporteId);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore.MostrarErrorInesperado(ex, TextosComunes.TitularYProducto);
        }
    }
}
