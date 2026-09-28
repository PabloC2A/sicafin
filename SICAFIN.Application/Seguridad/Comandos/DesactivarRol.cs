using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Seguridad.Comandos;

[RequierePermiso(Permisos.AdminRoles)]
public sealed record DesactivarRol(Guid RolId, string EjecutadoPor) : IComando<Guid>;
