using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Catalogos.Comandos;

[RequierePermiso(Permisos.CatalogosGestionar)]
public sealed record ActualizarProcesoProgramado(
    Guid ProcesoId,
    string ExpresionCron,
    DateTime? ProximaEjecucion,
    bool Activo,
    string UsuarioId) : IComando<Guid>;
