using SICAFIN.Application.Common;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Clientes;

namespace SICAFIN.Application.Clientes.Handlers;

internal sealed class AgregarDireccionHandler
    : IManejadorComando<AgregarDireccion, Guid>
{
    private readonly IClienteRepositorio _clientes;
    private readonly IUnitOfWork _unitOfWork;

    public AgregarDireccionHandler(IClienteRepositorio clientes, IUnitOfWork unitOfWork)
    {
        _clientes = clientes;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(AgregarDireccion comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");
        if (!Enum.TryParse<TipoDireccion>(comando.Tipo, true, out var tipo))
            return DomainError.Invalid($"Tipo de dirección '{comando.Tipo}' no válido.");

        var cliente = await _clientes.ObtenerPorIdAsync(comando.ClienteId, ct);
        if (cliente is null)
            return DomainError.NotFound("Cliente", comando.ClienteId);

        try
        {
            var direccion = cliente.AgregarDireccion(tipo, comando.Ciudad, comando.Provincia,
                comando.Calle, comando.Linea1, comando.Linea2, comando.Recinto,
                comando.Pais, comando.CodigoPostal, null, null, comando.Observacion);
            direccion.EstablecerCreadoPor(comando.UsuarioId.Trim());
            cliente.EstablecerModificadoPor(comando.UsuarioId.Trim());
            _clientes.Actualizar(cliente);
            await _unitOfWork.GuardarCambiosAsync(ct);
            return direccion.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
