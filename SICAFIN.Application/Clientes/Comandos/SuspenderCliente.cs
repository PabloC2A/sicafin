using SICAFIN.Application.Common;

namespace SICAFIN.Application.Clientes.Comandos;

/// <summary>
/// Suspende temporalmente un cliente activo.
/// </summary>
public sealed record SuspenderCliente(Guid ClienteId, string UsuarioId, string? Motivo = null) : IComando<Guid>;
