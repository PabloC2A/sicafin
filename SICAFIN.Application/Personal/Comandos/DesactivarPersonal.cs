using SICAFIN.Application.Common;

namespace SICAFIN.Application.Personal.Comandos;

public sealed record DesactivarPersonal(Guid PersonalId, string UsuarioId) : IComando<Guid>;
