using System;
using System.Collections.ObjectModel;
using System.Collections.Generic;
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
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Productos.Consultas;
using SICAFIN.Application.Productos.Dtos;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Domain.Ahorros;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Desktop.ViewModels.Captaciones.Ahorros;

public sealed record SolicitudAhorroFila(CuentaAhorroDto Cuenta, string Producto, string Titular = "Titular no disponible")
{
    public EstadoCuentaAhorro? EstadoDominio => Enum.TryParse<EstadoCuentaAhorro>(Cuenta.Estado, out var estado) && Enum.IsDefined(estado)
        ? estado : null;
    public bool EstaPendiente => EstadoDominio == EstadoCuentaAhorro.PendienteAprobacion;
    public bool EstaAprobada => EstadoDominio == EstadoCuentaAhorro.Aprobada;
    public string EstadoKind => EstadoDominio switch
    {
        EstadoCuentaAhorro.Aprobada => "success",
        EstadoCuentaAhorro.PendienteAprobacion => "pending",
        EstadoCuentaAhorro.Rechazada => "error",
        EstadoCuentaAhorro.Desistida => "cancelled",
        _ => "active"
    };
    public string EstadoTexto => EstaPendiente ? "Por aprobar" : Cuenta.Estado;
}

/// <summary>Bandeja del ciclo solicitud → aprobación → activación de una libreta.</summary>
public sealed partial class AhorroSolicitudesViewModel : TurnoCajaBase
{
    private long _revisionCarga;
    private Func<bool> CapturarContexto()
    {
        var vida = TokenVida;
        var version = _sesion.Version;
        var revision = _revisionCarga;
        return () => !vida.IsCancellationRequested && version == _sesion.Version && revision == _revisionCarga;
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
    public bool PuedeDecidir => PuedeAprobar || PuedeOperar;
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
        ErrorOperacion = string.Empty;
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
        if (value?.EsEfectivo == true) { Referencia = string.Empty; Banco = string.Empty; }
        OnPropertyChanged(nameof(MedioEsEfectivo));
        OnPropertyChanged(nameof(RequiereReferencia));
        ActivarSolicitudCommand.NotifyCanExecuteChanged();
    }

    partial void OnDepositoInicialChanged(decimal? value)
    {
        OnPropertyChanged(nameof(RequiereReferencia));
        ActivarSolicitudCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand]
    private Task ActualizarAsync(CancellationToken ct) => IsBusy ? Task.CompletedTask : CargarAsync(ct);

    [RelayCommand]
    private async Task AprobarAsync(SolicitudAhorroFila fila, CancellationToken ct)
    {
        if (!PuedeUsarBandeja || !PuedeAprobar || fila is null || !fila.EstaPendiente) return;
        ConfirmarCambio(
            "Aprobar solicitud de ahorro",
            "Revise la cuenta antes de aprobarla. La activación y el depósito inicial se realizarán en un paso posterior.",
            "Aprobar",
            new AprobarCuentaAhorro(fila.Cuenta.Id, _sesion.UsuarioId),
            "Solicitud aprobada.",
            false,
            fila);
        await Task.CompletedTask;
    }

    [RelayCommand]
    private async Task DeshacerAprobacionAsync(SolicitudAhorroFila fila, CancellationToken ct)
    {
        if (!PuedeUsarBandeja || !PuedeAprobar || fila is null || !fila.EstaAprobada) return;
        ConfirmarCambio(
            "Devolver solicitud a revisión",
            "La cuenta dejará de estar aprobada y deberá revisarse nuevamente antes de activarla.",
            "Volver a revisión",
            new DeshacerAprobacionCuentaAhorro(fila.Cuenta.Id, _sesion.UsuarioId),
            "La solicitud volvió a revisión.",
            false,
            fila);
        await Task.CompletedTask;
    }

    [RelayCommand]
    private async Task RechazarAsync(SolicitudAhorroFila fila, CancellationToken ct)
    {
        if (!PuedeUsarBandeja || !PuedeAprobar || fila is null || !fila.EstaPendiente) return;
        if (!HayMotivo()) return;
        string motivo = MotivoDecision.Trim();
        ConfirmarCambio(
            "Rechazar solicitud de ahorro",
            "La solicitud será rechazada con el motivo indicado. Confirme que corresponde al expediente revisado.",
            "Rechazar",
            new RechazarCuentaAhorro(fila.Cuenta.Id, _sesion.UsuarioId, motivo),
            "Solicitud rechazada.",
            true,
            fila,
            ("Motivo:", motivo));
        await Task.CompletedTask;
    }

