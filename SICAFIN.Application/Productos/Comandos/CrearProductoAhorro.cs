using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Application.Productos.Dtos;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Productos.Comandos;

/// <summary>
/// Alta de un producto de ahorro. <see cref="RetieneImpuesto"/> es verdadero por omisión: toda cuenta retenía el
/// impuesto sobre su interés antes de poder configurarlo por producto, así que un producto creado sin indicarlo sigue
/// reteniendo (con <see cref="GrupoImpuestoId"/> o, si falta, con el grupo de retención en la fuente de renta).
/// </summary>
/// <remarks>
/// <see cref="NombreCorto"/> es obligatorio (como <c>shortName</c> de Fineract) aunque vaya al final de la lista para
/// que las llamadas anteriores sigan compilando; sin él, el comando se rechaza. <see cref="Terminos"/> e
/// <see cref="Inactividad"/> toman sus valores por defecto cuando no se envían.
/// </remarks>
[RequierePermiso(Permisos.CatalogosGestionar)]
public sealed record CrearProductoAhorro(
    string Nombre,
    string Tipo,
    decimal TasaInteresAnual,
    string UsuarioId,
    decimal SaldoMinimoApertura = 0,
    int? PlazoMeses = null,
    string? Descripcion = null,
    string? TipoContabilidad = null,
    bool RetieneImpuesto = true,
    Guid? GrupoImpuestoId = null,
    string? NombreCorto = null,
    TerminosAhorroDto? Terminos = null,
    InactividadAhorroDto? Inactividad = null) : IComando<Guid>;
