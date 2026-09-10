using SICAFIN.Application.Common;

namespace SICAFIN.Application.Catalogos.Comandos;

public sealed record DefinirPropiedadServicio(
    Guid ServicioId,
    string Clave,
    string Valor,
    bool EsSecreto,
    string UsuarioId) : IComando<Guid>;
