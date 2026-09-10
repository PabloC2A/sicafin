using SICAFIN.Application.Common;

namespace SICAFIN.Application.Catalogos.Comandos;

public sealed record DesactivarCargo(Guid CargoId, string UsuarioId) : IComando<Guid>;