    [RelayCommand]
    private async Task RetirarAsync(SolicitudAhorroFila fila, CancellationToken ct)
    {
        if (!PuedeUsarBandeja || !PuedeOperar || fila is null || !fila.EstaPendiente) return;
        if (!HayMotivo()) return;
        string motivo = MotivoDecision.Trim();
        ConfirmarCambio(
            "Retirar solicitud de ahorro",
            "La solicitud se retirará del proceso de aprobación. Confirme que el socio solicitó o autorizó este retiro.",
            "Retirar",
            new RetirarSolicitudCuentaAhorro(fila.Cuenta.Id, _sesion.UsuarioId, motivo),
            "Solicitud retirada.",
            true,
            fila,
            ("Motivo:", motivo));
        await Task.CompletedTask;
    }

    [RelayCommand]
    private void PrepararActivacion(SolicitudAhorroFila fila)
    {
        if (PuedeUsarBandeja && PuedeOperar && fila?.EstaAprobada == true) SolicitudSeleccionada = fila;
    }

    [RelayCommand]
    private void VerCuenta(SolicitudAhorroFila fila)
    {
        if (PuedeUsarBandeja && fila is not null)
            _navigationStore.IrAAhorros(fila.Cuenta.NumeroCuenta);
    }

    private bool PuedeActivarSolicitud() =>
        PuedeUsarBandeja && PuedeOperar
        && SolicitudSeleccionada?.EstaAprobada == true
        && (DepositoInicial ?? 0m) >= MinimoActivacion
        && (DepositoInicial is not > 0 || (_mediosCargados && MedioPagoSeleccionado is not null
            && (!MedioEsEfectivo || TurnoActivo is not null)));

    [RelayCommand(CanExecute = nameof(PuedeActivarSolicitud))]
    private async Task ActivarSolicitudAsync(CancellationToken ct)
    {
        if (!PuedeActivarSolicitud() || SolicitudSeleccionada is not { } fila) return;
        decimal? deposito = DepositoInicial is > 0 ? DepositoInicial : null;
        var medio = deposito.HasValue ? MedioPagoSeleccionado : null;
        Guid? turnoId = deposito.HasValue && medio?.EsEfectivo == true ? TurnoActivo?.Id : null;
        string? referencia = medio is null || medio.EsEfectivo || string.IsNullOrWhiteSpace(Referencia) ? null : Referencia.Trim();
        string? banco = medio is null || medio.EsEfectivo || string.IsNullOrWhiteSpace(Banco) ? null : Banco.Trim();
        var detalles = new[]
        {
            ("Cuenta:", fila.Cuenta.NumeroCuenta),
            ("Socio:", fila.Titular),
            ("Producto:", fila.Producto),
            ("Depósito inicial:", deposito.HasValue ? $"$ {deposito.Value:N2}" : "Sin depósito"),
            ("Medio de pago:", medio?.Nombre ?? "No aplica"),
            ("Referencia:", referencia ?? "No aplica"),
            ("Banco:", banco ?? "No aplica"),
        };

        _navigationStore.ShowConfirmation(
            "Activar cuenta de ahorro",
            "La cuenta quedará habilitada para operar. El depósito y los cargos de activación que correspondan se procesan en la misma operación; si el saldo no alcanza, la activación será rechazada.",
            "Activar cuenta",
            CrearConfirmacionVigente(token => EjecutarActivacionAsync(
                fila, deposito, medio?.Id, turnoId, referencia, banco, token)),
            details: detalles);
        await Task.CompletedTask;
    }

