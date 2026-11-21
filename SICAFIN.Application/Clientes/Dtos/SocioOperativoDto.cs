using SICAFIN.Domain.Clientes;

namespace SICAFIN.Application.Clientes.Dtos;

public sealed record SocioOperativoDto(Guid Id, string NumeroCliente, string NumeroDocumento, string NombreCompleto, string Estado)
{
    public string Iniciales { get; init; } = string.Empty;
    public bool EstaActivo => Estado == nameof(EstadoCliente.Activo);
}
