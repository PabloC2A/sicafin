using SICAFIN.Application.Common;

namespace SICAFIN.Application.Catalogos.Comandos;

public sealed record QuitarPropiedadServicio(Guid ServicioId, string Clave, string UsuarioId) : IComando<Guid>;
