using SICAFIN.Application.Common;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Seguridad.Consultas;

[RequierePermiso(Permisos.AdminRoles)]
public sealed record ListarRoles : IConsulta<IReadOnlyList<RolDto>>;
