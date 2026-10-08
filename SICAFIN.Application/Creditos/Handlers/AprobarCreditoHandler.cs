using SICAFIN.Application.Common;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Application.Creditos.Handlers;

internal sealed class AprobarCreditoHandler(
    ICreditoRepositorio creditos,
    IUnitOfWork unitOfWork,
    IFechaOperativa fecha,
    ICalendarioRepositorio? calendario = null,
    IFeriadoRepositorio? feriados = null)
    : IManejadorComando<AprobarCredito, Guid>
{
    public async Task<Resultado<Guid>> Handle(AprobarCredito comando, CancellationToken ct)
    {
        var credito = await creditos.ObtenerPorIdAsync(comando.CreditoId, ct);
        if (credito is null)
            return DomainError.NotFound("Crédito", comando.CreditoId);

        try
        {
            // Día hábil de la caja: si el calendario traslada, los vencimientos
            // que caigan en feriado/fin de semana corren al siguiente hábil.
            Func<DateOnly, bool>? esInhabil = null;
            Func<DateOnly, DateOnly?>? trasladoEspecifico = null;
            var trasladar = false;
            if (calendario is not null && feriados is not null)
            {
                var cal = await calendario.ObtenerUnicoAsync(ct);
                var fers = await feriados.ListarAsync(true, ct);
                if (cal is not null && cal.TrasladaVencimiento)
                {
                    trasladar = true;
                    esInhabil = f =>
                        !cal.EsLaborable(f.DayOfWeek)
                        || fers.Any(fer => fer.Contiene(f));
                    trasladoEspecifico = f =>
                        fers.FirstOrDefault(fer => fer.Contiene(f) && fer.TrasladaVencimientoA.HasValue)?.TrasladaVencimientoA;
                }
            }

            credito.AprobarConDiaHabil(comando.UsuarioId.Trim(), fecha.Hoy, esInhabil, trasladar, trasladoEspecifico);
            credito.EstablecerModificadoPor(comando.UsuarioId.Trim());
            creditos.Actualizar(credito);
            await unitOfWork.GuardarCambiosAsync(ct);
            return credito.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
