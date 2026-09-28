using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Catalogos.Comandos;

[RequierePermiso(Permisos.ContabilidadRegistrar)]
public sealed record RegistrarEjecucionProceso(Guid ProcesoId, string? Parametros, string UsuarioId) : IComando<Guid>;
