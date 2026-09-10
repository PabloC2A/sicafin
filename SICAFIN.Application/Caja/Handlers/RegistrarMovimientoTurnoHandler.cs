using SICAFIN.Application.Common;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Caja;

namespace SICAFIN.Application.Caja.Handlers;

internal sealed class RegistrarMovimientoTurnoHandler
    : IManejadorComando<RegistrarMovimientoTurno, Guid>
{
    private readonly ITurnoCajaRepositorio _turnos;
    private readonly IUnitOfWork _unitOfWork;

    public RegistrarMovimientoTurnoHandler(ITurnoCajaRepositorio turnos, IUnitOfWork unitOfWork)
    {
        _turnos = turnos;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(RegistrarMovimientoTurno comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");
        if (!Enum.TryParse<TipoMovimientoCaja>(comando.Tipo, true, out var tipo))
            return DomainError.Invalid($"Tipo de movimiento '{comando.Tipo}' no válido (Entrada, Salida, Ajuste).");

        var turno = await _turnos.ObtenerPorIdAsync(comando.TurnoId, ct);
        if (turno is null)
            return DomainError.NotFound("Turno", comando.TurnoId);

        try
        {
            turno.RegistrarMovimiento(tipo, comando.Monto, comando.UsuarioId.Trim(), comando.Descripcion);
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
