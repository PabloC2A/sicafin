using SICAFIN.Application.Common;

namespace SICAFIN.Application.Clientes.Comandos;

/// <summary>
/// Asigna o reasigna el encargado del cliente (OficialId null = sin encargado).
/// </summary>
public sealed record AsignarOficialCliente(Guid ClienteId, Guid? OficialId, string UsuarioId) : IComando<Guid>;
