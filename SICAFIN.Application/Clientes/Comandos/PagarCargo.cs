using SICAFIN.Application.Common;

namespace SICAFIN.Application.Clientes.Comandos;

/// <summary>
/// Cobra un cargo. Si el medio es efectivo, el dinero físico pasa por
/// ventanilla: TurnoId obligatorio y el turno registra la entrada.
/// </summary>
public sealed record PagarCargo(
    Guid CargoClienteId,
    decimal Monto,
    Guid MedioPagoId,
    string UsuarioId,
    Guid? TurnoId = null,
    string? Referencia = null,
    string? Banco = null) : IComando<Guid>;
