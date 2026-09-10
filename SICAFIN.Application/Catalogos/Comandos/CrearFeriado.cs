using SICAFIN.Application.Common;

namespace SICAFIN.Application.Catalogos.Comandos;

public sealed record CrearFeriado(
    string Nombre,
    DateOnly Desde,
    DateOnly Hasta,
    string UsuarioId,
    DateOnly? TrasladaVencimientoA = null,
    string? Descripcion = null) : IComando<Guid>;
