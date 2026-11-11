using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Application.Contabilidad.Comandos;

public sealed record CuentaRolContable(string Rol, string CuentaCodigo);

[RequierePermiso(Permisos.ContabilidadRegistrar)]
public sealed record GuardarMapeosContablesProducto(
    Guid ProductoId, string Tipo, IReadOnlyList<CuentaRolContable> Cuentas, string UsuarioId) : IComando<Guid>;
