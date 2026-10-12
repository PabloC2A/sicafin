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
    IMapeoContableRepositorio mapeos,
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
                new(asientos, plan, periodos, mapeos, roles, cierres), cuenta,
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
    IMapeoContableRepositorio mapeos,
    IMapeoRolProductoRepositorio roles,
    ICierreContableRepositorio cierres,
    IUnitOfWork uow,
    IFechaOperativa fecha)
    : IManejadorComando<CapitalizarInteresConRetencion, decimal>
{
    public async Task<Resultado<decimal>> Handle(CapitalizarInteresConRetencion c, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(c.UsuarioId)) return DomainError.Invalid("El usuario es obligatorio.");
        if (c.Dias <= 0) return DomainError.Invalid("Los días deben ser mayores a cero.");
        var cuenta = await cuentas.ObtenerPorIdAsync(c.CuentaId, ct);
        if (cuenta is null) return DomainError.NotFound("Cuenta de ahorros", c.CuentaId);

        try
        {
            var corte = fecha.Hoy;
            var tramo = await new RetencionPorCuenta(impuestos).TramoAsync(cuenta, corte, ct);
            if (!tramo.EsExitoso) return Resultado<decimal>.Fallido(tramo.Errores);

            var capitalizacion = CapitalizadorInteres.Aplicar(cuenta, c.Dias, tramo.Valor, corte, c.UsuarioId);
            cuentas.Actualizar(cuenta);

            var contexto = new ContabilizadorDeAhorro.Contexto(asientos, plan, periodos, mapeos, roles, cierres);
            var ok = await ContabilizadorDeAhorro.AsentarCapitalizacionAsync(
                contexto, cuenta, capitalizacion, tramo.Valor, c.UsuarioId,
                $"Interés {cuenta.NumeroCuenta}", $"Retención {cuenta.NumeroCuenta}", ct);
            if (!ok.EsExitoso) return Resultado<decimal>.Fallido(ok.Errores);

            await uow.GuardarCambiosAsync(ct);
            return capitalizacion.Calculo.Neto;
        }
        catch (DomainException ex) { return DomainError.BusinessRule(ex.Message); }
    }
}
