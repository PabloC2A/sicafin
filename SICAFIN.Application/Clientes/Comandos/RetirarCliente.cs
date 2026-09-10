using SICAFIN.Application.Common;

namespace SICAFIN.Application.Clientes.Comandos;

/// <summary>
/// Marca un cliente activo o suspendido como retirado (baja a su solicitud).
/// </summary>
public sealed record RetirarCliente(Guid ClienteId, string UsuarioId, string? Motivo = null) : IComando<Guid>;
