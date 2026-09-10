using SICAFIN.Application.Common;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Clientes;

namespace SICAFIN.Application.Clientes.Handlers;

internal sealed class AgregarFamiliarHandler
    : IManejadorComando<AgregarFamiliar, Guid>
{
    private readonly IClienteRepositorio _clientes;
    private readonly IUnitOfWork _unitOfWork;

    public AgregarFamiliarHandler(IClienteRepositorio clientes, IUnitOfWork unitOfWork)
    {
        _clientes = clientes;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(AgregarFamiliar comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");
        if (!Enum.TryParse<Parentesco>(comando.Parentesco, true, out var parentesco))
            return DomainError.Invalid($"Parentesco '{comando.Parentesco}' no válido.");

        Genero? genero = Enum.TryParse<Genero>(comando.Genero, true, out var g) ? g : null;

        var cliente = await _clientes.ObtenerPorIdAsync(comando.ClienteId, ct);
        if (cliente is null)
            return DomainError.NotFound("Cliente", comando.ClienteId);

        try
        {
            var familiar = cliente.AgregarFamiliar(comando.Nombres, parentesco, comando.Apellidos,
                comando.Telefono, comando.FechaNacimiento, genero, comando.EsDependiente,
                comando.Ocupacion, comando.Observacion);
            familiar.EstablecerCreadoPor(comando.UsuarioId.Trim());
            cliente.EstablecerModificadoPor(comando.UsuarioId.Trim());
            _clientes.Actualizar(cliente);
            await _unitOfWork.GuardarCambiosAsync(ct);
            return familiar.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
