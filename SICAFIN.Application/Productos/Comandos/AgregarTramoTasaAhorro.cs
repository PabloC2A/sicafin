using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Productos.Comandos;

/// <summary>
/// Agrega una banda de tasa por saldo al producto de ahorro (equiv. TASA_AHO del legacy).
/// </summary>
[RequierePermiso(Permisos.CatalogosGestionar)]
public sealed record AgregarTramoTasaAhorro(
    Guid ProductoId,
    decimal Desde,
    decimal? Hasta,
    decimal Tasa,
    string UsuarioId) : IComando<Guid>;
