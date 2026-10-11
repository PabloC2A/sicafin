using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Contabilidad.Comandos;

/// <param name="PermiteAsientoManual">
/// Si la cuenta admite asientos manuales (<c>manualEntriesAllowed</c> de Fineract). Se apaga en las cuentas que mueven
/// las operaciones para que un asiento a mano no descuadre el libro frente a las libretas.
/// </param>
[RequierePermiso(Permisos.ContabilidadRegistrar)]
public sealed record CrearCuentaContable(
    string Codigo,
    string Nombre,
    bool Posteable,
    string UsuarioId,
    bool PermiteAsientoManual = true
) : IComando<Guid>;
