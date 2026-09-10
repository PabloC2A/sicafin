using SICAFIN.Application.Common;

namespace SICAFIN.Application.Catalogos.Comandos;

public sealed record CrearCanastaMora(string Codigo, string Nombre, int Orden, string? Descripcion, string UsuarioId) : IComando<Guid>;
