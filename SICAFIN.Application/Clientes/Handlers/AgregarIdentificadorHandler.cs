using SICAFIN.Application.Common;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Clientes;

namespace SICAFIN.Application.Clientes.Handlers;

internal sealed class AgregarIdentificadorHandler
    : IManejadorComando<AgregarIdentificador, Guid>
{
    private readonly IClienteRepositorio _clientes;
    private readonly IUnitOfWork _unitOfWork;

    public AgregarIdentificadorHandler(IClienteRepositorio clientes, IUnitOfWork unitOfWork)
    {
        _clientes = clientes;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(AgregarIdentificador comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");
        if (!Enum.TryParse<TipoDocumento>(comando.TipoDocumento, true, out var tipo))
            return DomainError.Invalid($"Tipo de documento '{comando.TipoDocumento}' no válido.");

        var numero = (comando.Numero ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(numero))
            return DomainError.Invalid("El número de documento es obligatorio.");

        var cliente = await _clientes.ObtenerPorIdAsync(comando.ClienteId, ct);
        if (cliente is null)
            return DomainError.NotFound("Cliente", comando.ClienteId);

        // Unicidad global (Tipo, Numero): unique_identifier_key de Fineract.
        var otro = await _clientes.ObtenerPorIdentificadorAsync(tipo, numero, ct);
        if (otro is not null && otro.Id != cliente.Id)
            return DomainError.Conflict($"Ya existe otro cliente con el identificador '{tipo} {numero}'.");

        try
        {
            var identificador = cliente.AgregarIdentificador(tipo, numero, comando.Descripcion, comando.FechaEmision, comando.FechaVencimiento);
            identificador.EstablecerCreadoPor(comando.UsuarioId.Trim());
            cliente.EstablecerModificadoPor(comando.UsuarioId.Trim());
            _clientes.Actualizar(cliente);
            await _unitOfWork.GuardarCambiosAsync(ct);
            return identificador.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
