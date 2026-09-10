using SICAFIN.Application.Common;

namespace SICAFIN.Application.Seguridad.Comandos;

public sealed record RegistrarUsuario(
    string Codigo,
    string Nombres,
    string ClavePlana,
    Guid RolId,
    string UsuarioId
) : IComando<Guid>;
