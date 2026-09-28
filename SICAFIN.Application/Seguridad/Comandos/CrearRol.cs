using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;

namespace SICAFIN.Application.Seguridad.Comandos;

[RequierePermiso(global::SICAFIN.Domain.Seguridad.Permisos.AdminRoles)]
public sealed record CrearRol(
    string Nombre,
    string? Descripcion,
    IReadOnlyList<string> Permisos,
    string EjecutadoPor
) : IComando<Guid>;
