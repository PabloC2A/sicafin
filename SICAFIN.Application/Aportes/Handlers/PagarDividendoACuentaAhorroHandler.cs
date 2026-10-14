using SICAFIN.Application.Ahorros;
using SICAFIN.Application.Aportes.Comandos;
using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad;
using SICAFIN.Domain.Aportes;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Aportes.Handlers;

/// <summary>
/// Paga el excedente de una cuenta de aportes a una cuenta de ahorro del mismo socio (<c>DIVIDEND_PAYOUT</c>), todo o nada:
/// el pago del excedente en los aportes, el crédito en la libreta y su asiento (dividendos por pagar contra el control del
/// ahorro). No usa caja ni medio de pago.
/// </summary>
internal sealed class PagarDividendoACuentaAhorroHandler(
    ICuentaAporteRepositorio aportes,
    ICuentaAhorroRepositorio ahorros,
    IAsientoRepositorio asientos,
    ICuentaContableRepositorio plan,
    IPeriodoRepositorio periodos,
    IMapeoRolProductoRepositorio roles,
    IMapeoActividadFinancieraRepositorio actividades,
    ICierreContableRepositorio cierres,
    IUnitOfWork uow,
    IFechaOperativa fecha)
    : IManejadorComando<PagarDividendoACuentaAhorro, decimal>
{
    public async Task<Resultado<decimal>> Handle(PagarDividendoACuentaAhorro c, CancellationToken ct)
    {
        var aporte = await aportes.ObtenerPorIdAsync(c.CuentaAporteId, ct);
        if (aporte is null)
            return DomainError.NotFound("Cuenta de aportes", c.CuentaAporteId);
        var ahorro = await ahorros.ObtenerPorIdAsync(c.CuentaAhorroId, ct);
        if (ahorro is null)
            return DomainError.NotFound("Cuenta de ahorro", c.CuentaAhorroId);

        // El excedente es del socio: se paga a su propia cuenta, no a la de otro.
        if (aporte.ClienteId != ahorro.ClienteId)
            return DomainError.BusinessRule(
                "La cuenta de ahorro debe ser del mismo socio dueño de la cuenta de aportes.");

        var pasivo = await ResolvedorCuentaContable.ResolverActividadAsync(
            actividades, ActividadFinanciera.DividendosPorPagar, ct);
        if (!pasivo.EsExitoso)
            return Resultado<decimal>.Fallido(pasivo.Errores);

        var usuario = c.UsuarioId.Trim();
        var hoy = fecha.Hoy;
        try
        {
            // Primero lo que puede rechazar la libreta, para no dejar los aportes pagados con el dinero sin acreditar.
            var monto = aporte.ExcedentePorPagar;
            if (monto <= 0)
                return DomainError.BusinessRule("La cuenta no tiene excedentes por pagar.");

            var operacionId = Guid.CreateVersion7();
            var movimiento = ahorro.AcreditarDividendo(
                monto, hoy, usuario, operacionId, $"Excedente de aportes {aporte.NumeroCuenta}");
            aporte.PagarDividendo(usuario, hoy);
            foreach (var entidad in new AgregadoRaiz[] { aporte, ahorro })
                entidad.EstablecerModificadoPor(usuario);
            aportes.Actualizar(aporte);
            ahorros.Actualizar(ahorro);

            var asiento = await ContabilizadorDeAhorro.AsentarAsync(
                new(asientos, plan, periodos, roles, cierres), ahorro, ContabilizadorDeAhorro.DeMovimiento(movimiento),
                MapeoRolProducto.CanalPorDefecto, usuario, $"Excedente {aporte.NumeroCuenta} a {ahorro.NumeroCuenta}",
                cuentaCredito: pasivo.Valor, ct: ct);
            if (!asiento.EsExitoso)
                return Resultado<decimal>.Fallido(asiento.Errores);

            await uow.GuardarCambiosAsync(ct);
            return monto;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
