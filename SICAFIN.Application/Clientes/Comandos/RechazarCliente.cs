using SICAFIN.Application.Common;

namespace SICAFIN.Application.Clientes.Comandos;

/// <summary>
/// Rechaza un cliente en estado Pendiente. El motivo es obligatorio y queda
/// registrado en la auditoría.
/// </summary>
public sealed record RechazarCliente(Guid ClienteId, string UsuarioId, string Motivo) : IComando<Guid>;
