using SICAFIN.Application.Common;

namespace SICAFIN.Application.Clientes.Comandos;

/// <summary>
/// Reactiva un cliente suspendido. Reemplaza al antiguo ActivarCliente genérico.
/// </summary>
public sealed record ReactivarCliente(Guid ClienteId, string UsuarioId, string? Motivo = null) : IComando<Guid>;
