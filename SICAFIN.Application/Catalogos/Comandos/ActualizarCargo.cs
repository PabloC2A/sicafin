using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Catalogos.Comandos;

/// <summary>
/// Actualiza un cargo del catálogo. Cambia lo que se cobra desde ahora: las cuentas que ya lo tienen conservan lo
/// pactado. Un valor nulo deja el dato como está; un texto vacío en la descripción o en la cuenta de ingreso lo borra.
/// El momento y el tipo de cálculo no se cambian (definen qué es el cargo): se crea otro.
/// </summary>
[RequierePermiso(Permisos.CatalogosGestionar)]
public sealed record ActualizarCargo(
    Guid CargoId,
    decimal Monto,
    string UsuarioId,
    string? Descripcion = null,
    string? CuentaIngresoCodigo = null,
    int? MesCobro = null,
    int? DiaCobro = null,
    int? Intervalo = null) : IComando<Guid>;
