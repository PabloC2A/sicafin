using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Productos.Consultas;

/// <summary>
/// Productos de ahorro, crédito y aporte que todavía no están habilitados, con los roles contables que les faltan para
/// poder habilitarse. Es lo que debe avisar la pantalla antes del cierre del día: un producto sin habilitar no opera, y
/// uno habilitado al que le falta una cuenta detiene el cierre nocturno.
/// No incluye los que una persona desactivó a propósito (<c>Estado = Desactivado</c>): esos no están pendientes de nada.
/// </summary>
[RequierePermiso(Permisos.CatalogosConsultar)]
public sealed record ListarProductosPendientesDeHabilitar
    : IConsulta<IReadOnlyList<Dtos.ProductoPendienteDto>>;
