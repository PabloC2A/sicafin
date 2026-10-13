using SICAFIN.Application.Common;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Ahorros.Handlers;

internal sealed class CerrarCuentaAhorroHandler(
    ICuentaAhorroRepositorio cuentas,
    ICargoCuentaAhorroRepositorio cargos,
    IGrupoImpuestoRepositorio impuestos,
    IAsientoRepositorio asientos,
    ICuentaContableRepositorio planCuentas,
    IPeriodoRepositorio periodos,
    IMapeoRolProductoRepositorio roles,
    ICierreContableRepositorio cierres,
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
            var usuarioId = comando.UsuarioId.Trim();

            // El interés causado hasta hoy se abona antes de cerrar: la cuenta cerrada no deja intereses en el pasivo.
            if (cuenta.EstaActiva)
            {
                var tramo = await new RetencionPorCuenta(impuestos).TramoAsync(cuenta, fecha.Hoy, ct);
                if (!tramo.EsExitoso)
                    return Resultado<Guid>.Fallido(tramo.Errores);

                var contexto = new ContabilizadorDeAhorro.Contexto(asientos, planCuentas, periodos, roles, cierres);
                var liquidado = await AbonoDeInteres.LiquidarHastaHoyAsync(
                    contexto, cuenta, fecha.Hoy, tramo.Valor, usuarioId, ct);
                if (!liquidado.EsExitoso)
                    return Resultado<Guid>.Fallido(liquidado.Errores);
            }

            cuenta.Cerrar(fecha.Hoy, usuarioId);
            CargosAlCerrar.DarDeBaja(cargos, vigentes, fecha.Hoy, usuarioId);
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
