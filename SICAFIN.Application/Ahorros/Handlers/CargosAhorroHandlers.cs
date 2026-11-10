using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Common;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Ahorros.Handlers;

internal sealed class AplicarCargoAhorroHandler(
    ICuentaAhorroRepositorio cuentas,
    IAsientoRepositorio asientos,
    ICuentaContableRepositorio plan,
    IPeriodoRepositorio periodos,
    IMapeoRolProductoRepositorio roles,
    ICierreContableRepositorio cierres,
    IUnitOfWork uow,
    IFechaOperativa fecha)
    : IManejadorComando<AplicarCargoAhorro, Guid>
{
    public async Task<Resultado<Guid>> Handle(AplicarCargoAhorro c, CancellationToken ct)
    {
        var cuenta = await cuentas.ObtenerPorIdAsync(c.CuentaId, ct);
        if (cuenta is null) return DomainError.NotFound("Cuenta de ahorros", c.CuentaId);
        try
        {
            var renglon = cuenta.AplicarCargo(c.Monto, fecha.Hoy, c.UsuarioId, c.Concepto);
            cuenta.EstablecerModificadoPor(c.UsuarioId.Trim());
            cuentas.Actualizar(cuenta);

            var ok = await ContabilizadorDeAhorro.AsentarAsync(
                new(asientos, plan, periodos, roles, cierres), cuenta,
                ContabilizadorDeAhorro.DeMovimiento(renglon), MapeoRolProducto.CanalPorDefecto,
                c.UsuarioId.Trim(), $"Cargo ahorro {cuenta.NumeroCuenta}", ct: ct);
            if (!ok.EsExitoso) return Resultado<Guid>.Fallido(ok.Errores);

            await uow.GuardarCambiosAsync(ct);
            return cuenta.Id;
        }
        catch (DomainException ex) { return DomainError.BusinessRule(ex.Message); }
    }
}

internal sealed class CapitalizarInteresConRetencionHandler(
    ICuentaAhorroRepositorio cuentas,
    IGrupoImpuestoRepositorio impuestos,
    IAsientoRepositorio asientos,
    ICuentaContableRepositorio plan,
    IPeriodoRepositorio periodos,
    IMapeoRolProductoRepositorio roles,
    ICierreContableRepositorio cierres,
    IUnitOfWork uow,
    IFechaOperativa fecha)
    : IManejadorComando<CapitalizarInteresConRetencion, decimal>
{
    public async Task<Resultado<decimal>> Handle(CapitalizarInteresConRetencion c, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(c.UsuarioId)) return DomainError.Invalid("El usuario es obligatorio.");
        var cuenta = await cuentas.ObtenerPorIdAsync(c.CuentaId, ct);
        if (cuenta is null) return DomainError.NotFound("Cuenta de ahorros", c.CuentaId);

        try
        {
            var tramo = await new RetencionPorCuenta(impuestos).TramoAsync(cuenta, fecha.Hoy, ct);
            if (!tramo.EsExitoso) return Resultado<decimal>.Fallido(tramo.Errores);

            var contexto = new ContabilizadorDeAhorro.Contexto(asientos, plan, periodos, roles, cierres);
            var liquidado = await AbonoDeInteres.LiquidarHastaHoyAsync(contexto, cuenta, fecha.Hoy, tramo.Valor, c.UsuarioId, ct);
            if (!liquidado.EsExitoso) return Resultado<decimal>.Fallido(liquidado.Errores);

            cuentas.Actualizar(cuenta);
            await uow.GuardarCambiosAsync(ct);
            return liquidado.Valor?.Calculo.Neto ?? 0m;
        }
        catch (DomainException ex) { return DomainError.BusinessRule(ex.Message); }
    }
}
