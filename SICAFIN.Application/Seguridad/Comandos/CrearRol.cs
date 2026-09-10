using SICAFIN.Application.Common;

namespace SICAFIN.Application.Seguridad.Comandos;

public sealed record CrearRol(
    string Nombre,
    string? Descripcion,
    IReadOnlyList<string> Permisos,
    string EjecutadoPor
) : IComando<Guid>;
