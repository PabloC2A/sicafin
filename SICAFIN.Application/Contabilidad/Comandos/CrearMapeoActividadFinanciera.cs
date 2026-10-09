using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Domain.Contabilidad;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Contabilidad.Comandos;

/// <summary>Cuenta global de una actividad financiera de la organización (equiv. FinancialActivityAccount).</summary>
[RequierePermiso(Permisos.ContabilidadRegistrar)]
public sealed record CrearMapeoActividadFinanciera(
    ActividadFinanciera Actividad,
    string CuentaCodigo,
    string UsuarioId
) : IComando<Guid>;
