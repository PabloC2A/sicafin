using SICAFIN.Application.Common;

namespace SICAFIN.Application.Contabilidad.Comandos;

public sealed record RegistrarCierreContable(
    Guid SucursalId,
    DateOnly FechaCierre,
    string UsuarioId,
    string? Comentario = null) : IComando<Guid>;
