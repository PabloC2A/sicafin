using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Application.Creditos.Handlers;

internal sealed class ReversarPagoCreditoHandler(
    ICreditoRepositorio creditos,
    ITurnoCajaRepositorio turnos,
    IAsientoRepositorio asientos,
    ICuentaContableRepositorio planCuentas,
    IPeriodoRepositorio periodos,
    IMapeoRolCreditoRepositorio roles,
    IUnitOfWork unitOfWork,
    IFechaOperativa fecha,
    IMedioPagoRepositorio? medios = null,
    ICierreContableRepositorio? cierres = null)
    : IManejadorComando<ReversarPagoCredito, Guid>
{

    public async Task<Resultado<Guid>> Handle(ReversarPagoCredito comando, CancellationToken ct)
    {
        var credito = await creditos.ObtenerPorIdAsync(comando.CreditoId, ct);
        if (credito is null)
            return DomainError.NotFound("Crédito", comando.CreditoId);

        var turno = await turnos.ObtenerPorIdAsync(comando.TurnoId, ct);
        if (turno is null)
            return DomainError.NotFound("Turno", comando.TurnoId);
        if (!turno.EstaAbierto)
            return DomainError.BusinessRule("El turno de caja está cerrado.");
        if (!turno.PerteneceA(comando.UsuarioId))
            return DomainError.BusinessRule("El turno de caja pertenece a otro operador.");

        var ultimo = credito.UltimoMovimientoReversible();
        if (comando.SecuenciaPagoRevisado is { } secuencia && ultimo?.Secuencia != secuencia)
            return DomainError.Conflict("El último pago cambió. Revise los datos actualizados antes de reversar.");

        var esSobrepago = ultimo?.Tipo == TipoTransaccionCredito.Sobrepago;
        var esEfectivo = ultimo?.TurnoId is not null;
        if (medios is not null && ultimo?.MedioPagoId is { } medioId)
        {
            var medio = await medios.ObtenerPorIdAsync(medioId, ct);
            if (medio is null)
                return DomainError.NotFound("Medio de pago", medioId);
            esEfectivo = medio.EsEfectivo;
        }
        else if (ultimo?.MedioPagoId is null || medios is null)
            esEfectivo = true; // Compatibilidad con movimientos históricos sin metadatos.

        try
        {
            var reversion = credito.ReversarUltimoPago(
                comando.Motivo.Trim(), comando.UsuarioId.Trim(), fecha.Hoy, esEfectivo ? turno.Id : null);
            credito.EstablecerModificadoPor(comando.UsuarioId.Trim());
            creditos.Actualizar(credito);

            if (esEfectivo)
            {
                turno.RegistrarMovimiento(TipoMovimientoCaja.Salida, reversion.Monto,
                    comando.UsuarioId.Trim(), $"Reverso pago {credito.NumeroCredito}", fechaValor: fecha.Hoy);
                turnos.Actualizar(turno);
            }

            var contabilizado = await ContabilizadorDeCartera.AsentarAsync(
                new(asientos, planCuentas, periodos, roles, cierres), credito.SucursalId, credito.ProductoCreditoId,
                ultimo?.MedioPagoId,
                esSobrepago
                    ? ContabilizadorDeCartera.Sobrepago(reversion.Monto)
                    : ContabilizadorDeCartera.Cobro(reversion.ACapital, reversion.AInteres, reversion.AMora, reversion.ACargo),
                $"Reverso pago {credito.NumeroCredito}: {comando.Motivo.Trim()}",
                comando.UsuarioId.Trim(), credito.Id, ContabilizadorDeCartera.OrigenReversoPago, fecha.Hoy, ct,
                invertir: true);
            if (!contabilizado.EsExitoso)
                return Resultado<Guid>.Fallido(contabilizado.Errores);

            await unitOfWork.GuardarCambiosAsync(ct);
            return credito.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
