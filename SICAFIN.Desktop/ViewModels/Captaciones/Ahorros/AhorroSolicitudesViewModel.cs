using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Ahorros.Consultas;
using SICAFIN.Application.Ahorros.Dtos;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Application.Productos.Consultas;
using SICAFIN.Application.Productos.Dtos;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Domain.Ahorros;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Desktop.ViewModels.Captaciones.Ahorros;

public sealed record SolicitudAhorroFila(CuentaAhorroDto Cuenta, string Producto)
{
    public EstadoCuentaAhorro EstadoDominio => Enum.TryParse<EstadoCuentaAhorro>(Cuenta.Estado, out var estado)
        ? estado
        : EstadoCuentaAhorro.PendienteAprobacion;
    public bool EstaPendiente => EstadoDominio == EstadoCuentaAhorro.PendienteAprobacion;
    public bool EstaAprobada => EstadoDominio == EstadoCuentaAhorro.Aprobada;
    public string EstadoKind => EstaAprobada ? "success" : "warning";
}

/// <summary>Bandeja del ciclo solicitud → aprobación → activación de una libreta.</summary>
public sealed partial class AhorroSolicitudesViewModel : TurnoCajaBase
{
    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly NavigationStore _navigationStore;

    public ObservableCollection<SolicitudAhorroFila> Solicitudes { get; } = [];
    public ObservableCollection<MedioPagoDto> MediosPago { get; } = [];
    private readonly ObservableCollection<ProductoAhorroDto> _productos = [];

    [ObservableProperty] private SolicitudAhorroFila? _solicitudSeleccionada;
    [ObservableProperty] private MedioPagoDto? _medioPagoSeleccionado;
    [ObservableProperty] private decimal? _depositoInicial;
    [ObservableProperty] private string _referencia = string.Empty;
    [ObservableProperty] private string _banco = string.Empty;
    [ObservableProperty] private string _motivoDecision = string.Empty;

    public bool HaySolicitudes => Solicitudes.Count != 0;
    public bool PuedeAprobar => _sesion.Tiene(Permisos.AhorrosAprobar);
    public bool PuedeOperar => _sesion.Tiene(Permisos.AhorrosOperar);
    public bool PreparandoActivacion => SolicitudSeleccionada?.EstaAprobada == true;
    public bool MedioEsEfectivo => MedioPagoSeleccionado?.EsEfectivo == true;
    public decimal MinimoActivacion => SolicitudSeleccionada?.Cuenta.SaldoMinimoApertura ?? 0m;
    public string EtiquetaDeposito => MinimoActivacion > 0
        ? $"Depósito inicial * (mínimo $ {MinimoActivacion:N2})"
        : "Depósito inicial (opcional)";

