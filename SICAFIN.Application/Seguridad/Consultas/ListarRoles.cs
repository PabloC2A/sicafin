using SICAFIN.Application.Common;
using SICAFIN.Application.Seguridad.Dtos;

namespace SICAFIN.Application.Seguridad.Consultas;

public sealed record ListarRoles : IConsulta<IReadOnlyList<RolDto>>;
