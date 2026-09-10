using SICAFIN.Application.Common;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Personal;

namespace SICAFIN.Application.Clientes.Handlers;

internal sealed class AsignarOficialClienteHandler
    : IManejadorComando<AsignarOficialCliente, Guid>
{
    private readonly IClienteRepositorio _clientes;
    private readonly IPersonalRepositorio _personal;
    private readonly IUnitOfWork _unitOfWork;

    public AsignarOficialClienteHandler(
        IClienteRepositorio clientes,
        IPersonalRepositorio personal,
        IUnitOfWork unitOfWork)
    {
        _clientes = clientes;
        _personal = personal;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(AsignarOficialCliente comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var cliente = await _clientes.ObtenerPorIdAsync(comando.ClienteId, ct);
        if (cliente is null)
            return DomainError.NotFound("Cliente", comando.ClienteId);

        if (comando.OficialId.HasValue)
        {
            var oficial = await _personal.ObtenerPorIdAsync(comando.OficialId.Value, ct);
            if (oficial is null)
                return DomainError.NotFound("Personal", comando.OficialId.Value);
            if (!oficial.Activo)
                return DomainError.BusinessRule("El personal encargado no está activo.");
            if (!oficial.EsOficialCredito)
                return DomainError.BusinessRule("El encargado debe ser oficial de crédito.");
        }

        try
        {
            cliente.AsignarOficial(comando.OficialId);
            cliente.EstablecerModificadoPor(comando.UsuarioId.Trim());
            _clientes.Actualizar(cliente);
            await _unitOfWork.GuardarCambiosAsync(ct);
            return cliente.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
