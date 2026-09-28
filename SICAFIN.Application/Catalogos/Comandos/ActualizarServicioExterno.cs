using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Catalogos.Comandos;

[RequierePermiso(Permisos.CatalogosGestionar)]
public sealed record ActualizarServicioExterno(
    Guid ServicioId,
    string Endpoint,
    string? Parametros,
    bool Habilitado,
    string UsuarioId) : IComando<Guid>;
