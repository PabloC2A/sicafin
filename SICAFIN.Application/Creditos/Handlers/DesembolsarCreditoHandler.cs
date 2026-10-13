using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Application.Creditos.Handlers;

internal sealed class DesembolsarCreditoHandler(
    ICreditoRepositorio creditos,
    IMedioPagoRepositorio medios,
    ITurnoCajaRepositorio turnos,
    IAsientoRepositorio asientos,
    ICuentaContableRepositorio planCuentas,
    IPeriodoRepositorio periodos,
    IMapeoRolCreditoRepositorio roles,
    IUnitOfWork unitOfWork,
    IFechaOperativa fecha,
    ICierreContableRepositorio? cierres = null,
    ICalendarioRepositorio? calendario = null,
    IFeriadoRepositorio? feriados = null)
    : IManejadorComando<DesembolsarCredito, Guid>
{

    public async Task<Resultado<Guid>> Handle(DesembolsarCredito comando, CancellationToken ct)
    {
        var credito = await creditos.ObtenerPorIdAsync(comando.CreditoId, ct);
        if (credito is null)
            return DomainError.NotFound("Crédito", comando.CreditoId);

        var ventanilla = await Ventanilla.ResolverAsync(medios, turnos, comando.MedioPagoId, comando.TurnoId, comando.UsuarioId, ct);
        if (!ventanilla.EsExitoso)
            return Resultado<Guid>.Fallido(ventanilla.Errores);
        var (medio, turno) = ventanilla.Valor;

        try
        {
            // Día hábil de la caja para la tabla regenerada (igual que al aprobar).
            Func<DateOnly, bool>? esInhabil = null;
            if (calendario is not null && feriados is not null)
            {
                var cal = await calendario.ObtenerUnicoAsync(ct);
                var fers = await feriados.ListarAsync(true, ct);
                if (cal is not null && cal.TrasladaVencimiento)
                {
                    esInhabil = f =>
                        !cal.EsLaborable(f.DayOfWeek)
                        || fers.Any(fer => fer.Contiene(f));
                }
            }

            credito.Desembolsar(comando.UsuarioId.Trim(), fecha.Hoy, medio.Id, turno?.Id, esInhabil);
            credito.EstablecerModificadoPor(comando.UsuarioId.Trim());
            creditos.Actualizar(credito);

            turno?.RegistrarMovimiento(TipoMovimientoCaja.Salida, credito.MontoAprobado,
                comando.UsuarioId.Trim(), $"Desembolso {credito.NumeroCredito}", fechaValor: fecha.Hoy);
            if (turno is not null)
                turnos.Actualizar(turno);

            var contabilizado = await ContabilizadorDeCartera.AsentarAsync(
                new(asientos, planCuentas, periodos, roles, cierres), credito.SucursalId, credito.ProductoCreditoId,
                medio.Id, ContabilizadorDeCartera.Desembolso(credito.MontoAprobado),
                $"Desembolso {credito.NumeroCredito}",
                comando.UsuarioId.Trim(), credito.Id, ContabilizadorDeCartera.OrigenDesembolso, fecha.Hoy, ct);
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
