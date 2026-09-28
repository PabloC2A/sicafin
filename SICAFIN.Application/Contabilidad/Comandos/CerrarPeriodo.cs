using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Contabilidad.Comandos;

[RequierePermiso(Permisos.ContabilidadCerrar)]
public sealed record CerrarPeriodo(int Anio, int Mes, string UsuarioId) : IComando<Guid>;
