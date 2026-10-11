using SICAFIN.Application.Common;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Common;

namespace SICAFIN.Application.Ahorros.Handlers;

internal sealed class CerrarCuentaAhorroHandler(
    ICuentaAhorroRepositorio cuentas,
    ICargoCuentaAhorroRepositorio cargos,
    IUnitOfWork unitOfWork,
    IFechaOperativa fecha)
    : IManejadorComando<CerrarCuentaAhorro, Guid>
{
    public async Task<Resultado<Guid>> Handle(CerrarCuentaAhorro comando, CancellationToken ct)
    {
        var cuenta = await cuentas.ObtenerPorIdAsync(comando.CuentaId, ct);
        if (cuenta is null)
            return DomainError.NotFound("Cuenta de ahorro", comando.CuentaId);

        // Los cargos vencidos sin cobrar se resuelven antes: una cuenta cerrada ya no entra al cobro de vencidos.
        var (vigentes, rechazo) = await CargosAlCerrar.RevisarAsync(cargos, cuenta, fecha.Hoy, ct);
        if (rechazo is not null)
            return rechazo;

        try
        {
            cuenta.Cerrar(fecha.Hoy, comando.UsuarioId.Trim());
            CargosAlCerrar.DarDeBaja(cargos, vigentes, fecha.Hoy, comando.UsuarioId.Trim());
            cuenta.EstablecerModificadoPor(comando.UsuarioId.Trim());
            cuentas.Actualizar(cuenta);
            await unitOfWork.GuardarCambiosAsync(ct);
            return cuenta.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
