using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Application.Contabilidad.Dtos;

namespace SICAFIN.Desktop.ViewModels.Contabilidad;

public sealed partial class PlanCuentasViewModel
{
    [ObservableProperty] private string _edicionNombre = string.Empty;
    [ObservableProperty] private string? _edicionDescripcion;
    [ObservableProperty] private bool _edicionPermiteAsientoManual = true;

    partial void OnCuentaSeleccionadaChanged(CuentaDto? value)
    {
        EdicionNombre = value?.Nombre ?? string.Empty;
        EdicionDescripcion = value?.Descripcion;
        EdicionPermiteAsientoManual = value?.PermiteAsientoManual ?? true;
        GuardarEdicionCuentaCommand.NotifyCanExecuteChanged();
    }

    partial void OnEdicionNombreChanged(string value) => GuardarEdicionCuentaCommand.NotifyCanExecuteChanged();
    private bool PuedeGuardarEdicionCuenta() => CuentaSeleccionada is not null && !string.IsNullOrWhiteSpace(EdicionNombre) && PuedeEditarCuentas;

    [RelayCommand(CanExecute = nameof(PuedeGuardarEdicionCuenta))]
    private async Task GuardarEdicionCuentaAsync(CancellationToken ct)
    {
        if (!PuedeGuardarEdicionCuenta()) return;
        if (CuentaSeleccionada is null) return;
        var codigo = CuentaSeleccionada.Codigo;
        await EjecutarOperacionAsync(async () =>
        {
            var resultado = await EnviarAsync(new ActualizarCuentaContable(
                codigo, UsuarioActual(), EdicionNombre.Trim(),
                EdicionDescripcion?.Trim(), EdicionPermiteAsientoManual), ct);
            if (!resultado.EsExitoso) { _navigationStore.MostrarErrores(resultado.Errores); return; }
            _navigationStore.MostrarExito($"Cuenta {codigo} actualizada.");
            await CargarCuentasAsync(ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Actualizando cuenta contable...");
    }

    [RelayCommand(CanExecute = nameof(PuedeEditarCuentas))]
    private async Task ReactivarCuentaAsync(string codigo, CancellationToken ct)
    {
        if (!PuedeEditarCuentas) return;
        await EjecutarOperacionAsync(async () =>
        {
            var resultado = await EnviarAsync(new ReactivarCuentaContable(codigo, UsuarioActual()), ct);
            if (!resultado.EsExitoso) { _navigationStore.MostrarErrores(resultado.Errores); return; }
            _navigationStore.MostrarExito($"Cuenta {codigo} reactivada.");
            await CargarCuentasAsync(ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Reactivando cuenta contable...");
    }
}
