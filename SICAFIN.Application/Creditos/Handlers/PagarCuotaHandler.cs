using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Domain.Auditoria;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Application.Creditos.Handlers;

internal sealed class PagarCuotaHandler(
    ICreditoRepositorio creditos,
    IMedioPagoRepositorio medios,
    ITurnoCajaRepositorio turnos,
    IAsientoRepositorio asientos,
    ICuentaContableRepositorio cuentas,
    IPeriodoRepositorio periodos,
    IMapeoRolCreditoRepositorio roles,
    IUnitOfWork unitOfWork,
    IFechaOperativa fecha,
    ICierreContableRepositorio? cierres = null,
    IAuditoriaRepositorio? auditoria = null)
    : IManejadorComando<PagarCuota, Guid>
{

    public async Task<Resultado<Guid>> Handle(PagarCuota comando, CancellationToken ct)
    {
        var credito = await creditos.ObtenerPorIdAsync(comando.CreditoId, ct);
        if (credito is null)
            return DomainError.NotFound("Crédito", comando.CreditoId);

        var ventanilla = await Ventanilla.ResolverAsync(medios, turnos,
            comando.MedioPagoId, comando.TurnoId, comando.UsuarioId, ct, comando.Referencia, comando.Banco);
        if (!ventanilla.EsExitoso)
            return Resultado<Guid>.Fallido(ventanilla.Errores);
        var (medio, turno) = ventanilla.Valor;

        try
        {
            // Imputación de caja: mora → cargos → interés → capital; excedente a favor.
            var (aCapital, aInteres, aMora, aCargo, sobrepago) = credito.AplicarPagoConCargos(
                comando.Monto, fecha.Hoy, medio.Id, comando.UsuarioId.Trim(),
                comando.PermitirExcedente, turno?.Id, comando.Referencia, comando.Banco);
            credito.EstablecerModificadoPor(comando.UsuarioId.Trim());
            creditos.Actualizar(credito);

            turno?.RegistrarMovimiento(TipoMovimientoCaja.Entrada, comando.Monto,
                comando.UsuarioId.Trim(), $"Pago {credito.NumeroCredito}", fechaValor: fecha.Hoy);
            if (turno is not null)
                turnos.Actualizar(turno);

            var grupo = Guid.CreateVersion7();
            var contexto = new ContabilizadorDeCartera.Contexto(asientos, cuentas, periodos, roles, cierres);
            var contabilizado = await ContabilizadorDeCartera.AsentarAsync(
                contexto, credito.SucursalId, credito.ProductoCreditoId, medio.Id,
                ContabilizadorDeCartera.Cobro(aCapital, aInteres, aMora, aCargo),
                $"Pago {credito.NumeroCredito}",
                comando.UsuarioId.Trim(), credito.Id, ContabilizadorDeCartera.OrigenPago, fecha.Hoy, ct,
                grupoTransaccionId: grupo);
            if (!contabilizado.EsExitoso)
                return Resultado<Guid>.Fallido(contabilizado.Errores);

            if (sobrepago > 0)
            {
                var sobre = await ContabilizadorDeCartera.AsentarAsync(
                    contexto, credito.SucursalId, credito.ProductoCreditoId, medio.Id,
                    ContabilizadorDeCartera.Sobrepago(sobrepago),
                    $"Valor a favor {credito.NumeroCredito}",
                    comando.UsuarioId.Trim(), credito.Id, ContabilizadorDeCartera.OrigenSobrepago, fecha.Hoy, ct,
                    grupoTransaccionId: grupo);
                if (!sobre.EsExitoso)
                    return Resultado<Guid>.Fallido(sobre.Errores);
            }

            if (auditoria is not null)
                await auditoria.AgregarAsync(AuditoriaComando.Registrar(
                    comando.UsuarioId.Trim(), "Credito.PagarCuota", "Credito",
                    fecha.Hoy, true, credito.Id.ToString(),
                    FormattableString.Invariant($"{{\"monto\":{comando.Monto},\"capital\":{aCapital},\"interes\":{aInteres},\"mora\":{aMora},\"cargo\":{aCargo},\"favor\":{sobrepago}}}")), ct);

            await unitOfWork.GuardarCambiosAsync(ct);
            return credito.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
