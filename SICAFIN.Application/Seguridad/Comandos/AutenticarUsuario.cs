using SICAFIN.Application.Common;
using SICAFIN.Application.Seguridad.Dtos;

namespace SICAFIN.Application.Seguridad.Comandos;

/// <summary>
/// Autentica un usuario. A diferencia de otros comandos, devuelve la sesión
/// (o error) en lugar del Id: el llamador no está autenticado todavía.
/// </summary>
public sealed record AutenticarUsuario(
    string Codigo,
    string ClavePlana
) : IComando<SesionDto>;
