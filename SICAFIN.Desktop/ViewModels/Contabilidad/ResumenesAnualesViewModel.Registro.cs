using System;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Desktop.Presentation.Messages;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Desktop.ViewModels.Contabilidad;

public sealed partial class ResumenesAnualesViewModel
{
    [ObservableProperty] private bool _mostrarRegistro;
    [ObservableProperty] private string _cuentaRegistro = string.Empty;
    [ObservableProperty] private string _oficinaRegistro = string.Empty;
    [ObservableProperty] private string _monedaRegistro = "USD";
    [ObservableProperty] private decimal _debeRegistro;
    [ObservableProperty] private decimal _haberRegistro;
    [ObservableProperty] private string? _errorRegistro;
    public bool PuedeRegistrar => _sesion.Tiene(Permisos.ContabilidadRegistrar);

    [RelayCommand]
    private void NuevoRegistro()
    {
        if (!PuedeRegistrar || Ocupado) return;
        ErrorRegistro = null; MostrarRegistro = true;
    }
    [RelayCommand]
    private void CancelarRegistro() { if (!Ocupado) { MostrarRegistro = false; ErrorRegistro = null; } }

    [RelayCommand]
    private async Task GuardarRegistroAsync(CancellationToken ct)
    {
        if (!PuedeRegistrar || Ocupado || !MostrarRegistro) return;
        ErrorRegistro = null;
        if (Anio is < 2000 or > 2100 || string.IsNullOrWhiteSpace(CuentaRegistro)
            || string.IsNullOrWhiteSpace(OficinaRegistro) || string.IsNullOrWhiteSpace(MonedaRegistro)
            || DebeRegistro < 0 || HaberRegistro < 0)
        { ErrorRegistro = "Complete año, cuenta, oficina y moneda; los importes deben ser mayores o iguales a cero."; return; }
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, TokenVida);
        var sesion = new SesionDeOperacion(_sesion, linked.Token);
        var saved = false;
        await EjecutarOperacionAsync(async () =>
        {
            var result = await _mediador.Send(new RegistrarResumenAnual(Anio, CuentaRegistro.Trim(),
                OficinaRegistro.Trim(), MonedaRegistro.Trim().ToUpperInvariant(), DebeRegistro, HaberRegistro, sesion.UsuarioId), linked.Token);
            if (!sesion.SigueVigente(Permisos.ContabilidadRegistrar)) return;
            if (!result.EsExitoso) { ErrorRegistro = MensajesError.Unir(result.Errores); return; }
            saved = true; MostrarRegistro = false; CuentaRegistro = string.Empty; DebeRegistro = 0; HaberRegistro = 0;
            Busqueda = string.Empty;
            _navigation.MostrarExito("Resumen anual registrado. No se generaron cierres ni asientos.");
        }, ex =>
        {
            if (!sesion.SigueVigente(Permisos.ContabilidadRegistrar)) return;
            ErrorRegistro = "No se pudo guardar el resumen anual.";
            _navigation.MostrarErrorInesperado(ex);
        }, mensaje: "Registrando resumen anual...");
        if (saved) await ConsultarAsync(linked.Token);
    }
}
