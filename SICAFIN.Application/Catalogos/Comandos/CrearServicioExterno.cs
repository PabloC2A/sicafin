using SICAFIN.Application.Common;

namespace SICAFIN.Application.Catalogos.Comandos;

public sealed record CrearServicioExterno(
    string Nombre,
    string Tipo,
    string Endpoint,
    string? Parametros,
    string UsuarioId) : IComando<Guid>;
