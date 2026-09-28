using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Catalogos.Comandos;

[RequierePermiso(Permisos.CatalogosGestionar)]
public sealed record CrearRangoMora(
    string Codigo,
    string Nombre,
    int? DiasDesde,
    int? DiasHasta,
    decimal ProvisionPorcentaje,
    Guid CanastaId,
    string UsuarioId) : IComando<Guid>;
