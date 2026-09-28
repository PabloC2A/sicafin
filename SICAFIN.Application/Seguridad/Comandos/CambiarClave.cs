using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;

namespace SICAFIN.Application.Seguridad.Comandos;

[AccesoAutenticado]
public sealed record CambiarClave(
    Guid UsuarioId,
    string ClaveActualPlana,
    string ClaveNuevaPlana
) : IComando<Guid>;
