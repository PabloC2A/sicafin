using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Contabilidad.Comandos;

/// <summary>Cambia la cuenta de una actividad financiera ya configurada. Solo afecta a operaciones futuras.</summary>
[RequierePermiso(Permisos.ContabilidadRegistrar)]
public sealed record ActualizarMapeoActividadFinanciera(
    Guid MapeoId,
    string CuentaCodigo,
    string UsuarioId
) : IComando<Guid>;
