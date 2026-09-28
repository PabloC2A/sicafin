using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Seguridad.Comandos;

[RequierePermiso(Permisos.AdminUsuarios)]
public sealed record DesbloquearUsuario(Guid UsuarioId, string EjecutadoPor) : IComando<Guid>;
