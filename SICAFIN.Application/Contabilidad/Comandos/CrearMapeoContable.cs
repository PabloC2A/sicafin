using SICAFIN.Application.Common;

namespace SICAFIN.Application.Contabilidad.Comandos;

public sealed record CrearMapeoContable(
    Guid ProductoId,
    string Operacion,
    string CuentaDebeCodigo,
    string CuentaHaberCodigo,
    string? Descripcion,
    string UsuarioId
) : IComando<Guid>;
