using SICAFIN.Application.Common;

namespace SICAFIN.Application.Clientes.Comandos;

/// <summary>
/// Aprueba un cliente en estado Pendiente. El usuario que aprueba queda
/// registrado en la auditoría (vendrá de la sesión cuando exista Seguridad).
/// </summary>
public sealed record AprobarCliente(Guid ClienteId, string UsuarioId) : IComando<Guid>;
