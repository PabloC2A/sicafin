using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Catalogos.Comandos;

[RequierePermiso(Permisos.CatalogosGestionar)]
public sealed record DefinirParametroProceso(
    Guid ProcesoId,
    string Nombre,
    string Valor,
    string? Descripcion,
    string UsuarioId) : IComando<Guid>;