    public AhorroSolicitudesViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore)
    {
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
        BusyMessage = "Cargando solicitudes de ahorro...";
        IniciarCarga(CargarAsync, ex => navigationStore.MostrarErrorInesperado(ex, "Error al cargar solicitudes de ahorro"));
    }

    partial void OnSolicitudSeleccionadaChanged(SolicitudAhorroFila? value)
    {
        DepositoInicial = null;
        MedioPagoSeleccionado = null;
        Referencia = string.Empty;
        Banco = string.Empty;
        OnPropertyChanged(nameof(PreparandoActivacion));
        OnPropertyChanged(nameof(MinimoActivacion));
        OnPropertyChanged(nameof(EtiquetaDeposito));
        ActivarSolicitudCommand.NotifyCanExecuteChanged();
    }

    partial void OnMedioPagoSeleccionadoChanged(MedioPagoDto? value)
    {
        OnPropertyChanged(nameof(MedioEsEfectivo));
        ActivarSolicitudCommand.NotifyCanExecuteChanged();
    }

    partial void OnDepositoInicialChanged(decimal? value) => ActivarSolicitudCommand.NotifyCanExecuteChanged();

    [RelayCommand]
    private Task ActualizarAsync(CancellationToken ct) => CargarAsync(ct);

    [RelayCommand]
    private async Task AprobarAsync(SolicitudAhorroFila fila, CancellationToken ct)
    {
        if (!PuedeAprobar || fila is null || !fila.EstaPendiente) return;
        await EjecutarCambioAsync(new AprobarCuentaAhorro(fila.Cuenta.Id, _sesion.UsuarioId), "Solicitud aprobada.", ct);
    }

    [RelayCommand]
    private async Task DeshacerAprobacionAsync(SolicitudAhorroFila fila, CancellationToken ct)
    {
        if (!PuedeAprobar || fila is null || !fila.EstaAprobada) return;
        await EjecutarCambioAsync(new DeshacerAprobacionCuentaAhorro(fila.Cuenta.Id, _sesion.UsuarioId), "La solicitud volvió a revisión.", ct);
    }

    [RelayCommand]
    private async Task RechazarAsync(SolicitudAhorroFila fila, CancellationToken ct)
    {
        if (!PuedeAprobar || fila is null || !fila.EstaPendiente) return;
        if (!HayMotivo()) return;
        await EjecutarCambioAsync(new RechazarCuentaAhorro(fila.Cuenta.Id, _sesion.UsuarioId, MotivoDecision.Trim()), "Solicitud rechazada.", ct);
    }

    [RelayCommand]
    private async Task RetirarAsync(SolicitudAhorroFila fila, CancellationToken ct)
    {
        if (!PuedeOperar || fila is null || !fila.EstaPendiente) return;
        if (!HayMotivo()) return;
        await EjecutarCambioAsync(new RetirarSolicitudCuentaAhorro(fila.Cuenta.Id, _sesion.UsuarioId, MotivoDecision.Trim()), "Solicitud retirada.", ct);
    }

    [RelayCommand]
    private void PrepararActivacion(SolicitudAhorroFila fila) => SolicitudSeleccionada = fila;

    private bool PuedeActivarSolicitud() =>
        PuedeOperar
        && SolicitudSeleccionada?.EstaAprobada == true
        && (DepositoInicial ?? 0m) >= MinimoActivacion
        && (DepositoInicial is not > 0 || MedioPagoSeleccionado is not null)
        && (!MedioEsEfectivo || TurnoActivo is not null);

    [RelayCommand(CanExecute = nameof(PuedeActivarSolicitud))]
    private async Task ActivarSolicitudAsync(CancellationToken ct)
    {
        if (SolicitudSeleccionada is not { } fila) return;
        await EjecutarOperacionAsync(async () =>
        {
            var resultado = await _mediador.Send(new ActivarCuentaAhorro(
                fila.Cuenta.Id,
                _sesion.UsuarioId,
                DepositoInicial is > 0 ? DepositoInicial : null,
                DepositoInicial is > 0 ? MedioPagoSeleccionado?.Id : null,
                DepositoInicial is > 0 && MedioEsEfectivo ? TurnoActivo?.Id : null,
                string.IsNullOrWhiteSpace(Referencia) ? null : Referencia.Trim(),
                string.IsNullOrWhiteSpace(Banco) ? null : Banco.Trim()), ct);
            if (!resultado.EsExitoso)
            {
                _navigationStore.MostrarErrores(resultado.Errores);
                return;
            }

            _navigationStore.MostrarExito("Cuenta activada y lista para operar.");
            _navigationStore.SolicitarNavegacion(Rutas.Ahorros, fila.Cuenta.NumeroCuenta);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Activando cuenta de ahorro...");
    }

    [RelayCommand]
    private void CancelarActivacion() => SolicitudSeleccionada = null;

    private bool HayMotivo()
    {
        if (!string.IsNullOrWhiteSpace(MotivoDecision)) return true;
        _navigationStore.MostrarError("Ingrese el motivo de la decisión.");
        return false;
    }

    private async Task EjecutarCambioAsync<T>(T comando, string exito, CancellationToken ct) where T : MediatR.IRequest<SICAFIN.Domain.Common.Resultado<Guid>>
    {
        await EjecutarOperacionAsync(async () =>
        {
            var resultado = await _mediador.Send(comando, ct);
            if (!resultado.EsExitoso)
            {
                _navigationStore.MostrarErrores(resultado.Errores);
                return;
            }

            MotivoDecision = string.Empty;
            _navigationStore.MostrarExito(exito);
            await CargarSolicitudesAsync(ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Actualizando solicitud...");
    }

    private async Task CargarAsync(CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {
            var productos = await _mediador.Send(new ListarProductosAhorro(SoloActivos: false), ct);
            if (productos.EsExitoso)
            {
                _productos.Clear();
                foreach (var producto in productos.Valor) _productos.Add(producto);
            }

            var medios = await _mediador.Send(new ListarMediosPago(SoloActivos: true), ct);
            if (medios.EsExitoso)
            {
                MediosPago.Clear();
                foreach (var medio in medios.Valor) MediosPago.Add(medio);
            }

            await CargarTurnoAsync(_mediador, ct);
            await CargarSolicitudesAsync(ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Cargando solicitudes de ahorro...");
    }

    private async Task CargarSolicitudesAsync(CancellationToken ct)
    {
        var resultado = await _mediador.Send(new ListarSolicitudesCuentaAhorro(), ct);
        if (!resultado.EsExitoso)
        {
            _navigationStore.MostrarErrores(resultado.Errores);
            return;
        }

        Solicitudes.Clear();
        foreach (var cuenta in resultado.Valor)
        {
            string producto = _productos.FirstOrDefault(p => p.Id == cuenta.ProductoAhorroId)?.Nombre ?? "Producto no disponible";
            Solicitudes.Add(new(cuenta, producto));
        }

        SolicitudSeleccionada = null;
        OnPropertyChanged(nameof(HaySolicitudes));
    }
}
