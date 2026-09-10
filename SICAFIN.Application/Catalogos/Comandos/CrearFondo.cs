using SICAFIN.Application.Common;

namespace SICAFIN.Application.Catalogos.Comandos;

public sealed record CrearFondo(string Nombre, string? Descripcion, string UsuarioId) : IComando<Guid>;
