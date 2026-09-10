using SICAFIN.Application.Common;

namespace SICAFIN.Application.Catalogos.Comandos;

public sealed record DefinirParametroProceso(
    Guid ProcesoId,
    string Nombre,
    string Valor,
    string? Descripcion,
    string UsuarioId) : IComando<Guid>;
