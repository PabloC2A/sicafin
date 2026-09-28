using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Contabilidad.Comandos;

[RequierePermiso(Permisos.ContabilidadRegistrar)]
public sealed record CrearCuentaContable(
    string Codigo,
    string Nombre,
    bool Posteable,
    string UsuarioId
) : IComando<Guid>;
