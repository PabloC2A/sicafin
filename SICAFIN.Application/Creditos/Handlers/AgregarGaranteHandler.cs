using SICAFIN.Application.Common;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Application.Creditos.Handlers;

internal sealed class AgregarGaranteHandler
    : IManejadorComando<AgregarGarante, Guid>
{
    private readonly ICreditoRepositorio _creditos;
    private readonly IClienteRepositorio _clientes;
    private readonly IUnitOfWork _unitOfWork;

    public AgregarGaranteHandler(
        ICreditoRepositorio creditos,
        IClienteRepositorio clientes,
        IUnitOfWork unitOfWork)
    {
        _creditos = creditos;
        _clientes = clientes;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(AgregarGarante comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var credito = await _creditos.ObtenerPorIdAsync(comando.CreditoId, ct);
        if (credito is null)
            return DomainError.NotFound("Crédito", comando.CreditoId);

        var garante = await _clientes.ObtenerPorIdAsync(comando.ClienteGaranteId, ct);
        if (garante is null)
            return DomainError.NotFound("Cliente garante", comando.ClienteGaranteId);
        if (!garante.EstaActivo)
            return DomainError.BusinessRule("El garante debe ser un socio activo.");

        try
        {
            credito.AgregarGarante(garante.Id, garante.NombreCompleto, garante.NumeroDocumento, comando.MontoGarantia);
            credito.EstablecerModificadoPor(comando.UsuarioId.Trim());
            _creditos.Actualizar(credito);
            await _unitOfWork.GuardarCambiosAsync(ct);
            return credito.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
