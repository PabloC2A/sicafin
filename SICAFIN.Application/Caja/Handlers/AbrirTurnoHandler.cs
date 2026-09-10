using SICAFIN.Application.Common;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Personal;

namespace SICAFIN.Application.Caja.Handlers;

internal sealed class AbrirTurnoHandler
    : IManejadorComando<AbrirTurno, Guid>
{
    private readonly ICajaRepositorio _cajas;
    private readonly IPersonalRepositorio _personal;
    private readonly ITurnoCajaRepositorio _turnos;
    private readonly IFechaOperativa _fecha;
    private readonly IUnitOfWork _unitOfWork;

    public AbrirTurnoHandler(
        ICajaRepositorio cajas,
        IPersonalRepositorio personal,
        ITurnoCajaRepositorio turnos,
        IFechaOperativa fecha,
        IUnitOfWork unitOfWork)
    {
        _cajas = cajas;
        _personal = personal;
        _turnos = turnos;
        _fecha = fecha;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(AbrirTurno comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario que abre es obligatorio.");

        var caja = await _cajas.ObtenerPorIdAsync(comando.CajaId, ct);
        if (caja is null)
            return DomainError.NotFound("Caja", comando.CajaId);
        if (!caja.Activa)
            return DomainError.BusinessRule("La caja no está activa.");
        if (!caja.EstaVigenteEn(_fecha.Hoy))
            return DomainError.BusinessRule($"La caja no está vigente el {_fecha.Hoy:dd-MM-yyyy}.");

        var cajero = await _personal.ObtenerPorIdAsync(comando.PersonalId, ct);
        if (cajero is null)
            return DomainError.NotFound("Personal", comando.PersonalId);
        if (!cajero.Activo)
            return DomainError.BusinessRule("El cajero no está activo.");

        // Invariante de ventanilla: una caja, un solo turno abierto.
        var abierto = await _turnos.ObtenerAbiertoPorCajaAsync(caja.Id, ct);
        if (abierto is not null)
            return DomainError.BusinessRule("La caja ya tiene un turno abierto.");

        try
        {
            var turno = TurnoCaja.Abrir(caja.Id, cajero.Id, comando.SaldoInicial, comando.UsuarioId.Trim());
            turno.EstablecerCreadoPor(comando.UsuarioId.Trim());
            await _turnos.AgregarAsync(turno, ct);
            await _unitOfWork.GuardarCambiosAsync(ct);
            return turno.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.Invalid(ex.Message);
        }
    }
}
