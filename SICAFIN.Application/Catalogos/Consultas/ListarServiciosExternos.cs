using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Catalogos.Consultas;

[RequierePermiso(Permisos.CatalogosGestionar)]
public sealed record ListarServiciosExternos(bool SoloHabilitados = false) : IConsulta<IReadOnlyList<Dtos.ServicioExternoDto>>;
