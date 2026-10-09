using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Catalogos.Comandos;

/// <summary>
/// Cambia la tarifa de un impuesto (equiv. actualizar un TaxComponent en Fineract): la vigente se cierra el día anterior
/// y la nueva rige desde <see cref="VigenteDesde"/>, que debe ser posterior a hoy porque las tarifas no se retroactivan.
/// Las cuentas contables se heredan de la tarifa vigente salvo que se indiquen otras.
/// </summary>
[RequierePermiso(Permisos.CatalogosGestionar)]
public sealed record CambiarTarifaImpuesto(
    Guid GrupoId,
    string Nombre,
    decimal Porcentaje,
    DateOnly VigenteDesde,
    string UsuarioId,
    string? CuentaDebeCodigo = null,
    string? CuentaHaberCodigo = null) : IComando<Guid>;
