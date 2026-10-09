using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad;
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
            cuenta.AplicarCargo(c.Monto, c.UsuarioId, c.Concepto, fechaValor: fecha.Hoy);
            cuenta.EstablecerModificadoPor(c.UsuarioId.Trim());
            cuentas.Actualizar(cuenta);

            var ok = await Contabilizador.ContabilizarConCierreAsync(
                asientos, plan, periodos, mapeos, cierres, cuenta.SucursalId,
                cuenta.ProductoAhorroId, [new("NDAH", c.Monto)],
                $"Cargo ahorro {cuenta.NumeroCuenta}", null,
                c.UsuarioId.Trim(), cuenta.Id, "NDAH", fecha.Hoy, ct);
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

            var calculo = CapitalizadorInteres.Aplicar(cuenta, c.Dias, tramo.Valor, corte, c.UsuarioId, fechaValor: corte);
            cuentas.Actualizar(cuenta);

            var grupoTx = Guid.CreateVersion7();
            var ok = await Contabilizador.ContabilizarConCierreAsync(
                asientos, plan, periodos, mapeos, cierres, cuenta.SucursalId,
                cuenta.ProductoAhorroId, [new("INAH", calculo.Bruto)],
                $"Interés {cuenta.NumeroCuenta}", null,
                c.UsuarioId.Trim(), cuenta.Id, "INAH", corte, ct,
                grupoTransaccionId: grupoTx);
            if (!ok.EsExitoso) return Resultado<decimal>.Fallido(ok.Errores);

            if (calculo.Retencion > 0)
            {
                var ret = await Contabilizador.ContabilizarConCierreAsync(
                    asientos, plan, periodos, mapeos, cierres, cuenta.SucursalId,
                    cuenta.ProductoAhorroId, [new("RTAH", calculo.Retencion)],
                    $"Retención {cuenta.NumeroCuenta}", null,
                    c.UsuarioId.Trim(), cuenta.Id, "RTAH", corte, ct,
                    grupoTransaccionId: grupoTx);
                if (!ret.EsExitoso) return Resultado<decimal>.Fallido(ret.Errores);
            }

            await uow.GuardarCambiosAsync(ct);
            return calculo.Neto;
        }
        catch (DomainException ex) { return DomainError.BusinessRule(ex.Message); }
    }
}
