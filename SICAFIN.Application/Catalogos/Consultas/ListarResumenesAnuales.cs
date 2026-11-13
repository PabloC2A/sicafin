using SICAFIN.Application.Common;

namespace SICAFIN.Application.Catalogos.Consultas;

[SICAFIN.Application.Common.Autorizacion.RequierePermiso(SICAFIN.Domain.Seguridad.Permisos.ContabilidadConsultar)]
public sealed record ListarResumenesAnuales(int Anio) : IConsulta<IReadOnlyList<Dtos.ResumenAnualDto>>;
