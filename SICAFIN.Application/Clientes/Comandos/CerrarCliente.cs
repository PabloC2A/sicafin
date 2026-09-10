using SICAFIN.Application.Common;

namespace SICAFIN.Application.Clientes.Comandos;

/// <summary>
/// Cierra un cliente activo. Reemplaza al antiguo DesactivarCliente genérico.
/// </summary>
public sealed record CerrarCliente(Guid ClienteId, string UsuarioId, string? Motivo = null) : IComando<Guid>;
