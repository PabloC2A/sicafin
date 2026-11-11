using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Application.Seguridad.Consultas;

[RequierePermiso(Permisos.AdminUsuarios)]
public sealed record ListarRolesAsignables : IConsulta<IReadOnlyList<RolAsignableDto>>;
