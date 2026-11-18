using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Application.Catalogos.Consultas;

[RequierePermiso(Permisos.CatalogosConsultar)]
public sealed record ListarGruposImpuestos(bool SoloActivos = false) : IConsulta<IReadOnlyList<Dtos.GrupoImpuestoDto>>;
