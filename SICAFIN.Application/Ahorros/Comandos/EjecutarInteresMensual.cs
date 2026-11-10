using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Ahorros.Comandos;

/// <summary>
/// Corrida nocturna de interés: devenga el día y abona los periodos vencidos de cada cuenta. No recibe días: cada cuenta
/// cuenta desde su último abono y su periodo (mensual, trimestral, aniversario, etc.) lo fija el producto.
/// </summary>
[RequierePermiso(Permisos.ContabilidadRegistrar)]
public sealed record EjecutarInteresMensual(string UsuarioId) : IComando<int>;
