using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Personal.Comandos;

[RequierePermiso(Permisos.AdminUsuarios)]
public sealed record DesactivarPersonal(Guid PersonalId, string UsuarioId) : IComando<Guid>;
