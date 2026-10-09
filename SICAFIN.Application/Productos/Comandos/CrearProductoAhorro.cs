using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Productos.Comandos;

/// <summary>
/// Alta de un producto de ahorro. <see cref="RetieneImpuesto"/> es verdadero por omisión: toda cuenta retenía el
/// impuesto sobre su interés antes de poder configurarlo por producto, así que un producto creado sin indicarlo sigue
/// reteniendo (con <see cref="GrupoImpuestoId"/> o, si falta, con el grupo de retención en la fuente de renta).
/// </summary>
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
    Guid? GrupoImpuestoId = null) : IComando<Guid>;
