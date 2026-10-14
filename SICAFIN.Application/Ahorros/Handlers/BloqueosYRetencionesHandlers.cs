using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Common;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Common;

namespace SICAFIN.Application.Ahorros.Handlers;

internal sealed class BloquearCuentaAhorroHandler(ICuentaAhorroRepositorio cuentas, IUnitOfWork unitOfWork)
    : IManejadorComando<BloquearCuentaAhorro, Guid>
{
    public Task<Resultado<Guid>> Handle(BloquearCuentaAhorro comando, CancellationToken ct)
    {
        var usuario = comando.UsuarioId.Trim();
        var alcance = Enum.Parse<AlcanceDeBloqueo>(comando.Alcance, ignoreCase: true);
        return TransicionDeCuentaAhorro.AplicarAsync(
            cuentas, unitOfWork, comando.CuentaId, usuario, c => c.Bloquear(alcance, comando.Motivo, usuario), ct);
    }
}

internal sealed class DesbloquearCuentaAhorroHandler(ICuentaAhorroRepositorio cuentas, IUnitOfWork unitOfWork)
    : IManejadorComando<DesbloquearCuentaAhorro, Guid>
{
    public Task<Resultado<Guid>> Handle(DesbloquearCuentaAhorro comando, CancellationToken ct)
    {
        var usuario = comando.UsuarioId.Trim();
        var alcance = Enum.Parse<AlcanceDeBloqueo>(comando.Alcance, ignoreCase: true);
        return TransicionDeCuentaAhorro.AplicarAsync(
            cuentas, unitOfWork, comando.CuentaId, usuario, c => c.Desbloquear(alcance, usuario), ct);
    }
}

internal sealed class RetenerFondosCuentaAhorroHandler(
    ICuentaAhorroRepositorio cuentas, IUnitOfWork unitOfWork, IFechaOperativa fecha)
    : IManejadorComando<RetenerFondosCuentaAhorro, Guid>
{
    public async Task<Resultado<Guid>> Handle(RetenerFondosCuentaAhorro comando, CancellationToken ct)
    {
        var cuenta = await cuentas.ObtenerPorIdAsync(comando.CuentaId, ct);
        if (cuenta is null)
            return DomainError.NotFound("Cuenta de ahorro", comando.CuentaId);

        var usuario = comando.UsuarioId.Trim();
        try
        {
            var retencion = cuenta.RetenerFondos(
                comando.Monto, comando.Motivo, comando.ConGravamen, fecha.Hoy, usuario);
            cuenta.EstablecerModificadoPor(usuario);
            cuentas.Actualizar(cuenta);
            await unitOfWork.GuardarCambiosAsync(ct);
            return retencion.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}

internal sealed class LiberarFondosCuentaAhorroHandler(
    ICuentaAhorroRepositorio cuentas, IUnitOfWork unitOfWork, IFechaOperativa fecha)
    : IManejadorComando<LiberarFondosCuentaAhorro, Guid>
{
    public async Task<Resultado<Guid>> Handle(LiberarFondosCuentaAhorro comando, CancellationToken ct)
    {
        var cuenta = await cuentas.ObtenerPorIdAsync(comando.CuentaId, ct);
        if (cuenta is null)
            return DomainError.NotFound("Cuenta de ahorro", comando.CuentaId);

        var usuario = comando.UsuarioId.Trim();
        try
        {
            var retencion = cuenta.LiberarFondos(comando.RetencionId, fecha.Hoy, usuario);
            cuenta.EstablecerModificadoPor(usuario);
            cuentas.Actualizar(cuenta);
            await unitOfWork.GuardarCambiosAsync(ct);
            return retencion.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
