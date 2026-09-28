using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Catalogos.Comandos;

[RequierePermiso(Permisos.CatalogosGestionar)]
public sealed record CrearFeriado(
    string Nombre,
    DateOnly Desde,
    DateOnly Hasta,
    string UsuarioId,
    DateOnly? TrasladaVencimientoA = null,
    string? Descripcion = null) : IComando<Guid>;
