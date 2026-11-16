using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Aportes.Comandos;
using SICAFIN.Application.Aportes.Consultas;
using SICAFIN.Application.Aportes.Dtos;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;

namespace SICAFIN.Desktop.ViewModels.Captaciones.Aportes;

/// <summary>
/// Compra de certificados en ventanilla. Respeta la Regla de Ventanilla.
/// </summary>
public sealed partial class AporteCompraViewModel : MediosPagoBase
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

    private IAsyncRelayCommand CrearConfirmacionVigente(Func<CancellationToken, Task> ejecutar)
    {
        var contexto = CapturarContexto();
        return ConfirmacionVigente.Crear(_sesion, ejecutar, () => contexto() && !IsBusy, TokenVida);
    }

    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly NavigationStore _navigationStore;

    [ObservableProperty]
    private CuentaAporteDto? _cuenta;

    [ObservableProperty]
    private int _certificados = 1;

    [ObservableProperty]
    private MovimientoAporteDto? _ultimoMovimiento;

    public DateTime? FechaRegistroLocal => UltimoMovimiento is { } movimiento
        ? DateTime.SpecifyKind(movimiento.Fecha, DateTimeKind.Utc).ToLocalTime() : null;
    partial void OnUltimoMovimientoChanged(MovimientoAporteDto? value) => OnPropertyChanged(nameof(FechaRegistroLocal));

    [ObservableProperty]
    private Guid _idUltimoMovimiento;

    [ObservableProperty]
    private bool _mostrarRecibo;

    [ObservableProperty] private string? _errorConsulta;
    [ObservableProperty] private bool _datosReciboDisponibles;
    public bool MostrarCabeceraCuenta => Cuenta is not null && (!MostrarRecibo || DatosReciboDisponibles);
    public bool HayErrorConsulta => !string.IsNullOrWhiteSpace(ErrorConsulta);
    partial void OnErrorConsultaChanged(string? value) { OnPropertyChanged(nameof(HayErrorConsulta)); ConfirmarCommand.NotifyCanExecuteChanged(); }
    partial void OnMostrarReciboChanged(bool value) { ConfirmarCommand.NotifyCanExecuteChanged(); OnPropertyChanged(nameof(MostrarCabeceraCuenta)); }
    partial void OnDatosReciboDisponiblesChanged(bool value) => OnPropertyChanged(nameof(MostrarCabeceraCuenta));
    public decimal TotalCalculado => Cuenta != null ? Certificados * Cuenta.ValorNominal : 0m;
    public string MedioPagoResumen => MedioPagoNombre ?? "Sin seleccionar";

    /// <summary>Efectivo elegido sin turno abierto: se avisa antes de operar.</summary>
    public bool NecesitaTurno =>
        MediosPago.FirstOrDefault(m => m.Id == MedioPagoId)?.EsEfectivo == true && TurnoActivo is null;

    public string CajeroActual => _sesion.UsuarioId;

    public string CodigoRecibo => MostrarRecibo ? $"Cuenta {Cuenta?.NumeroCuenta}" : string.Empty;

    public AporteCompraViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore)
    {
        BusyMessage = "Procesando compra de certificados...";
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
    }

    partial void OnCertificadosChanged(int value)
    {
        OnPropertyChanged(nameof(TotalCalculado));
        RevalidarSiTieneError(nameof(Certificados), ValidarCertificados);
        ConfirmarCommand.NotifyCanExecuteChanged();
    }

    partial void OnCuentaChanged(CuentaAporteDto? value) { OnPropertyChanged(nameof(TotalCalculado)); OnPropertyChanged(nameof(MostrarCabeceraCuenta)); }

    protected override void AlCambiarMedioPago()
    {
        OnPropertyChanged(nameof(NecesitaTurno));
        OnPropertyChanged(nameof(MedioPagoResumen));
        ConfirmarCommand.NotifyCanExecuteChanged();
    }

    private bool PuedeConfirmar() => !IsBusy && !MostrarRecibo && !HayErrorConsulta && !HasErrors && Cuenta?.EstaActiva == true && _sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.AhorrosOperar);

    private bool ValidarCertificados()
    {
        return ValidarEnteroPositivo(Certificados, nameof(Certificados), "número de certificados a comprar");
    }

    public void Inicializar(AporteCuentaParams parametros)
    {
        IniciarCarga(ct => CargarAsync(parametros, ct), _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand(CanExecute = nameof(PuedeConfirmar))]
    private async Task ConfirmarAsync(CancellationToken ct)
    {
        if (IsBusy || MostrarRecibo || HayErrorConsulta || !_sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.AhorrosOperar)) return;
        if (Cuenta is null)
        {
            _navigationStore.MostrarError("Sin cuenta de aportes cargada para operar.");
            return;
        }

        if (!Cuenta.EstaActiva)
        {
            _navigationStore.MostrarError($"La cuenta {Cuenta.NumeroCuenta} se encuentra '{Cuenta.Estado}'. No admite movimientos.");
            return;
        }

        bool valido = ValidarCertificados();
        valido &= ValidarMedioPago();
        valido &= ValidarReferencia();
        if (!valido)
        {
            ConfirmarCommand.NotifyCanExecuteChanged();
            return;
        }

        var medio = MediosPago.First(m => m.Id == MedioPagoId);
        if (medio.EsEfectivo && TurnoActivo is null)
        {
            _navigationStore.MostrarError("Regla de Ventanilla: todo movimiento de efectivo exige turno de caja abierto.");
            return;
        }

        var cuenta = Cuenta;
        var referencia = !medio.EsEfectivo && !string.IsNullOrWhiteSpace(Referencia) ? Referencia.Trim() : null;
        var banco = !medio.EsEfectivo && !string.IsNullOrWhiteSpace(Banco) ? Banco.Trim() : null;
        var turnoRevisado = medio.EsEfectivo ? TurnoActivo?.Id : null;
        bool registrada = false;
        var numero = Cuenta.NumeroCuenta;
        var socioId = Cuenta.ClienteId;
        var cantidad = Certificados;
        var total = TotalCalculado;
        _navigationStore.ShowConfirmation(
            title: "Compra de certificados",
            message: $"¿Confirma la compra de {cantidad} certificado(s) por $ {total:N2}?",
            confirmText: "Confirmar compra",
            confirmCommand: CrearConfirmacionVigente(async token =>
            {
                if (registrada || IsBusy || MostrarRecibo || TokenVida.IsCancellationRequested || Cuenta?.Id != cuenta.Id || !_sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.AhorrosOperar)) return;
                await EjecutarAsync(cuenta, cantidad, medio, referencia, banco, turnoRevisado, () => registrada = true, token);
            }),
            isDanger: false,
            details:
            [
                ("Cuenta:", numero),
                ("Certificados:", cantidad.ToString(CultureInfo.InvariantCulture)),
                ("Total:", $"$ {total:N2}"),
                ("Medio de pago:", medio.Nombre),
                ("Turno de caja:", TurnoActivo != null ? "Abierto" : "No aplica"),
            ]);
        await Task.CompletedTask;
    }

    [RelayCommand]
    private void IrATurno() => _navigationStore.IrATurno();

    /// <summary>Atajo de digitación: pone una cantidad redonda sugerida.</summary>
    [RelayCommand]
    private void PonerCantidad(string? cantidad)
    {
        if (int.TryParse(cantidad, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var valor) && valor > 0)
        {
            Certificados = valor;
        }
    }

    [RelayCommand]
    private void NuevaOperacion()
    {
        if (IsBusy) return;
        if (!DatosReciboDisponibles) { _navigationStore.IrAAportes(Cuenta?.ClienteId); return; }
        MostrarRecibo = false;
        DatosReciboDisponibles = false;
        UltimoMovimiento = null;
        IdUltimoMovimiento = Guid.Empty;
        Certificados = 1;
    }

    [RelayCommand]
    private void Volver()
    {
        if (Cuenta is null)
        {
            _navigationStore.IrAAportes();
            return;
        }

        _navigationStore.IrAAportes(Cuenta.ClienteId);
    }

    private async Task CargarAsync(AporteCuentaParams parametros, CancellationToken ct)
    {
        _revisionCarga++;
        await EjecutarOperacionAsync(async () =>
        {
            MostrarRecibo = false; DatosReciboDisponibles = false; UltimoMovimiento = null;
            Cuenta = null; ErrorConsulta = null; MediosPago.Clear(); MedioPagoId = Guid.Empty;
            var r = await EnviarAsync(new ListarCuentasAporte(parametros.SocioId), ct);
            ct.ThrowIfCancellationRequested();
            if (!r.EsExitoso)
            {
                ErrorConsulta = "No se pudo consultar la cuenta de aportes."; _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            Cuenta = r.Valor.FirstOrDefault(c => c.NumeroCuenta.Equals(parametros.NumeroCuenta, StringComparison.OrdinalIgnoreCase));
            if (Cuenta is null)
            {
                ErrorConsulta = "La cuenta solicitada no está disponible. No se seleccionó otra cuenta."; _navigationStore.MostrarError(ErrorConsulta);
                return;
            }

            await CargarMediosPagoAsync(token => EnviarAsync(new ListarMediosPago(SoloActivos: true), token), ct);
            if (MediosPago.Count == 0) ErrorConsulta = "No hay medios de pago disponibles. Actualice la cuenta antes de operar.";

            await CargarTurnoAsync(token => EnviarAsync(new SICAFIN.Application.Caja.Consultas.ObtenerTurnoDelOperador(), token), ct);
            OnPropertyChanged(nameof(NecesitaTurno));
        }, ex => { ErrorConsulta = "No se pudo completar la consulta. Actualice la cuenta antes de operar."; _navigationStore.MostrarErrorInesperado(ex); });
    }

    private async Task EjecutarAsync(CuentaAporteDto cuenta, int cantidad, MedioPagoDto medio,
        string? referencia, string? banco, Guid? turnoRevisado, Action alRegistrar, CancellationToken ct)
    {
        _navigationStore.CloseModal();
        await EjecutarOperacionAsync(async () =>
        {
            var usuario = _sesion.UsuarioId;
            if (medio.EsEfectivo)
            {
                await CargarTurnoAsync(token => EnviarAsync(new SICAFIN.Application.Caja.Consultas.ObtenerTurnoDelOperador(), token), ct);
                if (TurnoActivo is not { Estado: "Abierto" } || TurnoActivo.Id != turnoRevisado)
                { _navigationStore.MostrarError("El turno cambió o ya no está abierto. Revise nuevamente la compra."); return; }
            }
            var r = await EnviarAsync(new ComprarCertificados(cuenta.Id, cantidad, medio.Id, usuario,
                medio.EsEfectivo ? turnoRevisado : null, referencia, banco), ct);
            if (!r.EsExitoso) { _navigationStore.MostrarErrores(r.Errores); return; }
            alRegistrar(); MostrarRecibo = true; DatosReciboDisponibles = false; UltimoMovimiento = null;
            OnPropertyChanged(nameof(CodigoRecibo));
            // El contrato devuelve la cuenta, no un identificador de movimiento.
            try
            {
                var det = await EnviarAsync(new ListarCuentasAporte(cuenta.ClienteId), ct);
                if (det.EsExitoso)
                {
                    var actual = det.Valor.SingleOrDefault(c => c.Id == cuenta.Id);
                    var anteriores = cuenta.Movimientos.ToList();
                    var nuevos = actual?.Movimientos.Where(m => !anteriores.Remove(m)).Where(m => m.Tipo == "Compra" && m.Certificados == cantidad
                        && m.UsuarioId == usuario && m.Referencia == referencia && m.Banco == banco).ToArray();
                    if (actual is not null && nuevos is { Length: 1 }) { Cuenta = actual; UltimoMovimiento = nuevos[0]; DatosReciboDisponibles = true; return; }
                }
            }
            catch (OperationCanceledException) { return; }
            catch (Exception ex) when (!ct.IsCancellationRequested) { _navigationStore.RegistrarErrorInesperado(ex, "Consulta del comprobante de aportes"); }
            _navigationStore.MostrarAdvertencia("La compra se registró, pero no se pudo consultar el comprobante actualizado. Consulte la cuenta antes de volver a comprar.");
        }, _navigationStore.MostrarErrorInesperado);
    }
    protected override void OnPropertyChanged(System.ComponentModel.PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName is nameof(IsBusy) or nameof(Cuenta)) ConfirmarCommand.NotifyCanExecuteChanged();
    }
}