    private async Task EjecutarActivacionAsync(
        SolicitudAhorroFila fila,
        decimal? deposito,
        Guid? medioPagoId,
        Guid? turnoId,
        string? referencia,
        string? banco,
        CancellationToken ct)
    {
        _navigationStore.CloseModal();
        await EjecutarOperacionAsync(async () =>
        {
            ErrorOperacion = string.Empty;
            if (turnoId.HasValue)
            {
                await CargarTurnoAsync(token => EnviarAsync(new SICAFIN.Application.Caja.Consultas.ObtenerTurnoDelOperador(), token), ct);
                if (TurnoActivo?.Id != turnoId)
                {
                    ErrorOperacion = "El turno de caja cambió o ya no está disponible. Actualice y revise la activación antes de confirmar.";
                    return;
                }
            }
            var resultado = await EnviarAsync(new ActivarCuentaAhorro(
                fila.Cuenta.Id,
                _sesion.UsuarioId,
                deposito,
                medioPagoId,
                turnoId,
                referencia,
                banco), ct);
            if (!resultado.EsExitoso)
            {
                ErrorOperacion = SICAFIN.Desktop.Presentation.Messages.MensajesError.Unir(resultado.Errores);
                _navigationStore.MostrarErrores(resultado.Errores);
                return;
            }

            _navigationStore.MostrarExito("Cuenta activada y lista para operar.");
            SolicitudSeleccionada = null;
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

    private void ConfirmarCambio<T>(
        string titulo,
        string mensaje,
        string textoConfirmacion,
        T comando,
        string exito,
        bool esPeligroso,
        SolicitudAhorroFila fila,
        params (string Label, string Value)[] detallesAdicionales)
        where T : MediatR.IRequest<SICAFIN.Domain.Common.Resultado<Guid>>
    {
        var detalles = new[]
        {
            ("Cuenta:", fila.Cuenta.NumeroCuenta),
            ("Socio:", fila.Titular),
            ("Producto:", fila.Producto),
            ("Mínimo de apertura:", $"$ {fila.Cuenta.SaldoMinimoApertura:N2}"),
        }.Concat(detallesAdicionales).ToArray();

        _navigationStore.ShowConfirmation(
            titulo,
            mensaje,
            textoConfirmacion,
            CrearConfirmacionVigente(token => EjecutarCambioConfirmadoAsync(comando, exito, token)),
            esPeligroso,
            detalles);
    }

    private async Task EjecutarCambioConfirmadoAsync<T>(T comando, string exito, CancellationToken ct)
        where T : MediatR.IRequest<SICAFIN.Domain.Common.Resultado<Guid>>
    {
        _navigationStore.CloseModal();
        await EjecutarCambioAsync(comando, exito, ct);
    }

    private async Task EjecutarCambioAsync<T>(T comando, string exito, CancellationToken ct) where T : MediatR.IRequest<SICAFIN.Domain.Common.Resultado<Guid>>
    {
        await EjecutarOperacionAsync(async () =>
        {
            ErrorOperacion = string.Empty;
            var resultado = await EnviarAsync(comando, ct);
            if (!resultado.EsExitoso)
            {
                ErrorOperacion = SICAFIN.Desktop.Presentation.Messages.MensajesError.Unir(resultado.Errores);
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
            ErrorCatalogos = string.Empty;
            var productos = await EnviarAsync(new ListarProductosAhorro(SoloActivos: false), ct);
            if (productos.EsExitoso)
            {
                _productos.Clear();
                foreach (var producto in productos.Valor) _productos.Add(producto);
            }
            else ErrorCatalogos = "No se pudieron actualizar los nombres de los productos.";

            _mediosCargados = false;
            MediosPago.Clear();
            MedioPagoSeleccionado = null;
            var medios = await EnviarAsync(new ListarMediosPago(SoloActivos: true), ct);
            if (medios.EsExitoso)
            {
                _mediosCargados = true;
                foreach (var medio in medios.Valor) MediosPago.Add(medio);
            }
            else ErrorCatalogos = "No se pudieron actualizar los medios de pago. Actualice antes de activar con depósito.";

            await CargarTurnoAsync(token => EnviarAsync(new SICAFIN.Application.Caja.Consultas.ObtenerTurnoDelOperador(), token), ct);
            await CargarSolicitudesAsync(ct);
        }, ex => { ErrorCarga = "No se pudieron actualizar las solicitudes. Vuelva a intentar."; _navigationStore.MostrarErrorInesperado(ex); }, mensaje: "Cargando solicitudes de ahorro...");
    }

    private async Task CargarSolicitudesAsync(CancellationToken ct)
    {
        try { await CargarSolicitudesCoreAsync(ct); }
        catch (OperationCanceledException) { throw; }
        catch (Exception)
        {
            ErrorCarga = "No se pudieron actualizar las solicitudes. Vuelva a consultar antes de decidir.";
            throw;
        }
    }

    private async Task CargarSolicitudesCoreAsync(CancellationToken ct)
    {
        _revisionCarga++;
        ErrorCarga = string.Empty;
        var estado = FiltroSeleccionado.Estado;
        var resultado = await EnviarAsync(new ListarSolicitudesCuentaAhorro(estado), ct);
        ct.ThrowIfCancellationRequested();
        if (!resultado.EsExitoso)
        {
            ErrorCarga = "No se pudieron actualizar las solicitudes. Los datos anteriores se conservan; vuelva a consultar antes de decidir.";
            _navigationStore.MostrarErrores(resultado.Errores);
            return;
        }

        _consultaCargada = true;
        _estadoConsultado = estado;
        Solicitudes.Clear();
        var titulares = new Dictionary<Guid, string>();
        foreach (var cuenta in resultado.Valor)
        {
            if (!titulares.TryGetValue(cuenta.ClienteId, out var titular))
            {
                var cliente = await EnviarAsync(new ConsultarSocioOperativo(cuenta.ClienteId), ct);
                titular = cliente is { EsExitoso: true } ? cliente.Valor.NombreCompleto : "Titular no disponible";
                titulares[cuenta.ClienteId] = titular;
            }
            string producto = _productos.FirstOrDefault(p => p.Id == cuenta.ProductoAhorroId)?.Nombre ?? "Producto no disponible";
            Solicitudes.Add(new(cuenta, producto, titular));
        }

        SolicitudSeleccionada = null;
        OnPropertyChanged(nameof(HaySolicitudes));
        FiltrarLista();
        NotificarEstadoBandeja();
    }
}
