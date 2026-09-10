using SICAFIN.Application.Common;

namespace SICAFIN.Application.Clientes.Comandos;

public sealed record AplicarCargo(
    Guid ClienteId,
    Guid CargoId,
    string UsuarioId,
    DateOnly? FechaVencimiento = null) : IComando<Guid>;
