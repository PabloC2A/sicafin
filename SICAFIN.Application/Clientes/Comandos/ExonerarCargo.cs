using SICAFIN.Application.Common;

namespace SICAFIN.Application.Clientes.Comandos;

public sealed record ExonerarCargo(
    Guid CargoClienteId,
    decimal Monto,
    string Motivo,
    Guid MedioPagoId,
    string UsuarioId) : IComando<Guid>;
