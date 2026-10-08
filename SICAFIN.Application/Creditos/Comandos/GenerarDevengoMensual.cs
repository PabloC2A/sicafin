using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Creditos.Comandos;

/// <summary>
/// Proceso DEVENGO-MENSUAL: registra el interés devengado del mes por crédito
/// con producto de devengo (equiv. INTERESDEV del legacy). Idempotente por mes.
/// </summary>
[RequierePermiso(Permisos.ContabilidadRegistrar)]
public sealed record GenerarDevengoMensual(int Anio, int Mes, string UsuarioId) : IComando<int>;
