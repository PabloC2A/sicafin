using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Ahorros.Consultas;
using SICAFIN.Application.Ahorros.Dtos;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Common;
using SICAFIN.Application.Productos.Consultas;
using SICAFIN.Application.Productos.Dtos;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Messages;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Domain.Ahorros;

namespace SICAFIN.Desktop.ViewModels.Captaciones.Ahorros;

/// <summary>
/// Ficha de libreta (equivale al detalle de savings-account de Mifos):
/// buscador, cabecera, movimientos y accesos a operar.
/// </summary>
public sealed partial class AhorroFichaViewModel : FichaCuentaBase
{
    private long _revisionCarga;
    private Func<bool> CapturarContexto(bool incluirCuenta = true)
    {
        var vida = TokenVida;
        var version = _sesion.Version;
        var revision = _revisionCarga;
        var entidad = Cuenta?.Id;
        return () => !vida.IsCancellationRequested && version == _sesion.Version && revision == _revisionCarga && (!incluirCuenta || entidad == Cuenta?.Id);
    }

    private Task<T> EnviarAsync<T>(IRequest<T> solicitud, CancellationToken ct)
    {
        var contexto = CapturarContexto();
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
    private readonly IFechaOperativa _fecha;

    [ObservableProperty]
    private CuentaAhorroDto? _cuenta;

    [ObservableProperty]
    private ProductoAhorroDto? _productoCuenta;

    [ObservableProperty]
    private int _selectedTabIndex;

    public ObservableCollection<CuentaAhorroDto> CuentasDelSocio { get; } = [];
    public ObservableCollection<MovimientoAhorroFila> Movimientos { get; } = [];
    public ObservableCollection<ProductoAhorroDto> ProductosAhorro { get; } = [];

    public string EncabezadoNombre => SocioTitular?.NombreCompleto ?? (Cuenta is null ? string.Empty : $"Libreta {Cuenta.NumeroCuenta}");
    public string EncabezadoInfo => Cuenta is null
        ? string.Empty
        : $"{ProductoCuenta?.Nombre ?? "Ahorro"} · Saldo $ {Cuenta.Saldo:N2}";

    protected override string InicialesPorDefecto => "AH";

    protected override string MensajeBusquedaVacia => TextosComunes.IngreseNumeroCuentaAhorro;

    public string BadgeKind => Cuenta?.Estado switch
    {
        nameof(EstadoCuentaAhorro.Activa) => "success",
        nameof(EstadoCuentaAhorro.Cerrada) => "cancelled",
        nameof(EstadoCuentaAhorro.PendienteAprobacion) => "pending",
        nameof(EstadoCuentaAhorro.Aprobada) => "pending",
        nameof(EstadoCuentaAhorro.Rechazada) => "error",
        nameof(EstadoCuentaAhorro.Desistida) => "cancelled",
        _ => "active",
    };

    public bool PuedeOperar => Cuenta?.EstaActiva == true && !IsBusy && !HayErrorConsulta;
    public bool PuedeDepositar => PuedeOperar && _sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.AhorrosOperar) && Cuenta?.BloqueoDeCreditos == false;
    public bool PuedeTransferir => PuedeOperar && _sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.AhorrosOperar) && Cuenta?.BloqueoDeDebitos == false && Cuenta?.FechaVencimiento is null;
    public bool PuedeRetirar => PuedeOperar && _sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.AhorrosOperar) && Cuenta?.BloqueoDeDebitos == false && (Cuenta?.FechaVencimiento is null || Cuenta.FechaVencimiento <= _fecha.Hoy)
        && (Cuenta?.BloqueadaHasta is null || Cuenta.BloqueadaHasta <= _fecha.Hoy);

    public bool PuedeLiquidarDpf => PuedeRetirar && Cuenta?.PuedeLiquidarseEl(_fecha.Hoy) == true;

    public string FechaUltimaActividadTexto => Cuenta?.FechaUltimaActividad is { Year: > 1 } fecha
        ? $"Última actividad: {fecha:dd/MM/yyyy}"
        : "Sin fecha de actividad registrada";

    public AhorroFichaViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore, IFechaOperativa fecha, IDialogService dialogos)
    {
        BusyMessage = "Consultando libreta...";
        _fecha = fecha;
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
        _dialogos = dialogos;
        Movimientos.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HayMovimientos));
    }

    partial void OnCuentaChanged(CuentaAhorroDto? value)
    {
        OnPropertyChanged(nameof(EncabezadoNombre));
        OnPropertyChanged(nameof(EncabezadoInfo));
        OnPropertyChanged(nameof(BadgeKind));
        OnPropertyChanged(nameof(PuedeOperar));
        OnPropertyChanged(nameof(PuedeTransferir));
        OnPropertyChanged(nameof(PuedeRetirar));
        OnPropertyChanged(nameof(PuedeLiquidarDpf));
        OnPropertyChanged(nameof(FechaUltimaActividadTexto));
        OnPropertyChanged(nameof(PuedeCorregirMovimientos));
        CargosCuenta.Clear(); CargosDisponiblesCuenta.Clear(); CargoCuentaSeleccionado = null;
        OnPropertyChanged(nameof(HayCargosCuenta)); OnPropertyChanged(nameof(HayCargosDisponiblesCuenta));
        CargarControlDeFondos(value);
        OnPropertyChanged(nameof(PuedeAsignarCargosCuenta));
        OnPropertyChanged(nameof(PuedeConcederCargosCuenta));
    }

    protected override void AlCambiarSocioTitular() => OnPropertyChanged(nameof(EncabezadoNombre));

    protected override void AlCambiarBusqueda() => BuscarCommand.NotifyCanExecuteChanged();

    partial void OnProductoCuentaChanged(ProductoAhorroDto? value)
    {
        OnPropertyChanged(nameof(EncabezadoInfo));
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
        var consultaVigente = CapturarContexto(false);
        if (!ValidarBusqueda())
        {
            BuscarCommand.NotifyCanExecuteChanged();
            return;
        }

        ErrorConsulta = null;
        await EjecutarOperacionAsync(async () =>
        {
            var r = await EnviarAsync(new ObtenerCuentaAhorro(BusquedaNumeroCuenta.Trim()), ct);
            if (!r.EsExitoso)
            {
                ErrorConsulta = "No se pudo consultar la libreta. Revise el número e intente nuevamente; la ficha previa se conserva si existe.";
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            await CargarDatosCompletosAsync(r.Valor, ct);
            if (!consultaVigente()) return;
            await CargarListaSocioAsync(r.Valor.ClienteId, ct);
        }, ex => { ErrorConsulta = "No se pudo consultar la libreta. Intente nuevamente."; _navigationStore.MostrarErrorInesperado(ex); });
    }

    [RelayCommand]
    private void AbrirSelectorSocio()
    {
        var vigente = CapturarContexto();
        _dialogos.MostrarSelectorSocio(
            socio => { if (!vigente()) return; IniciarCarga(ct => CargarCuentasDeSocioAsync(socio.Id, ct), _navigationStore.MostrarErrorInesperado); },
            SocioTitular?.NumeroDocumento ?? string.Empty);
    }

    [RelayCommand]
    private async Task SeleccionarCuentaAsync(CuentaAhorroDto cuenta, CancellationToken ct)
    {
        _revisionCarga++;
        if (cuenta.NumeroCuenta.Equals(Cuenta?.NumeroCuenta, StringComparison.OrdinalIgnoreCase))
        {
            _navigationStore.MostrarInformacion($"Ya está viendo la libreta {cuenta.NumeroCuenta}.", "Sin cambios");
            return;
        }

        await EjecutarOperacionAsync(() => CargarDatosCompletosAsync(cuenta, ct), _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand]
    private void Depositar()
    {
        if (Cuenta is null || !PuedeDepositar)
        {
            return;
        }

        _navigationStore.SolicitarNavegacion(Rutas.DepositoAhorro, new AhorroOperacionParams(Cuenta.NumeroCuenta, true));
    }

    [RelayCommand]
    private void Retirar()
    {
        if (Cuenta is null || !PuedeRetirar)
        {
            return;
        }

        _navigationStore.SolicitarNavegacion(Rutas.RetiroAhorro, new AhorroOperacionParams(Cuenta.NumeroCuenta, false));
    }

    [RelayCommand]
    private void Transferir()
    {
        if (Cuenta is null || !PuedeTransferir)
            return;

        _navigationStore.SolicitarNavegacion(
            Rutas.TransferenciaAhorro,
            new AhorroTransferenciaParams(Cuenta.NumeroCuenta));
    }

    [RelayCommand]
    private void IrMantenimiento()
    {
        if (Cuenta is null)
        {
            _navigationStore.SolicitarNavegacion(Rutas.MantenimientoAhorro);
            return;
        }

        _navigationStore.SolicitarNavegacion(Rutas.MantenimientoAhorro, Cuenta.NumeroCuenta);
    }

    [RelayCommand]
    private void LiquidarDpf()
    {
        if (Cuenta is null || !Cuenta.FechaVencimiento.HasValue || !PuedeOperar || !_sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.AhorrosOperar))
            return;

        var vencimiento = Cuenta.FechaVencimiento.Value.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        if (Cuenta.FechaVencimiento.Value > _fecha.Hoy)
        {
            _navigationStore.MostrarError($"El plazo fijo aún no vence. Se puede cerrar el {vencimiento}.");
            return;
        }

        var cuentaId = Cuenta.Id;
        bool liquidado = false;
        _navigationStore.ShowConfirmation(
            "Cerrar plazo fijo",
            $"Suma los intereses pendientes con su retención tributaria, entrega el total en efectivo y cierra la cuenta. Vence el {vencimiento}. Para otro medio de pago use Mantenimiento.",
            "Cerrar",
            CrearConfirmacionVigente(async ct =>
            {
                if (liquidado || Cuenta?.Id != cuentaId || !PuedeLiquidarDpf) return;
                await EjecutarLiquidarDpfAsync(cuentaId, () => liquidado = true, ct);
            }));
    }

    private async Task EjecutarLiquidarDpfAsync(Guid cuentaId, Action alRegistrar, CancellationToken ct)
    {
        if (Cuenta is null)
            return;

        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = _sesion.UsuarioId;

            var turno = await EnviarAsync(new ObtenerTurnoDelOperador(), ct);
            if (!turno.EsExitoso || turno.Valor is not { EstaAbierto: true })
            {
                _navigationStore.MostrarError("La entrega en efectivo exige el turno abierto del operador. Para otro medio use Mantenimiento."); return;
            }
            var turnoId = turno.Valor.Id;

            var medios = await EnviarAsync(
                new SICAFIN.Application.Catalogos.Consultas.ListarMediosPago(SoloActivos: true), ct);
            var medioId = medios.EsExitoso
                ? medios.Valor.FirstOrDefault(m => m.EsEfectivo)?.Id ?? Guid.Empty
                : Guid.Empty;
            if (medioId == Guid.Empty)
            {
                _navigationStore.MostrarError("No hay un medio de efectivo activo. Elija otro medio en Mantenimiento.");
                return;
            }

            var r = await EnviarAsync(new SICAFIN.Application.Ahorros.Comandos.LiquidarDpf(
                cuentaId, medioId, turnoId, usuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            alRegistrar();
            BusquedaNumeroCuenta = Cuenta.NumeroCuenta;
            _navigationStore.CloseModal();
            _navigationStore.MostrarExito($"Plazo fijo cerrado: se entregaron $ {r.Valor:N2}.", "Cierre listo");
            await BuscarAsync(ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Cerrando el plazo fijo...");
    }

    private async Task CargarCuentasDeSocioAsync(Guid socioId, CancellationToken ct)
    {
        ErrorConsulta = null;
        await EjecutarOperacionAsync(async () =>
        {
            var r = await EnviarAsync(new ListarCuentasAhorro(socioId), ct);
            if (!r.EsExitoso)
            {
                ErrorConsulta = "No se pudieron consultar las cuentas del socio. Intente nuevamente; la ficha previa se conserva si existe.";
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }
            if (r.Valor.Count == 0)
            {
                ErrorConsulta = "El socio seleccionado no posee libretas de ahorro registradas. La ficha previa se conserva si existe.";
                _navigationStore.MostrarError("El socio seleccionado no posee libretas de ahorro registradas.");
                return;
            }

            CuentasDelSocio.Clear();
            foreach (var c in r.Valor)
            {
                CuentasDelSocio.Add(c);
            }

            var primera = r.Valor.FirstOrDefault(c => c.EstaActiva) ?? r.Valor[0];
            await CargarDatosCompletosAsync(primera, ct);
        }, _navigationStore.MostrarErrorInesperado);
    }

    /// <summary>La pestaña Libretas siempre refleja al titular (best-effort).</summary>
    private async Task CargarListaSocioAsync(Guid socioId, CancellationToken ct)
    {
        try
        {
            var r = await EnviarAsync(new ListarCuentasAhorro(socioId), ct);
            CuentasDelSocio.Clear();
            if (r.EsExitoso)
            {
                foreach (var c in r.Valor)
                {
                    CuentasDelSocio.Add(c);
                }
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            CuentasDelSocio.Clear();
            _navigationStore.MostrarErrorInesperado(ex, "No se pudieron cargar las libretas del socio");
        }
    }

    private async Task CargarDatosCompletosAsync(CuentaAhorroDto dto, CancellationToken ct)
    {
        ErrorConsulta = null;
        // Una consulta parcial no debe conservar el titular de otra cuenta.
        SocioTitular = null;
        ProductoCuenta = null;
        Cuenta = dto;
        BusquedaNumeroCuenta = dto.NumeroCuenta;
        MovimientoSeleccionado = null;

        Movimientos.Clear();
        foreach (var mov in dto.Movimientos.OrderByDescending(m => m.Fecha))
        {
            Movimientos.Add(new MovimientoAhorroFila(mov));
        }

        try
        {
            var rSocio = await EnviarAsync(new ConsultarSocioOperativo(dto.ClienteId), ct);
            if (rSocio.EsExitoso)
            {
                SocioTitular = rSocio.Valor;
            }

            if (ProductosAhorro.Count == 0)
            {
                var rProd = await EnviarAsync(new ListarProductosAhorro(SoloActivos: false), ct);
                if (rProd.EsExitoso)
                {
                    foreach (var p in rProd.Valor)
                    {
                        ProductosAhorro.Add(p);
                    }
                }
            }

            ProductoCuenta = ProductosAhorro.FirstOrDefault(p => p.Id == dto.ProductoAhorroId);
            await CargarCargosCuentaAsync(dto.Id, ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            ErrorCargos = "No se pudo completar la consulta de cargos. Actualice la libreta antes de gestionarlos.";
            _navigationStore.MostrarErrorInesperado(ex, TextosComunes.TitularYProducto);
        }
    }
}
