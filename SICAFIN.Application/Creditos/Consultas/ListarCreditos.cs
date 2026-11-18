using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Application.Creditos.Consultas;

[RequierePermiso(Permisos.CreditosConsultar)]
public sealed record ListarCreditos(Guid ClienteId)
    : IConsulta<IReadOnlyList<Dtos.CreditoDto>>;
