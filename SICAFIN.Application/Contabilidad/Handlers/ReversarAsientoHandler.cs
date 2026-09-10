using MediatR;
using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Contabilidad.Handlers;

internal sealed class ReversarAsientoHandler
    : IManejadorComando<ReversarAsiento, int>
{
    private readonly IAsientoRepositorio _asientos;
    private readonly IPeriodoRepositorio _periodos;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IFechaOperativa _fecha;

    public ReversarAsientoHandler(
        IAsientoRepositorio asientos,
        IPeriodoRepositorio periodos,
        IUnitOfWork unitOfWork,
        IFechaOperativa fecha)
    {
        _asientos = asientos;
        _periodos = periodos;
        _unitOfWork = unitOfWork;
        _fecha = fecha;
    }

    public async Task<Resultado<int>> Handle(ReversarAsiento comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario que reversa es obligatorio.");

        var asiento = await _asientos.ObtenerPorIdAsync(comando.AsientoId, ct);
        if (asiento is null)
            return DomainError.NotFound("Asiento", comando.AsientoId);

        var hoy = _fecha.Hoy;
        var periodo = await _periodos.ObtenerAsync(hoy.Year, hoy.Month, ct);
        if (periodo is null || !periodo.Abierto)
            return DomainError.BusinessRule($"El período {hoy.Year}-{hoy.Month:D2} no está abierto.");

        try
        {
            var numero = await _asientos.SiguienteNumeroAsync(ct);
            var reverso = asiento.Reversar(numero, hoy, comando.Motivo);
            reverso.EstablecerCreadoPor(comando.UsuarioId.Trim());

            await _asientos.AgregarAsync(reverso, ct);
            await _unitOfWork.GuardarCambiosAsync(ct);
            return reverso.Numero;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
