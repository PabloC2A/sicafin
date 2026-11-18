using System;
using System.Collections.ObjectModel;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Aportes.Comandos;
using SICAFIN.Application.Aportes.Consultas;
using SICAFIN.Application.Aportes.Dtos;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Common;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Desktop.ViewModels.Captaciones.Aportes;

public sealed partial class AporteMantenimientoViewModel : TurnoCajaBase
{
    private long _revisionCarga;
    private Func<bool> CapturarContexto(bool incluirSeleccion = true)
    {
        var vida = TokenVida;
        var version = _sesion.Version;
        var revision = _revisionCarga;
        var cuenta = Cuenta?.Id;
        var aporte = CuentaExcedenteSeleccionada?.CuentaId;
        var ahorro = CuentaAhorroDividendoSeleccionada?.Id;
        return () => !vida.IsCancellationRequested && version == _sesion.Version && revision == _revisionCarga && (!incluirSeleccion || cuenta == Cuenta?.Id) && (!incluirSeleccion || (aporte == CuentaExcedenteSeleccionada?.CuentaId && ahorro == CuentaAhorroDividendoSeleccionada?.Id));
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
    private AporteCuentaParams? _parametros;
    private bool _actualizandoExcedentes;
    public SICAFIN.Desktop.Presentation.Pagination.PaginadorLista<FilaExcedenteDto> Paginador { get; } = new(8);
    [ObservableProperty] private CuentaAporteDto? _cuenta;
    [ObservableProperty] private Guid _medioPagoLiquidacionId;
    [ObservableProperty] private int _ejercicio;
    [ObservableProperty] private decimal? _montoTotalExcedentes;
    [ObservableProperty] private FilaExcedenteDto? _cuentaExcedenteSeleccionada;
    [ObservableProperty] private Guid _medioPagoDividendoId;
    [ObservableProperty] private string? _errorCuenta;
    [ObservableProperty] private string? _errorExcedentes;
    [ObservableProperty] private string? _errorMedios;
    public bool HayErrorCuenta => !string.IsNullOrWhiteSpace(ErrorCuenta);
    public bool HayErrorExcedentes => !string.IsNullOrWhiteSpace(ErrorExcedentes);
    public bool HayErrorMedios => !string.IsNullOrWhiteSpace(ErrorMedios);
    public bool MostrarSinExcedentes => !IsBusy && !HayErrorExcedentes && CuentasConExcedente.Count == 0;
    public bool PuedeGestionarExcedentes => _sesion.Tiene(Permisos.ContabilidadRegistrar) && !IsBusy;
    public ObservableCollection<MedioPagoDto> MediosPago { get; } = [];
    public ObservableCollection<FilaExcedenteDto> CuentasConExcedente { get; } = [];
    public string AvisoExcedentes => HayErrorExcedentes ? "No se pudieron consultar las ganancias pendientes."
        : CuentasConExcedente.Count == 0 ? "No hay ganancias por cobrar." : $"{CuentasConExcedente.Count} con ganancias disponibles.";

    public AporteMantenimientoViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore, IFechaOperativa fecha)
    {
        BusyMessage = "Cargando mantenimiento de aportes..."; Ejercicio = fecha.Hoy.Year - 1;
        _mediador = mediador; _sesion = sesion; _navigationStore = navigationStore;
        CuentasConExcedente.CollectionChanged += (_, _) =>
        {
            if (!_actualizandoExcedentes) Paginador.EstablecerFuente(CuentasConExcedente);
            OnPropertyChanged(nameof(AvisoExcedentes)); OnPropertyChanged(nameof(MostrarSinExcedentes));
        };
    }
    partial void OnMedioPagoLiquidacionIdChanged(Guid value) { RevalidarSiTieneError(nameof(MedioPagoLiquidacionId), ValidarMedioLiquidacion); LiquidarCommand.NotifyCanExecuteChanged(); }
    partial void OnMedioPagoDividendoIdChanged(Guid value) { RevalidarSiTieneError(nameof(MedioPagoDividendoId), ValidarMedioDividendo); PagarDividendoCommand.NotifyCanExecuteChanged(); }
    partial void OnMontoTotalExcedentesChanged(decimal? value) { RevalidarSiTieneError(nameof(MontoTotalExcedentes), ValidarMontoExcedentes); DistribuirExcedentesCommand.NotifyCanExecuteChanged(); }
    private bool PuedeLiquidar() => !IsBusy && !HayErrorCuenta && !HayErrorMedios && Cuenta?.EstaActiva == true && _sesion.Tiene(Permisos.AhorrosOperar) && ObtenerError(nameof(MedioPagoLiquidacionId)) is null;
    private bool PuedeDistribuir() => PuedeGestionarExcedentes && ObtenerError(nameof(MontoTotalExcedentes)) is null;
    private bool PuedePagarDividendo() => PuedeGestionarExcedentes && !HayErrorExcedentes && !HayErrorMedios && ObtenerError(nameof(MedioPagoDividendoId)) is null;
    private bool ValidarMedioLiquidacion() => ValidarSeleccion(MediosPago.Select(m => m.Id), MedioPagoLiquidacionId, nameof(MedioPagoLiquidacionId), "Elija cómo devolver el dinero.");
    private bool ValidarMedioDividendo() => ValidarSeleccion(MediosPago.Select(m => m.Id), MedioPagoDividendoId, nameof(MedioPagoDividendoId), "Elija cómo se paga en ventanilla.");
    private bool ValidarMontoExcedentes() => ValidarMontoPositivo(MontoTotalExcedentes, nameof(MontoTotalExcedentes), "monto total a distribuir");
    public void Inicializar(AporteCuentaParams? parametros) { _parametros = parametros; IniciarCarga(ct => ActualizarCoreAsync(true, ct), _navigationStore.MostrarErrorInesperado); }
    [RelayCommand] private void Volver() => _navigationStore.IrAAportes(Cuenta?.ClienteId);
    [RelayCommand] private Task ActualizarAsync(CancellationToken ct) => ActualizarCoreAsync(false, ct);
    private async Task ActualizarCoreAsync(bool inicial, CancellationToken ct)
    {
        if (IsBusy && !inicial) return;
        _revisionCarga++;
        await EjecutarOperacionAsync(async () =>
        {
            ErrorMedios = null; MediosPago.Clear(); MedioPagoDividendoId = Guid.Empty; MedioPagoLiquidacionId = Guid.Empty;
            try
            {
                var medios = await EnviarAsync(new ListarMediosPago(SoloActivos: true), ct); ct.ThrowIfCancellationRequested();
                if (!medios.EsExitoso) { ErrorMedios = "No se pudieron cargar los medios de pago. Actualice antes de pagar en ventanilla o liquidar."; _navigationStore.MostrarErrores(medios.Errores); }
                else { foreach (var medio in medios.Valor) MediosPago.Add(medio); MedioPagoDividendoId = MedioPagoLiquidacionId = MediosPago.FirstOrDefault(m => m.EsEfectivo)?.Id ?? MediosPago.FirstOrDefault()?.Id ?? Guid.Empty; }
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) when (!ct.IsCancellationRequested) { ErrorMedios = "No se pudieron cargar los medios de pago."; _navigationStore.MostrarErrorInesperado(ex); }
            // Una falla de caja no impide acreditar un dividendo directamente en ahorro.
            try { await CargarTurnoAsync(token => EnviarAsync(new SICAFIN.Application.Caja.Consultas.ObtenerTurnoDelOperador(), token), ct); }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) when (!ct.IsCancellationRequested) { _navigationStore.MostrarErrorInesperado(ex); }
            await RecargarCuentaAsync(ct); await CargarExcedentesAsync(ct);
        }, _navigationStore.MostrarErrorInesperado);
    }
    [RelayCommand(CanExecute = nameof(PuedeLiquidar))]
    private Task LiquidarAsync(CancellationToken ct)
    {
        if (Cuenta is null) { _navigationStore.MostrarError("Elija una cuenta de aportes activa."); return Task.CompletedTask; }
        if (!PuedeLiquidar() || !ValidarMedioLiquidacion()) return Task.CompletedTask;
        var cuenta = Cuenta; var medio = MediosPago.First(m => m.Id == MedioPagoLiquidacionId);
        if (!RevisarEfectivo(medio)) return Task.CompletedTask;
        var turno = medio.EsEfectivo ? TurnoActivo?.Id : null;
        _navigationStore.ShowConfirmation("Liquidación y cierre", $"Se devolverán los aportes de {cuenta.NumeroCuenta} por $ {cuenta.Total:N2} y se cerrará la cuenta. Los dividendos pendientes deben pagarse antes.", "Confirmar liquidación",
            CrearAccion(new CerrarCuentaAporte(cuenta.Id, medio.Id, _sesion.UsuarioId, turno), Permisos.AhorrosOperar,
                _ => "La cuenta de aportaciones ha sido cerrada y liquidada formalmente.", () => Cuenta?.Id == cuenta.Id && !HayErrorCuenta, turno), true,
            [("Cuenta:", cuenta.NumeroCuenta), ("A liquidar:", $"$ {cuenta.Total:N2}"), ("Medio de pago:", medio.Nombre)]);
        return Task.CompletedTask;
    }
    [RelayCommand(CanExecute = nameof(PuedeDistribuir))]
    private Task DistribuirExcedentesAsync(CancellationToken ct)
    {
        if (!PuedeGestionarExcedentes || !ValidarMontoExcedentes()) return Task.CompletedTask;
        if (Ejercicio <= 2000) { _navigationStore.MostrarError("El ejercicio contable debe ser posterior al 2000."); return Task.CompletedTask; }
        var monto = MontoTotalExcedentes!.Value; var ejercicio = Ejercicio;
        _navigationStore.ShowConfirmation("Confirmar reparto de ganancias", $"Se distribuirán $ {monto:N2} por certificados entre las cuentas activas con certificados. El ejercicio {ejercicio} no puede repartirse dos veces.", "Distribuir ganancias",
            CrearAccion(new DistribuirExcedentes(ejercicio, monto, _sesion.UsuarioId), Permisos.ContabilidadRegistrar,
                total => $"Distribución completada: {total} cuenta(s) de aportaciones activas.", alCompletar: () => MontoTotalExcedentes = null), true,
            [("Ejercicio:", ejercicio.ToString(System.Globalization.CultureInfo.InvariantCulture)), ("Monto total:", $"$ {monto:N2}")]);
        return Task.CompletedTask;
    }
    [RelayCommand(CanExecute = nameof(PuedePagarDividendo))]
    private Task PagarDividendoAsync(FilaExcedenteDto? fila, CancellationToken ct)
    {
        var aporte = fila ?? CuentaExcedenteSeleccionada;
        if (aporte is null) { _navigationStore.MostrarError("Elija la cuenta para pagar la ganancia."); return Task.CompletedTask; }
        if (!PuedePagarDividendo() || !CuentasConExcedente.Contains(aporte) || aporte.ExcedentePorPagar <= 0 || !ValidarMedioDividendo()) return Task.CompletedTask;
        var medio = MediosPago.First(m => m.Id == MedioPagoDividendoId);
        if (!RevisarEfectivo(medio)) return Task.CompletedTask;
        var turno = medio.EsEfectivo ? TurnoActivo?.Id : null;
        _navigationStore.ShowConfirmation("Confirmar pago de ganancia", $"Se entregarán $ {aporte.ExcedentePorPagar:N2} al socio por ventanilla, descontándolos de sus dividendos pendientes.", "Pagar ganancia",
            CrearAccion(new PagarDividendo(aporte.CuentaId, medio.Id, _sesion.UsuarioId, turno), Permisos.ContabilidadRegistrar,
                monto => $"Ganancia pagada a la cuenta {aporte.NumeroCuenta}. Monto: $ {monto:N2}", () => !HayErrorExcedentes && CuentasConExcedente.Contains(aporte), turno),
            details: [("Aportes:", aporte.NumeroCuenta), ("Socio:", aporte.Titular), ("Monto:", $"$ {aporte.ExcedentePorPagar:N2}"), ("Medio de entrega:", medio.Nombre)]);
        return Task.CompletedTask;
    }
    private bool RevisarEfectivo(MedioPagoDto medio)
    {
        if (!medio.EsEfectivo || TurnoActivo is { EstaAbierto: true }) return true;
        _navigationStore.MostrarError("La entrega en efectivo exige turno de caja abierto."); return false;
    }
    private IAsyncRelayCommand CrearAccion<T>(IRequest<Resultado<T>> comando, string permiso, Func<T, string> exito,
        Func<bool>? vigente = null, Guid? turnoRevisado = null, Action? alCompletar = null,
        Func<CancellationToken, Task>? actualizarDestino = null)
    {
        bool registrada = false;
        return CrearConfirmacionVigente(async ct =>
        {
            if (registrada || IsBusy || TokenVida.IsCancellationRequested || !_sesion.Tiene(permiso) || vigente?.Invoke() == false) return;
            await EjecutarOperacionAsync(async () =>
            {
                var (dividendoValido, aporteRevisado) = await VerificarDividendoVigenteAsync(comando, ct);
                if (!dividendoValido) return;
                if (!await VerificarTurnoVigenteAsync(turnoRevisado, ct)) return;

                var r = await EnviarAsync(comando, ct);
                if (!r.EsExitoso) { _navigationStore.MostrarErrores(r.Errores); return; }
                registrada = true;
                _navigationStore.CloseModal();
                _navigationStore.MostrarExito(exito(r.Valor));
                AplicarPostOperacion(aporteRevisado, alCompletar);
                if (actualizarDestino is not null) await actualizarDestino(ct);
                await RecargarCuentaAsync(ct);
                await CargarExcedentesAsync(ct);
            }, _navigationStore.MostrarErrorInesperado);
        });
    }

    private async Task<(bool Valido, FilaExcedenteDto? AporteRevisado)> VerificarDividendoVigenteAsync(object comando, CancellationToken ct)
    {
        var origenDividendo = comando switch
        {
            PagarDividendo pago => (Guid?)pago.CuentaId,
            PagarDividendoACuentaAhorro pago => pago.CuentaAporteId,
            _ => null,
        };
        if (origenDividendo is not { } origenId) return (true, null);

        var revisado = CuentasConExcedente.FirstOrDefault(f => f.CuentaId == origenId);
        var actuales = await EnviarAsync(new ListarCuentasConExcedente(), ct);
        var actual = actuales.EsExitoso ? actuales.Valor.FirstOrDefault(f => f.CuentaId == origenId) : null;
        if (revisado is null || actual is null || actual.ExcedentePorPagar != revisado.ExcedentePorPagar)
        {
            ErrorExcedentes = "El dividendo cambió o no pudo comprobarse. Actualice y revise nuevamente el pago.";
            return (false, null);
        }

        return (true, revisado);
    }

    private async Task<bool> VerificarTurnoVigenteAsync(Guid? turnoRevisado, CancellationToken ct)
    {
        if (!turnoRevisado.HasValue) return true;
        await CargarTurnoAsync(token => EnviarAsync(new SICAFIN.Application.Caja.Consultas.ObtenerTurnoDelOperador(), token), ct);
        if (TurnoActivo is not { EstaAbierto: true } || TurnoActivo.Id != turnoRevisado)
        {
            _navigationStore.MostrarError("El turno cambió o ya no está abierto. Actualice y revise nuevamente la operación.");
            return false;
        }
        return true;
    }

    private void AplicarPostOperacion(FilaExcedenteDto? aporteRevisado, Action? alCompletar)
    {
        if (aporteRevisado is not null)
        {
            _parametros = new(aporteRevisado.NumeroCuenta, aporteRevisado.ClienteId);
            if (Cuenta?.Id != aporteRevisado.CuentaId) Cuenta = null;
        }
        alCompletar?.Invoke();
        CuentaExcedenteSeleccionada = null;
    }
    private async Task RecargarCuentaAsync(CancellationToken ct)
    {
        if (_parametros is null) return;
        ErrorCuenta = null;
        try
        {
            var r = await EnviarAsync(new ListarCuentasAporte(_parametros.SocioId), ct); ct.ThrowIfCancellationRequested();
            if (!r.EsExitoso) { ErrorCuenta = "No se pudo actualizar la cuenta de aportes. Consulte nuevamente antes de liquidar."; _navigationStore.MostrarErrores(r.Errores); return; }
            Cuenta = r.Valor.FirstOrDefault(c => c.NumeroCuenta.Equals(_parametros.NumeroCuenta, StringComparison.OrdinalIgnoreCase));
            if (Cuenta is null) ErrorCuenta = "La cuenta solicitada no está disponible. No se seleccionó otra cuenta.";
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) when (!ct.IsCancellationRequested) { ErrorCuenta = "No se pudo actualizar la cuenta de aportes."; _navigationStore.MostrarErrorInesperado(ex); }
    }
    private async Task CargarExcedentesAsync(CancellationToken ct)
    {
        ErrorExcedentes = null;
        try
        {
            var r = await EnviarAsync(new ListarCuentasConExcedente(), ct); ct.ThrowIfCancellationRequested();
            if (!r.EsExitoso) { ErrorExcedentes = "No se pudieron consultar las ganancias. Actualice antes de pagarlas."; _navigationStore.MostrarErrores(r.Errores); return; }
            var titulares = new Dictionary<Guid, string>();
            var filas = new List<FilaExcedenteDto>();
            foreach (var fila in r.Valor)
            {
                if (!titulares.TryGetValue(fila.ClienteId, out var titular))
                {
                    var socio = await EnviarAsync(new ConsultarCliente(fila.ClienteId), ct);
                    titular = socio is { EsExitoso: true } ? socio.Valor.NombreCompleto : fila.Titular;
                    titulares[fila.ClienteId] = titular;
                }
                filas.Add(fila with { Titular = titular });
            }
            CuentaExcedenteSeleccionada = null;
            _actualizandoExcedentes = true;
            try
            {
                CuentasConExcedente.Clear(); foreach (var fila in filas) CuentasConExcedente.Add(fila);
            }
            finally { _actualizandoExcedentes = false; Paginador.EstablecerFuente(CuentasConExcedente); }
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) when (!ct.IsCancellationRequested) { ErrorExcedentes = "No se pudieron consultar las ganancias."; _navigationStore.MostrarErrorInesperado(ex); }
        finally { OnPropertyChanged(nameof(AvisoExcedentes)); OnPropertyChanged(nameof(MostrarSinExcedentes)); }
    }
    protected override void AlDesactivar()
    {
        _consultaAhorro++;
        CargandoCuentasAhorro = false;
        CuentaExcedenteSeleccionada = null;
        UltimoAhorroAcreditado = null;
    }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName is nameof(IsBusy) or nameof(Cuenta) or nameof(ErrorCuenta) or nameof(ErrorMedios) or nameof(ErrorExcedentes))
        {
            OnPropertyChanged(nameof(HayErrorCuenta)); OnPropertyChanged(nameof(HayErrorMedios)); OnPropertyChanged(nameof(HayErrorExcedentes));
            OnPropertyChanged(nameof(PuedeGestionarExcedentes)); OnPropertyChanged(nameof(AvisoExcedentes)); OnPropertyChanged(nameof(MostrarSinExcedentes));
            LiquidarCommand.NotifyCanExecuteChanged(); DistribuirExcedentesCommand.NotifyCanExecuteChanged(); PagarDividendoCommand.NotifyCanExecuteChanged(); PagarDividendoEnAhorroCommand.NotifyCanExecuteChanged();
        }
    }
}
