using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Clientes.Comandos;

[RequierePermiso(Permisos.CatalogosGestionar)]
public sealed record CrearSucursal(
    string Nombre,
    string Codigo,
    string UsuarioId,
    string? Calle = null,
    string? NumeroCalle = null,
    string? Ciudad = null,
    string? Provincia = null,
    Guid? PadreId = null
) : IComando<Guid>;
