using MediatR;
using SICAFIN.Application.Common;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Aportes;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Application.Clientes.Handlers;

internal sealed class CerrarClienteHandler(
    IClienteRepositorio clientes,
    ICuentaAhorroRepositorio ahorros,
    ICreditoRepositorio creditos,
    ICuentaAporteRepositorio aportes,
    IUnitOfWork unitOfWork)
    : IManejadorComando<CerrarCliente, Guid>
{
    public async Task<Resultado<Guid>> Handle(CerrarCliente comando, CancellationToken ct)
    {
        var cliente = await clientes.ObtenerPorIdAsync(comando.ClienteId, ct);
        if (cliente is null)
            return DomainError.NotFound("Cliente", comando.ClienteId);

        // El estado manda: un socio que ya no está vigente se rechaza por eso (en la transición), sin mirar sus productos.
        if (cliente.EstaVigente
            && await ProductosAbiertosDelSocio.VerificarAsync(cliente.Id, "cerrar", ahorros, creditos, aportes, ct)
                is { } impedimento)
            return impedimento;

        try
        {
            cliente.Cerrar(comando.UsuarioId.Trim(), comando.Motivo?.Trim() ?? string.Empty);
            cliente.EstablecerModificadoPor(comando.UsuarioId.Trim());
            clientes.Actualizar(cliente);
            await unitOfWork.GuardarCambiosAsync(ct);
            return cliente.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
