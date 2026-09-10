using SICAFIN.Application.Common;

namespace SICAFIN.Application.Catalogos.Comandos;

public sealed record QuitarParametroProceso(Guid ProcesoId, string Nombre, string UsuarioId) : IComando<Guid>;
