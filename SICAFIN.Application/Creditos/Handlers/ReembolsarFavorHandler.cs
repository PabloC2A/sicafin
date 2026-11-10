using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Application.Creditos.Handlers;

internal sealed class ReembolsarFavorHandler(
    ICreditoRepositorio creditos,
    IMedioPagoRepositorio medios,
    ITurnoCajaRepositorio turnos,
    IAsientoRepositorio asientos,
    ICuentaContableRepositorio planCuentas,
    IPeriodoRepositorio periodos,
    IMapeoRolCreditoRepositorio roles,
    IUnitOfWork unitOfWork,
    IFechaOperativa fecha,
    ICierreContableRepositorio? cierres = null)
    : IManejadorComando<ReembolsarFavor, Guid>
{
    public async Task<Resultado<Guid>> Handle(ReembolsarFavor comando, CancellationToken ct)
    {
        var credito = await creditos.ObtenerPorIdAsync(comando.CreditoId, ct);
        if (credito is null)
            return DomainError.NotFound("Crédito", comando.CreditoId);

        var ventanilla = await Ventanilla.ResolverAsync(medios, turnos,
            comando.MedioPagoId, comando.TurnoId, comando.UsuarioId, ct);
        if (!ventanilla.EsExitoso)
            return Resultado<Guid>.Fallido(ventanilla.Errores);
        var (medio, turno) = ventanilla.Valor;

        try
        {
            var reembolso = credito.ReembolsarFavor(
                comando.Monto, fecha.Hoy, comando.UsuarioId.Trim(), turno?.Id, medio.Id);
            credito.EstablecerModificadoPor(comando.UsuarioId.Trim());
            creditos.Actualizar(credito);

            turno?.RegistrarMovimiento(TipoMovimientoCaja.Salida, reembolso.Monto,
                comando.UsuarioId.Trim(), $"Devolución favor {credito.NumeroCredito}", fechaValor: fecha.Hoy);
            if (turno is not null)
                turnos.Actualizar(turno);

            var contabilizado = await ContabilizadorDeCartera.AsentarAsync(
                new(asientos, planCuentas, periodos, roles, cierres), credito.SucursalId, credito.ProductoCreditoId,
                medio.Id, ContabilizadorDeCartera.Sobrepago(reembolso.Monto),
                $"Devolución favor {credito.NumeroCredito}",
                comando.UsuarioId.Trim(), credito.Id, ContabilizadorDeCartera.OrigenDevolucionFavor, fecha.Hoy, ct,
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
