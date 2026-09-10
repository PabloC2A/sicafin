using SICAFIN.Application.Common;

namespace SICAFIN.Application.Clientes.Comandos;

public sealed record DesactivarIdentificador(Guid ClienteId, Guid IdentificadorId, string UsuarioId) : IComando<Guid>;
