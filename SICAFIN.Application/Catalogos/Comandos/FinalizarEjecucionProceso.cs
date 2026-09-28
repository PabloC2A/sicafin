using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Catalogos.Comandos;

[RequierePermiso(Permisos.ContabilidadRegistrar)]
public sealed record FinalizarEjecucionProceso(Guid EjecucionId, bool Ok, string? Error, string UsuarioId) : IComando<Guid>;
