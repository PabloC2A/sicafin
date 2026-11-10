using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Application.Productos.Dtos;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Productos.Comandos;

/// <summary>
/// Actualización parcial de un producto de ahorro (<c>update</c> de <c>SavingsProduct</c>): un dato nulo se deja como
/// está. Aplica solo a las cuentas que se abran desde ahora; las existentes conservan lo que copiaron al abrirse. La
/// retención puede actualizarse en la misma operación; los cargos tienen sus propios comandos.
/// </summary>
[RequierePermiso(Permisos.CatalogosGestionar)]
public sealed record ActualizarProductoAhorro(
    Guid ProductoId,
    string UsuarioId,
    string? Nombre = null,
    string? NombreCorto = null,
    string? Descripcion = null,
    decimal? TasaInteresAnual = null,
    decimal? SaldoMinimoApertura = null,
    TerminosAhorroDto? Terminos = null,
    InactividadAhorroDto? Inactividad = null,
    bool? RetieneImpuesto = null,
    bool EliminarDescripcion = false) : IComando<Guid>;
