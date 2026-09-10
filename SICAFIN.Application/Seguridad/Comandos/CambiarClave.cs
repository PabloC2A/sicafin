using SICAFIN.Application.Common;

namespace SICAFIN.Application.Seguridad.Comandos;

public sealed record CambiarClave(
    Guid UsuarioId,
    string ClaveActualPlana,
    string ClaveNuevaPlana
) : IComando<Guid>;
