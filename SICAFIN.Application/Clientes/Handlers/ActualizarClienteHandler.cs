using MediatR;
using SICAFIN.Application.Common;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Clientes;

namespace SICAFIN.Application.Clientes.Handlers;

internal sealed class ActualizarClienteHandler
    : IManejadorComando<ActualizarCliente, Guid>
{
    private readonly IClienteRepositorio _clientes;
    private readonly IUnitOfWork _unitOfWork;

    public ActualizarClienteHandler(IClienteRepositorio clientes, IUnitOfWork unitOfWork)
    {
        _clientes = clientes;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(ActualizarCliente comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario que actualiza es obligatorio.");

        var cliente = await _clientes.ObtenerPorIdAsync(comando.ClienteId, ct);
        if (cliente is null)
            return DomainError.NotFound("Cliente", comando.ClienteId);

        Direccion? direccion = null;
        if (!string.IsNullOrWhiteSpace(comando.Calle) && !string.IsNullOrWhiteSpace(comando.Ciudad))
            direccion = new Direccion(comando.Calle, comando.NumeroCalle, comando.Ciudad, comando.Provincia ?? "No especificada");

        Genero? genero = Enum.TryParse<Genero>(comando.Genero, true, out var g) ? g : null;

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

            cliente.EstablecerModificadoPor(comando.UsuarioId.Trim());
            _clientes.Actualizar(cliente);
            await _unitOfWork.GuardarCambiosAsync(ct);

            return cliente.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.Invalid(ex.Message);
        }
    }
}
