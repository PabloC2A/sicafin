using SICAFIN.Application.Common;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Application.Creditos.Handlers;

internal sealed class AgregarGaranteHandler(
    ICreditoRepositorio creditos,
    IClienteRepositorio clientes,
    IUnitOfWork unitOfWork)
    : IManejadorComando<AgregarGarante, Guid>
{
    public async Task<Resultado<Guid>> Handle(AgregarGarante comando, CancellationToken ct)
    {
        var credito = await creditos.ObtenerPorIdAsync(comando.CreditoId, ct);
        if (credito is null)
            return DomainError.NotFound("Crédito", comando.CreditoId);

        try
        {
            if (comando.Tipo == TipoGarante.Socio)
            {
                var garante = await clientes.ObtenerPorIdAsync(comando.ClienteGaranteId, ct);
                if (garante is null)
                    return DomainError.NotFound("Cliente garante", comando.ClienteGaranteId);
                if (!garante.EstaActivo)
                    return DomainError.BusinessRule("El garante debe ser un socio activo.");

                credito.AgregarGarante(garante.Id, garante.NombreCompleto, garante.NumeroDocumento,
                    comando.MontoGarantia, TipoGarante.Socio);
            }
            else
            {
                credito.AgregarGarante(Guid.Empty, comando.Nombres ?? string.Empty, comando.Cedula ?? string.Empty,
                    comando.MontoGarantia, TipoGarante.Externo);
            }
            credito.EstablecerModificadoPor(comando.UsuarioId.Trim());
            creditos.Actualizar(credito);
            await unitOfWork.GuardarCambiosAsync(ct);
            return credito.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
