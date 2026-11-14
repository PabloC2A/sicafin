using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Application.Catalogos.Comandos;

[RequierePermiso(Permisos.ContabilidadRegistrar)]
public sealed record EjecutarProcesoProgramado(Guid ProcesoId, string UsuarioId) : IComando<bool>;
