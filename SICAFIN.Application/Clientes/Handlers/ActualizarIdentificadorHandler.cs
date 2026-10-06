using SICAFIN.Application.Common;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Clientes;

namespace SICAFIN.Application.Clientes.Handlers;

internal sealed class ActualizarIdentificadorHandler(
    IClienteRepositorio clientes,
    IUnitOfWork unitOfWork)
    : IManejadorComando<ActualizarIdentificador, Guid>
{
    public async Task<Resultado<Guid>> Handle(ActualizarIdentificador comando, CancellationToken ct)
    {
        var tipo = Enum.Parse<TipoDocumento>(comando.TipoDocumento, true);
        var numero = comando.Numero.Trim();

        var cliente = await clientes.ObtenerPorIdAsync(comando.ClienteId, ct);
        if (cliente is null)
            return DomainError.NotFound("Cliente", comando.ClienteId);

        // Unicidad global (Tipo, Numero): unique_identifier_key de Fineract.
        var otro = await clientes.ObtenerPorIdentificadorAsync(tipo, numero, ct);
        if (otro is not null && otro.Id != cliente.Id)
            return DomainError.Conflict($"Ya existe otro cliente con el identificador '{tipo} {numero}'.");

        var principal = await clientes.ObtenerPorDocumentoAsync(numero, ct);
        if (principal is not null && principal.Id != cliente.Id)
            return DomainError.Conflict("El documento ya pertenece a otro socio.");

        try
        {
            var identificador = cliente.ActualizarIdentificador(comando.IdentificadorId, tipo, numero, comando.Descripcion, comando.FechaEmision, comando.FechaVencimiento);
            identificador.EstablecerModificadoPor(comando.UsuarioId.Trim());
            cliente.EstablecerModificadoPor(comando.UsuarioId.Trim());
            clientes.Actualizar(cliente);
            await unitOfWork.GuardarCambiosAsync(ct);
            return identificador.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
