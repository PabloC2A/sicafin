using SICAFIN.Application.Common;

namespace SICAFIN.Application.Clientes.Consultas;

public sealed record ListarCargosCliente(Guid ClienteId)
    : IConsulta<IReadOnlyList<Dtos.CargoClienteDto>>;
