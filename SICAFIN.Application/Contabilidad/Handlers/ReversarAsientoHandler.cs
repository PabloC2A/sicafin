using MediatR;
using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Contabilidad.Handlers;

/// <summary>
/// Reversa un asiento manual (<c>revertJournalEntry</c> de Fineract). El reverso conserva la fecha del original y se
/// bloquea cuando el último cierre de la agencia es igual o posterior a esa fecha: reversar es asentar en esa fecha.
/// </summary>
internal sealed class ReversarAsientoHandler(
    IAsientoRepositorio asientos,
    IPeriodoRepositorio periodos,
    ICierreContableRepositorio cierres,
    ISucursalRepositorio sucursales,
    IUnitOfWork unitOfWork)
    : IManejadorComando<ReversarAsiento, int>
{
    public async Task<Resultado<int>> Handle(ReversarAsiento comando, CancellationToken ct)
    {
        var asiento = await asientos.ObtenerPorIdAsync(comando.AsientoId, ct);
        if (asiento is null)
            return DomainError.NotFound("Asiento", comando.AsientoId);

        try
        {
            asiento.ExigirReversable();

            var agencia = await AgenciaDeReversoAsync(asiento, ct);
            if (!agencia.EsExitoso)
                return Resultado<int>.Fallido(agencia.Errores);

            if (await CandadoDeCierre.VerificarAsync(cierres, agencia.Valor, asiento.Fecha, ct) is { } cerrada)
                return Resultado<int>.Fallido(cerrada);

            var periodo = await periodos.ObtenerAsync(asiento.Fecha.Year, asiento.Fecha.Month, ct);
            if (periodo is null || !periodo.Abierto)
                return DomainError.BusinessRule(
                    $"El período {asiento.Fecha.Year}-{asiento.Fecha.Month:D2} del asiento no está abierto.");

            var numero = await asientos.SiguienteNumeroAsync(ct);
            var reverso = asiento.Reversar(numero, comando.Motivo);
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

    /// <summary>
    /// La agencia del asiento; los registrados antes de que existiera ese dato lo hicieron en la única oficina que
    /// había, la matriz.
    /// </summary>
    private async Task<Resultado<Guid>> AgenciaDeReversoAsync(AsientoContable asiento, CancellationToken ct)
    {
        if (asiento.SucursalId is { } propia)
            return propia;

        return await AgenciaDelAsiento.ResolverAsync(sucursales, null, ct);
    }
}
