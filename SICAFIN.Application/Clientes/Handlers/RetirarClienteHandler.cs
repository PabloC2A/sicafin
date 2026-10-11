using MediatR;
using SICAFIN.Application.Common;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Aportes;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Application.Clientes.Handlers;

/// <summary>
/// El retiro voluntario termina la membresía igual que el cierre, así que tiene las mismas salvaguardas: de otro modo
/// se esquivaría la regla de <c>closeClient</c> retirando al socio en lugar de cerrarlo.
/// </summary>
internal sealed class RetirarClienteHandler(
    IClienteRepositorio clientes,
    ICuentaAhorroRepositorio ahorros,
    ICreditoRepositorio creditos,
    ICuentaAporteRepositorio aportes,
    IUnitOfWork unitOfWork)
    : IManejadorComando<RetirarCliente, Guid>
{
    public async Task<Resultado<Guid>> Handle(RetirarCliente comando, CancellationToken ct)
    {
        var cliente = await clientes.ObtenerPorIdAsync(comando.ClienteId, ct);
        if (cliente is null)
            return DomainError.NotFound("Cliente", comando.ClienteId);

        if (cliente.EstaVigente
            && await ProductosAbiertosDelSocio.VerificarAsync(cliente.Id, "retirar", ahorros, creditos, aportes, ct)
                is { } impedimento)
            return impedimento;

        try
        {
            cliente.Retirar(comando.UsuarioId.Trim(), comando.Motivo?.Trim());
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
