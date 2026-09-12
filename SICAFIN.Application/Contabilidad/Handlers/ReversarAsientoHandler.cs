using MediatR;
using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Contabilidad.Handlers;

internal sealed class ReversarAsientoHandler(
    IAsientoRepositorio asientos,
    IPeriodoRepositorio periodos,
    IUnitOfWork unitOfWork,
    IFechaOperativa fecha)
    : IManejadorComando<ReversarAsiento, int>
{
    public async Task<Resultado<int>> Handle(ReversarAsiento comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario que reversa es obligatorio.");

        var asiento = await asientos.ObtenerPorIdAsync(comando.AsientoId, ct);
        if (asiento is null)
            return DomainError.NotFound("Asiento", comando.AsientoId);

        var hoy = fecha.Hoy;
        var periodo = await periodos.ObtenerAsync(hoy.Year, hoy.Month, ct);
        if (periodo is null || !periodo.Abierto)
            return DomainError.BusinessRule($"El período {hoy.Year}-{hoy.Month:D2} no está abierto.");

        try
        {
            var numero = await asientos.SiguienteNumeroAsync(ct);
            var reverso = asiento.Reversar(numero, hoy, comando.Motivo);
            reverso.EstablecerCreadoPor(comando.UsuarioId.Trim());

            await asientos.AgregarAsync(reverso, ct);
            await unitOfWork.GuardarCambiosAsync(ct);
            return reverso.Numero;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
