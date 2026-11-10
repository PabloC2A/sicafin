using MediatR;
using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Contabilidad.Handlers;

/// <summary>
/// Reversa un asiento manual. El reverso se asienta en la fecha operativa (el día en que se detecta el error), con la
/// referencia al asiento original, de modo que se puede corregir un asiento de un día ya cerrado sin reabrirlo. Lo que
/// bloquea es el cierre contable de la agencia o el período de la fecha operativa.
/// </summary>
internal sealed class ReversarAsientoHandler(
    IAsientoRepositorio asientos,
    IPeriodoRepositorio periodos,
    ICierreContableRepositorio cierres,
    ISucursalRepositorio sucursales,
    IUnitOfWork unitOfWork,
    IFechaOperativa fecha)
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

            var hoy = fecha.Hoy;
            if (await CandadoDeCierre.VerificarAsync(cierres, agencia.Valor, hoy, ct) is { } cerrada)
                return Resultado<int>.Fallido(cerrada);

            var periodo = await periodos.ObtenerAsync(hoy.Year, hoy.Month, ct);
            if (periodo is null || !periodo.Abierto)
                return DomainError.BusinessRule(
                    $"El período {hoy.Year}-{hoy.Month:D2} de la fecha operativa no está abierto.");

            var numero = await asientos.SiguienteNumeroAsync(ct);
            var reverso = asiento.Reversar(numero, comando.Motivo, hoy);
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
