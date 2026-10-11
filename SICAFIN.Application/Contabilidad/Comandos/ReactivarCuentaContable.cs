using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Contabilidad.Comandos;

/// <summary>Vuelve a activar una cuenta desactivada (<c>disabled = false</c> de Fineract).</summary>
[RequierePermiso(Permisos.ContabilidadRegistrar)]
public sealed record ReactivarCuentaContable(string Codigo, string EjecutadoPor) : IComando<Guid>;
