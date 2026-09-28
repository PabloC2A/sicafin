using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Productos.Comandos;

[RequierePermiso(Permisos.CatalogosGestionar)]
public sealed record CrearProductoAporte(
    string Nombre,
    decimal ValorNominal,
    string UsuarioId,
    int MinimoCertificados = 1,
    string? Descripcion = null) : IComando<Guid>;
