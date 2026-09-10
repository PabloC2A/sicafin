using SICAFIN.Application.Common;

namespace SICAFIN.Application.Clientes.Comandos;

public sealed record DesactivarDireccion(Guid ClienteId, Guid DireccionId, string UsuarioId) : IComando<Guid>;
