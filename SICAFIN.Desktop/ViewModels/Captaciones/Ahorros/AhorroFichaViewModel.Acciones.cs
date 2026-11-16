using System;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Domain.Common;

namespace SICAFIN.Desktop.ViewModels.Captaciones.Ahorros;

public sealed partial class AhorroFichaViewModel
{
    // Cada confirmación conserva su entidad y se consume al persistir, antes de recargar.
    private IAsyncRelayCommand CrearAccionFicha(IRequest<Resultado<Guid>> comando, Guid cuentaId,
        string permiso, string mensajeExito, Action? alCompletar = null)
    {
        bool registrada = false;
        return CrearConfirmacionVigente(async ct =>
        {
            if (registrada || IsBusy || TokenVida.IsCancellationRequested || HayErrorConsulta || Cuenta?.Id != cuentaId || !_sesion.Tiene(permiso)) return;
            await EjecutarOperacionAsync(async () =>
            {
                var resultado = await EnviarAsync(comando, ct);
                if (!resultado.EsExitoso) { _navigationStore.MostrarErrores(resultado.Errores); return; }
                registrada = true;
                _navigationStore.CloseModal();
                _navigationStore.MostrarExito(mensajeExito);
                alCompletar?.Invoke();
                // Consultar la cuenta confirmada, sin leer una búsqueda que pudo editarse.
                BusquedaNumeroCuenta = Cuenta!.NumeroCuenta;
                await BuscarAsync(ct);
            }, _navigationStore.MostrarErrorInesperado, mensaje: "Actualizando la libreta...");
        });
    }
}
