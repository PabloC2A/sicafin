using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Seguridad.Comandos;

[RequierePermiso(Permisos.AdminUsuarios)]
public sealed record RegistrarUsuario(
    string Codigo,
    string Nombres,
    string ClavePlana,
    Guid RolId,
    string UsuarioId
) : IComando<Guid>;
