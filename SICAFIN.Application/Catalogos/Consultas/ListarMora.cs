using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Application.Catalogos.Consultas;

[RequierePermiso(Permisos.CatalogosConsultar)]
public sealed record ListarCanastasMora : IConsulta<IReadOnlyList<Dtos.CanastaMoraDto>>;

[RequierePermiso(Permisos.CatalogosConsultar)]
public sealed record ListarRangosMora : IConsulta<IReadOnlyList<Dtos.RangoMoraDto>>;
