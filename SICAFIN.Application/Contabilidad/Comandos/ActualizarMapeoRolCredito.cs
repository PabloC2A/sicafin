using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Contabilidad.Comandos;

/// <summary>
/// Cambia la cuenta de un rol de crédito ya configurado. Solo afecta a operaciones futuras: los asientos ya publicados
/// conservan las cuentas con que se registraron.
/// </summary>
[RequierePermiso(Permisos.ContabilidadRegistrar)]
public sealed record ActualizarMapeoRolCredito(
    Guid MapeoId,
    string CuentaCodigo,
    string UsuarioId
) : IComando<Guid>;
