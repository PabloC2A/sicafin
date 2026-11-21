using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Application.Ahorros.Consultas;
using SICAFIN.Application.Ahorros.Dtos;
using SICAFIN.Application.Aportes.Comandos;
using SICAFIN.Application.Aportes.Consultas;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Desktop.ViewModels.Captaciones.Aportes;

public sealed partial class AporteMantenimientoViewModel
{
    private long _consultaAhorro;
    public ObservableCollection<CuentaAhorroDto> CuentasAhorroParaDividendo { get; } = [];
    [ObservableProperty] private CuentaAhorroDto? _cuentaAhorroDividendoSeleccionada;
    [ObservableProperty] private bool _cargandoCuentasAhorro;
    [ObservableProperty] private string? _errorCuentasAhorro;
    [ObservableProperty] private CuentaAhorroDto? _ultimoAhorroAcreditado;
    public bool HayErrorCuentasAhorro => !string.IsNullOrWhiteSpace(ErrorCuentasAhorro);
    public bool PuedePagarDividendoEnAhorro => _sesion.Tiene(Permisos.ContabilidadRegistrar) && _sesion.Tiene(Permisos.AhorrosConsultar);
    public bool MostrarPermisoLibretasRequerido => _sesion.Tiene(Permisos.ContabilidadRegistrar) && !PuedePagarDividendoEnAhorro;
    public bool MostrarPagoEnAhorro => CuentaExcedenteSeleccionada is not null && PuedePagarDividendoEnAhorro;
    public bool HayCuentasAhorroParaDividendo => CuentasAhorroParaDividendo.Count > 0;
    public bool MostrarSinCuentasAhorroParaDividendo => MostrarPagoEnAhorro && !CargandoCuentasAhorro && !HayErrorCuentasAhorro && !HayCuentasAhorroParaDividendo;
    public bool HayUltimoAhorroAcreditado => UltimoAhorroAcreditado is not null;
    partial void OnUltimoAhorroAcreditadoChanged(CuentaAhorroDto? value) => OnPropertyChanged(nameof(HayUltimoAhorroAcreditado));
    partial void OnCuentaExcedenteSeleccionadaChanged(FilaExcedenteDto? value)
    {
        ++_consultaAhorro; CuentaAhorroDividendoSeleccionada = null; CuentasAhorroParaDividendo.Clear();
        CargandoCuentasAhorro = false; ErrorCuentasAhorro = null; NotificarSelectorAhorro();
    }
    partial void OnCuentaAhorroDividendoSeleccionadaChanged(CuentaAhorroDto? value) => PagarDividendoEnAhorroCommand.NotifyCanExecuteChanged();
    partial void OnCargandoCuentasAhorroChanged(bool value) => NotificarSelectorAhorro();
    partial void OnErrorCuentasAhorroChanged(string? value) { OnPropertyChanged(nameof(HayErrorCuentasAhorro)); NotificarSelectorAhorro(); }
    private void NotificarSelectorAhorro()
    {
        OnPropertyChanged(nameof(MostrarPagoEnAhorro)); OnPropertyChanged(nameof(HayCuentasAhorroParaDividendo)); OnPropertyChanged(nameof(MostrarSinCuentasAhorroParaDividendo));
        PagarDividendoEnAhorroCommand.NotifyCanExecuteChanged();
    }
    [RelayCommand] private void PrepararPagoEnAhorro(FilaExcedenteDto fila)
    {
        if (!PuedeGestionarExcedentes || !PuedePagarDividendoEnAhorro || HayErrorExcedentes || !CuentasConExcedente.Contains(fila) || fila.ExcedentePorPagar <= 0) return;
        CuentaExcedenteSeleccionada = fila;
        IniciarCarga(ct => CargarCuentasAhorroDelSocioAsync(fila, ct), _navigationStore.MostrarErrorInesperado);
    }
    [RelayCommand] private void CancelarPagoEnAhorro() => CuentaExcedenteSeleccionada = null;
    [RelayCommand] private void VerAhorroAcreditado()
    {
        if (UltimoAhorroAcreditado is not null) _navigationStore.IrAAhorros(UltimoAhorroAcreditado.NumeroCuenta);
    }
    private bool PuedeConfirmarPagoEnAhorro() => PuedeGestionarExcedentes && PuedePagarDividendoEnAhorro && !HayErrorExcedentes && !CargandoCuentasAhorro && !HayErrorCuentasAhorro
        && CuentaExcedenteSeleccionada is { ExcedentePorPagar: > 0 } aporte && CuentasConExcedente.Contains(aporte)
        && CuentaAhorroDividendoSeleccionada is { EstaActiva: true, FechaVencimiento: null, BloqueoDeCreditos: false } ahorro
        && ahorro.ClienteId == aporte.ClienteId && CuentasAhorroParaDividendo.Contains(ahorro);
    [RelayCommand(CanExecute = nameof(PuedeConfirmarPagoEnAhorro))]
    private Task PagarDividendoEnAhorroAsync(CancellationToken ct)
    {
        if (!PuedeConfirmarPagoEnAhorro()) return Task.CompletedTask;
        var aporte = CuentaExcedenteSeleccionada!; var ahorro = CuentaAhorroDividendoSeleccionada!;
        _navigationStore.ShowConfirmation("Depositar ganancia en libreta", $"Se acreditará todo el dividendo pendiente, actualmente $ {aporte.ExcedentePorPagar:N2}, en la libreta del mismo socio. No se utiliza caja ni medio de pago.", "Depositar en libreta",
            CrearAccion(new PagarDividendoACuentaAhorro(aporte.CuentaId, ahorro.Id, _sesion.UsuarioId), Permisos.ContabilidadRegistrar,
                monto => $"Se depositaron $ {monto:N2} en la libreta {ahorro.NumeroCuenta}.",
                () => CuentaExcedenteSeleccionada?.CuentaId == aporte.CuentaId && CuentaAhorroDividendoSeleccionada?.Id == ahorro.Id && !CargandoCuentasAhorro && !HayErrorExcedentes && !HayErrorCuentasAhorro,
                actualizarDestino: token => RecargarAhorroAcreditadoAsync(ahorro.NumeroCuenta, token)),
            details: [("Cuenta de aportes:", aporte.NumeroCuenta), ("Socio:", aporte.Titular), ("Libreta de ahorro:", ahorro.NumeroCuenta), ("Dividendo pendiente:", $"$ {aporte.ExcedentePorPagar:N2}")]);
        return Task.CompletedTask;
    }
    private async Task CargarCuentasAhorroDelSocioAsync(FilaExcedenteDto aporte, CancellationToken ct)
    {
        var version = ++_consultaAhorro;
        var contexto = CapturarContexto(false);
        bool Vigente() => contexto() && version == _consultaAhorro && CuentaExcedenteSeleccionada?.CuentaId == aporte.CuentaId;
        CuentasAhorroParaDividendo.Clear(); CuentaAhorroDividendoSeleccionada = null; ErrorCuentasAhorro = null; CargandoCuentasAhorro = true;
        try
        {
            var r = await EnviarAsync(new ListarCuentasAhorro(aporte.ClienteId), ct); ct.ThrowIfCancellationRequested();
            if (!Vigente()) return;
            if (!r.EsExitoso) { ErrorCuentasAhorro = "No se pudieron consultar las libretas. Vuelva a preparar el pago para intentar nuevamente."; _navigationStore.MostrarErrores(r.Errores); return; }
            foreach (var cuenta in r.Valor.Where(c => c.ClienteId == aporte.ClienteId && c.EstaActiva && c.FechaVencimiento is null && !c.BloqueoDeCreditos)) CuentasAhorroParaDividendo.Add(cuenta);
            // El destino siempre se elige explícitamente; no se asigna la primera libreta.
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) when (!ct.IsCancellationRequested) { if (Vigente()) { ErrorCuentasAhorro = "No se pudieron consultar las libretas. Vuelva a preparar el pago."; _navigationStore.MostrarErrorInesperado(ex); } }
        finally
        {
            // La sesión puede haber cambiado sin iniciar otra consulta: retire solo el indicador de esta carga.
            if (version == _consultaAhorro) CargandoCuentasAhorro = false;
        }
    }
    private async Task RecargarAhorroAcreditadoAsync(string numero, CancellationToken ct)
    {
        UltimoAhorroAcreditado = null;
        try
        {
            var r = await EnviarAsync(new ObtenerCuentaAhorro(numero), ct); ct.ThrowIfCancellationRequested();
            if (r.EsExitoso) UltimoAhorroAcreditado = r.Valor;
            else _navigationStore.MostrarAdvertencia("El dividendo se acreditó. No se pudo consultar el saldo actualizado de la libreta; consúltela antes de operar nuevamente.");
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) when (!ct.IsCancellationRequested) { _navigationStore.RegistrarErrorInesperado(ex, "Consulta del ahorro acreditado"); _navigationStore.MostrarAdvertencia("El dividendo se acreditó. Consulte la libreta para comprobar su saldo actualizado."); }
    }
}
