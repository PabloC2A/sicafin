using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Creditos.Comandos;

/// <summary>
/// Lleva la provisión de cada crédito a su base en riesgo del día (la fecha es la de negocio). Se corre cada noche; si ya
/// quedó al día, no asienta nada.
/// </summary>
[RequierePermiso(Permisos.ContabilidadRegistrar)]
public sealed record GenerarProvisionDiaria(string UsuarioId) : IComando<int>;
