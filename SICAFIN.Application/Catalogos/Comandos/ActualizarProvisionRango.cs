using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Catalogos.Comandos;

[RequierePermiso(Permisos.CatalogosGestionar)]
public sealed record ActualizarProvisionRango(Guid RangoId, decimal ProvisionPorcentaje, string UsuarioId) : IComando<Guid>;
