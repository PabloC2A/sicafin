using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Productos.Comandos;

[RequierePermiso(Permisos.CatalogosGestionar)]
public sealed record CrearProductoAhorro(
    string Nombre,
    string Tipo,
    decimal TasaInteresAnual,
    string UsuarioId,
    decimal SaldoMinimoApertura = 0,
    int? PlazoMeses = null,
    string? Descripcion = null) : IComando<Guid>;
