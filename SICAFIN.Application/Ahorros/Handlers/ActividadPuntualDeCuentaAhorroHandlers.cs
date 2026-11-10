using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Common;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Ahorros.Handlers;

internal sealed class MarcarCuentaAhorroInactivaHandler(ICuentaAhorroRepositorio cuentas, IUnitOfWork unitOfWork)
    : IManejadorComando<MarcarCuentaAhorroInactiva, Guid>
{
    public Task<Resultado<Guid>> Handle(MarcarCuentaAhorroInactiva comando, CancellationToken ct)
    {
        var usuario = comando.UsuarioId.Trim();
        return TransicionDeCuentaAhorro.AplicarAsync(
            cuentas, unitOfWork, comando.CuentaId, usuario, c => c.MarcarInactiva(), ct);
    }
}

internal sealed class MarcarCuentaAhorroDormidaHandler(ICuentaAhorroRepositorio cuentas, IUnitOfWork unitOfWork)
    : IManejadorComando<MarcarCuentaAhorroDormida, Guid>
{
    public Task<Resultado<Guid>> Handle(MarcarCuentaAhorroDormida comando, CancellationToken ct)
    {
        var usuario = comando.UsuarioId.Trim();
        return TransicionDeCuentaAhorro.AplicarAsync(
            cuentas, unitOfWork, comando.CuentaId, usuario, c => c.MarcarDormida(), ct);
    }
}

internal sealed class DeclararAbandonoCuentaAhorroHandler(
    ICuentaAhorroRepositorio cuentas,
    ICargoCuentaAhorroRepositorio cargosCuenta,
    IGrupoImpuestoRepositorio impuestos,
    IAsientoRepositorio asientos,
    ICuentaContableRepositorio plan,
    IPeriodoRepositorio periodos,
    IMapeoRolProductoRepositorio roles,
    ICierreContableRepositorio cierres,
    IUnitOfWork unitOfWork,
    IFechaOperativa fecha)
    : IManejadorComando<DeclararAbandonoCuentaAhorro, Guid>
{
    public async Task<Resultado<Guid>> Handle(DeclararAbandonoCuentaAhorro comando, CancellationToken ct)
    {
        var cuenta = await cuentas.ObtenerPorIdAsync(comando.CuentaId, ct);
        if (cuenta is null)
            return DomainError.NotFound("Cuenta de ahorro", comando.CuentaId);

        // Lo que el lote omite en silencio, aquí se explica: la acción puntual no decide por el operador.
        if (cuenta.EsPlazoFijo)
            return DomainError.BusinessRule("Un depósito a plazo no sigue la inactividad; no puede abandonarse.");
        if (cuenta.TieneBloqueo)
            return DomainError.BusinessRule("La cuenta tiene un bloqueo; no puede abandonarse.");

        var usuario = comando.UsuarioId.Trim();
        try
        {
            var hoy = fecha.Hoy;
            var contexto = new ContabilizadorDeAhorro.Contexto(asientos, plan, periodos, roles, cierres);
            var retencion = new RetencionPorCuenta(impuestos);
            var abandono = await AbandonoDeCuentaAhorro.AbandonarAsync(
                contexto, retencion, cargosCuenta, cuenta, usuario, hoy, ct);
            if (!abandono.EsExitoso)
                return Resultado<Guid>.Fallido(abandono.Errores);

            cuenta.EstablecerModificadoPor(usuario);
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
