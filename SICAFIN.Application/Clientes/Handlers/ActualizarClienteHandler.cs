using MediatR;
using SICAFIN.Application.Common;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Clientes;

namespace SICAFIN.Application.Clientes.Handlers;

internal sealed class ActualizarClienteHandler(
    IClienteRepositorio clientes,
    IUnitOfWork unitOfWork)
    : IManejadorComando<ActualizarCliente, Guid>
{

    public async Task<Resultado<Guid>> Handle(ActualizarCliente comando, CancellationToken ct)
    {
        var cliente = await clientes.ObtenerPorIdAsync(comando.ClienteId, ct);
        if (cliente is null)
            return DomainError.NotFound("Cliente", comando.ClienteId);

        Direccion? direccion = null;
        if (!string.IsNullOrWhiteSpace(comando.Calle) && !string.IsNullOrWhiteSpace(comando.Ciudad))
            direccion = new Direccion(comando.Calle, comando.NumeroCalle ?? cliente.Direccion?.Numero, comando.Ciudad, comando.Provincia ?? "No especificada");

        Genero? genero = !string.IsNullOrWhiteSpace(comando.Genero)
            ? Enum.Parse<Genero>(comando.Genero, true)
            : null;

        try
        {
            cliente.Actualizar(
                comando.Nombres,
                comando.Apellidos,
                direccion,
                comando.FechaNacimiento,
                genero,
                comando.Telefono,
                comando.Email,
                comando.Celular,
                comando.Observaciones);

            foreach (var domicilio in cliente.Direcciones.Where(d => d.EsActiva && d.Tipo == TipoDireccion.Domicilio))
            {
                if (domicilio.CreadoPor is null) domicilio.EstablecerCreadoPor(comando.UsuarioId.Trim());
                domicilio.EstablecerModificadoPor(comando.UsuarioId.Trim());
            }
            cliente.EstablecerModificadoPor(comando.UsuarioId.Trim());
            clientes.Actualizar(cliente);
            await unitOfWork.GuardarCambiosAsync(ct);

            return cliente.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.Invalid(ex.Message);
        }
    }
}
