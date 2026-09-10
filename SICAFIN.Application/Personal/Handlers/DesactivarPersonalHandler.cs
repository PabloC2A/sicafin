using SICAFIN.Application.Common;
using SICAFIN.Application.Personal.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Personal;

namespace SICAFIN.Application.Personal.Handlers;

internal sealed class DesactivarPersonalHandler
    : IManejadorComando<DesactivarPersonal, Guid>
{
    private readonly IPersonalRepositorio _personal;
    private readonly IClienteRepositorio _clientes;
    private readonly IUnitOfWork _unitOfWork;

    public DesactivarPersonalHandler(
        IPersonalRepositorio personal,
        IClienteRepositorio clientes,
        IUnitOfWork unitOfWork)
    {
        _personal = personal;
        _clientes = clientes;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(DesactivarPersonal comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var empleado = await _personal.ObtenerPorIdAsync(comando.PersonalId, ct);
        if (empleado is null)
            return DomainError.NotFound("Personal", comando.PersonalId);

        // Invariante de cartera: un oficial con clientes vigentes no sale
        // sin reasignación previa (evita cartera huérfana).
        if (empleado is { Activo: true, EsOficialCredito: true } &&
            await _clientes.TieneClientesVigentesAsync(empleado.Id, ct))
            return DomainError.BusinessRule(
                "El oficial tiene clientes vigentes asignados; reasígnelos antes de desactivarlo.");

        empleado.Desactivar();
        empleado.EstablecerModificadoPor(comando.UsuarioId.Trim());
        _personal.Actualizar(empleado);
        await _unitOfWork.GuardarCambiosAsync(ct);
        return empleado.Id;
    }
}
