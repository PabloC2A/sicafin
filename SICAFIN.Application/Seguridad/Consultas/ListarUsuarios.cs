using SICAFIN.Application.Common;
using SICAFIN.Application.Seguridad.Dtos;

namespace SICAFIN.Application.Seguridad.Consultas;

public sealed record ListarUsuarios : IConsulta<IReadOnlyList<UsuarioDto>>;
