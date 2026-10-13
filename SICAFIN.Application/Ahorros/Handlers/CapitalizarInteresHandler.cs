using SICAFIN.Application.Common;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Ahorros.Handlers;

/// <summary>
/// Abona al saldo el interés causado hasta hoy, con su retención (la misma liquidación que el lote, sin esperar al periodo).
/// Si no hay interés que abonar, no registra nada: éxito sin cambios.
/// </summary>
internal sealed class CapitalizarInteresHandler(
    ICuentaAhorroRepositorio cuentas,
    IGrupoImpuestoRepositorio impuestos,
    IAsientoRepositorio asientos,
    ICuentaContableRepositorio planCuentas,
    IPeriodoRepositorio periodos,
    IMapeoRolProductoRepositorio roles,
    ICierreContableRepositorio cierres,
    IUnitOfWork unitOfWork,
    IFechaOperativa fecha)
    : IManejadorComando<CapitalizarInteres, Guid>
{
    public async Task<Resultado<Guid>> Handle(CapitalizarInteres comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var cuenta = await cuentas.ObtenerPorIdAsync(comando.CuentaId, ct);
        if (cuenta is null)
            return DomainError.NotFound("Cuenta de ahorro", comando.CuentaId);
        if (!cuenta.EstaActiva)
            return DomainError.BusinessRule(cuenta.MotivoNoOpera);

        try
        {
            var usuarioId = comando.UsuarioId.Trim();
            var hoy = fecha.Hoy;
            var tramo = await new RetencionPorCuenta(impuestos).TramoAsync(cuenta, hoy, ct);
            if (!tramo.EsExitoso)
                return Resultado<Guid>.Fallido(tramo.Errores);

            var contexto = new ContabilizadorDeAhorro.Contexto(asientos, planCuentas, periodos, roles, cierres);
            var liquidado = await AbonoDeInteres.LiquidarHastaHoyAsync(contexto, cuenta, hoy, tramo.Valor, usuarioId, ct);
            if (!liquidado.EsExitoso)
                return Resultado<Guid>.Fallido(liquidado.Errores);

            cuenta.EstablecerModificadoPor(usuarioId);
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
