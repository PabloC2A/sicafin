using System;
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Ahorros.Consultas;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Desktop.ViewModels.Captaciones.Ahorros;

public sealed partial class AhorroMantenimientoViewModel
{
    [ObservableProperty] private string? _errorConsulta;
    public bool HayErrorConsulta => !string.IsNullOrWhiteSpace(ErrorConsulta);
    public bool PuedeOperarCuenta => Cuenta?.EstaActiva == true && !IsBusy && !HayErrorConsulta
        && _sesion.Tiene(Permisos.AhorrosOperar);
    public bool PuedeGestionarActividad => Cuenta?.EstaActiva == true && Cuenta.FechaVencimiento is null
        && !IsBusy && !HayErrorConsulta && _sesion.Tiene(Permisos.ContabilidadRegistrar);
    public bool PuedeMarcarInactiva => PuedeGestionarActividad && Cuenta?.Actividad == "Normal";
    public bool PuedeMarcarDormida => PuedeGestionarActividad && Cuenta?.Actividad == "Inactiva";
    public bool PuedeDeclararAbandono => PuedeGestionarActividad && Cuenta?.Actividad == "Dormida"
        && Cuenta.FondosRetenidos == 0 && Cuenta.Saldo >= 0 && !Cuenta.BloqueoDeCreditos && !Cuenta.BloqueoDeDebitos;
    public bool PuedeCapitalizar => Cuenta?.EstaActiva == true && !IsBusy && !HayErrorConsulta
        && _sesion.Tiene(Permisos.ContabilidadRegistrar);
    public bool PuedeEjecutarInteres => !IsBusy && _sesion.Tiene(Permisos.ContabilidadRegistrar);

    partial void OnErrorConsultaChanged(string? value) => OnPropertyChanged(nameof(HayErrorConsulta));

    [RelayCommand(CanExecute = nameof(PuedeMarcarInactiva))]
    private void MarcarInactiva()
    {
        if (!PuedeMarcarInactiva || Cuenta is null) return;
        ConfirmarActividad(new MarcarCuentaAhorroInactiva(Cuenta.Id, _sesion.UsuarioId), "Marcar cuenta inactiva",
            "La cuenta pasará de actividad normal a inactiva. Un movimiento admitido puede restablecer su actividad.");
    }

    [RelayCommand(CanExecute = nameof(PuedeMarcarDormida))]
    private void MarcarDormida()
    {
        if (!PuedeMarcarDormida || Cuenta is null) return;
        ConfirmarActividad(new MarcarCuentaAhorroDormida(Cuenta.Id, _sesion.UsuarioId), "Marcar cuenta dormida",
            "La cuenta pasará de inactiva a dormida. Esto no entrega fondos ni cierra la libreta.");
    }

    [RelayCommand(CanExecute = nameof(PuedeDeclararAbandono))]
    private void DeclararAbandono()
    {
        if (!PuedeDeclararAbandono || Cuenta is null) return;
        ConfirmarActividad(new DeclararAbandonoCuentaAhorro(Cuenta.Id, _sesion.UsuarioId), "Declarar abandono de la cuenta",
            "Se abonará el interés causado hasta la fecha operativa, con la retención tributaria que corresponda. " +
            "El saldo completo pasará al pasivo por cuentas inactivas, se cerrará la libreta y se darán de baja sus cargos vigentes. No se entregará efectivo al socio.", true);
    }

    private void ConfirmarActividad(IRequest<Resultado<Guid>> comando, string titulo, string mensaje, bool peligro = false)
    {
        var cuenta = Cuenta!;
        _navigationStore.ShowConfirmation(titulo, mensaje, titulo,
            CrearAccionMantenimiento(comando, cuenta.Id, Permisos.ContabilidadRegistrar, _ => "Actividad de la libreta actualizada."),
            isDanger: peligro,
            details: [("Libreta:", cuenta.NumeroCuenta), ("Actividad actual:", cuenta.Actividad), ("Saldo actual:", $"$ {cuenta.Saldo:N2}")]);
    }

    private IAsyncRelayCommand CrearAccionMantenimiento<T>(IRequest<Resultado<T>> comando, Guid? cuentaId,
        string permiso, Func<T, string> mensaje, Action? alCompletar = null, Guid? turnoRevisado = null)
    {
        bool registrada = false;
        return CrearConfirmacionVigente(async ct =>
        {
            if (registrada || IsBusy || TokenVida.IsCancellationRequested || !_sesion.Tiene(permiso) ||
                (cuentaId.HasValue && (Cuenta?.Id != cuentaId || HayErrorConsulta))) return;
            var numero = Cuenta?.NumeroCuenta;
            await EjecutarOperacionAsync(async () =>
            {
                if (turnoRevisado.HasValue)
                {
                    await CargarTurnoAsync(token => EnviarAsync(new SICAFIN.Application.Caja.Consultas.ObtenerTurnoDelOperador(), token), ct);
                    if (TurnoActivo is not { EstaAbierto: true } || TurnoActivo.Id != turnoRevisado)
                    {
                        _navigationStore.MostrarError("El turno cambió o ya no está abierto. Actualice y revise nuevamente la entrega."); return;
                    }
                }
                var r = await EnviarAsync(comando, ct);
                if (!r.EsExitoso) { _navigationStore.MostrarErrores(r.Errores); return; }
                registrada = true;
                _navigationStore.CloseModal(); _navigationStore.MostrarExito(mensaje(r.Valor)); alCompletar?.Invoke();
                if (cuentaId.HasValue && numero is not null)
                    await ConsultarCuentaAsync(numero, ct);
            }, ex => { if (registrada) ErrorConsulta = "La operación se registró. No se pudo actualizar la cuenta; consúltela antes de operar de nuevo."; _navigationStore.MostrarErrorInesperado(ex); });
        });
    }

    private async Task ConsultarCuentaAsync(string numero, CancellationToken ct)
    {
        ErrorConsulta = null;
        var r = await EnviarAsync(new ObtenerCuentaAhorro(numero), ct);
        ct.ThrowIfCancellationRequested();
        if (!r.EsExitoso)
        {
            ErrorConsulta = "No se pudo actualizar la cuenta. La información previa se conserva; consulte nuevamente antes de operar.";
            _navigationStore.MostrarErrores(r.Errores); return;
        }
        Cuenta = r.Valor;
    }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName is nameof(Cuenta) or nameof(IsBusy) or nameof(HayErrorConsulta))
        {
            OnPropertyChanged(nameof(PuedeOperarCuenta)); OnPropertyChanged(nameof(PuedeGestionarActividad));
            OnPropertyChanged(nameof(PuedeMarcarInactiva)); OnPropertyChanged(nameof(PuedeMarcarDormida));
            OnPropertyChanged(nameof(PuedeDeclararAbandono)); OnPropertyChanged(nameof(PuedeCambiarRetencion));
            OnPropertyChanged(nameof(PuedeCapitalizar)); OnPropertyChanged(nameof(PuedeEjecutarInteres));
            MarcarInactivaCommand.NotifyCanExecuteChanged(); MarcarDormidaCommand.NotifyCanExecuteChanged();
            DeclararAbandonoCommand.NotifyCanExecuteChanged(); CambiarRetencionCommand.NotifyCanExecuteChanged();
            CapitalizarCommand.NotifyCanExecuteChanged(); CapitalizarAlCorteCommand.NotifyCanExecuteChanged();
            AplicarCargoCommand.NotifyCanExecuteChanged(); CerrarCommand.NotifyCanExecuteChanged(); InteresMensualCommand.NotifyCanExecuteChanged();
        }
    }
}
