using SICAFIN.Application.Common;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Clientes;

namespace SICAFIN.Application.Clientes.Handlers;

internal sealed class AgregarDireccionHandler(
    IClienteRepositorio clientes,
    IUnitOfWork unitOfWork)
    : IManejadorComando<AgregarDireccion, Guid>
{
    public async Task<Resultado<Guid>> Handle(AgregarDireccion comando, CancellationToken ct)
    {
        var tipo = Enum.Parse<TipoDireccion>(comando.Tipo, true);

        var cliente = await clientes.ObtenerPorIdAsync(comando.ClienteId, ct);
        if (cliente is null)
            return DomainError.NotFound("Cliente", comando.ClienteId);

        try
        {
            var direccion = cliente.AgregarDireccion(tipo, comando.Ciudad, comando.Provincia,
                comando.Calle, comando.Linea1, comando.Linea2, comando.Recinto,
                comando.Pais, comando.CodigoPostal, null, null, comando.Observacion);
            direccion.EstablecerCreadoPor(comando.UsuarioId.Trim());
            cliente.EstablecerModificadoPor(comando.UsuarioId.Trim());
            clientes.Actualizar(cliente);
            await unitOfWork.GuardarCambiosAsync(ct);
            return direccion.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
