using SICAFIN.Application.Common;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Application.Common.Autorizacion;

namespace SICAFIN.Application.Seguridad.Comandos;

/// <summary>
/// Autentica un usuario. A diferencia de otros comandos, devuelve la sesión
/// (o error) en lugar del Id: el llamador no está autenticado todavía.
/// </summary>
[PermitirAnonimo]
public sealed record AutenticarUsuario(
    string Codigo,
    string ClavePlana
) : IComando<SesionDto>;
