using SICAFIN.Application.Common;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Application.Creditos.Handlers;

internal sealed class RegistrarPausaMoraHandler
    : IManejadorComando<RegistrarPausaMora, Guid>
{
    private readonly ICreditoRepositorio _creditos;
    private readonly IPausaMoraRepositorio _pausas;
    private readonly IUnitOfWork _unitOfWork;

    public RegistrarPausaMoraHandler(
        ICreditoRepositorio creditos, IPausaMoraRepositorio pausas, IUnitOfWork unitOfWork)
    {
        _creditos = creditos;
        _pausas = pausas;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(RegistrarPausaMora comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var credito = await _creditos.ObtenerPorIdAsync(comando.CreditoId, ct);
        if (credito is null)
            return DomainError.NotFound("Crédito", comando.CreditoId);

        try
        {
            var pausa = PausaMora.Crear(comando.CreditoId, comando.Desde, comando.Hasta, comando.Motivo);
            pausa.EstablecerCreadoPor(comando.UsuarioId.Trim());
            await _pausas.AgregarAsync(pausa, ct);
            await _unitOfWork.GuardarCambiosAsync(ct);
            return pausa.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
