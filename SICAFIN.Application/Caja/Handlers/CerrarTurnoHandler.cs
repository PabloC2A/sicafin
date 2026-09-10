using SICAFIN.Application.Common;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Caja;

namespace SICAFIN.Application.Caja.Handlers;

internal sealed class CerrarTurnoHandler
    : IManejadorComando<CerrarTurno, Guid>
{
    private readonly ITurnoCajaRepositorio _turnos;
    private readonly IUnitOfWork _unitOfWork;

    public CerrarTurnoHandler(ITurnoCajaRepositorio turnos, IUnitOfWork unitOfWork)
    {
        _turnos = turnos;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(CerrarTurno comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario que cierra es obligatorio.");

        var turno = await _turnos.ObtenerPorIdAsync(comando.TurnoId, ct);
        if (turno is null)
            return DomainError.NotFound("Turno", comando.TurnoId);

        try
        {
            turno.Cerrar(comando.SaldoConteo, comando.UsuarioId.Trim());
            turno.EstablecerModificadoPor(comando.UsuarioId.Trim());
            _turnos.Actualizar(turno);
            await _unitOfWork.GuardarCambiosAsync(ct);
            return turno.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
