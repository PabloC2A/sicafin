using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Aportes.Comandos;

[RequierePermiso(Permisos.ContabilidadRegistrar)]
public sealed record DistribuirExcedentes(int Ejercicio, decimal MontoTotal, string UsuarioId)
    : IComando<int>;

[RequierePermiso(Permisos.ContabilidadRegistrar)]
public sealed record PagarDividendo(
    Guid CuentaId, Guid MedioPagoId, string UsuarioId, Guid? TurnoId = null)
    : IComando<decimal>;
