using SICAFIN.Application.Common;

namespace SICAFIN.Application.Contabilidad.Comandos;

public sealed record CrearCuentaContable(
    string Codigo,
    string Nombre,
    bool Posteable,
    string UsuarioId
) : IComando<Guid>;
