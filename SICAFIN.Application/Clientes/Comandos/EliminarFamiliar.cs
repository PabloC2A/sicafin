using SICAFIN.Application.Common;

namespace SICAFIN.Application.Clientes.Comandos;

public sealed record EliminarFamiliar(Guid ClienteId, Guid FamiliarId, string UsuarioId) : IComando<Guid>;
