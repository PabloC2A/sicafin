using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Catalogos.Comandos;

[RequierePermiso(Permisos.CatalogosGestionar)]
public sealed record CrearServicioExterno(
    string Nombre,
    string Tipo,
    string Endpoint,
    string? Parametros,
    string UsuarioId) : IComando<Guid>;
