using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Dominio.Comun;

namespace SICAFIN.Aplicacion.Comun;

/// <summary>
/// Política declarativa de autorización RBAC evaluable tanto en consultas de solo lectura
/// como en comandos transaccionales sin acoplar servicios a la lectura directa de roles/permisos.
/// </summary>
public sealed class PoliticaAutorizacion
{
    private readonly Func<RolesYPermisosUsuario, Resultado> _evaluador;

    private PoliticaAutorizacion(Func<RolesYPermisosUsuario, Resultado> evaluador) => _evaluador = evaluador;

    /// <summary>Evalúa la política frente a los roles y permisos vigentes del actor.</summary>
    public Resultado Evaluar(RolesYPermisosUsuario rolesYPermisos)
    {
        ArgumentNullException.ThrowIfNull(rolesYPermisos);
        return _evaluador(rolesYPermisos);
    }

    /// <summary>Exige al menos uno de los roles o permisos indicados.</summary>
    public static PoliticaAutorizacion AlgunoDe(
        string mensajeDenegado,
        IReadOnlyList<string> rolesPermitidos,
        IReadOnlyList<string> permisosPermitidos,
        bool excluirSoloAuditor = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(mensajeDenegado);
        ArgumentNullException.ThrowIfNull(rolesPermitidos);
        ArgumentNullException.ThrowIfNull(permisosPermitidos);

        return new PoliticaAutorizacion(rolesYPermisos =>
        {
            var esAdministrador = rolesYPermisos.Roles.Contains("ADMINISTRADOR_SISTEMA", StringComparer.Ordinal);
            if (excluirSoloAuditor
                && !esAdministrador
                && rolesYPermisos.Roles.Contains("AUDITOR", StringComparer.Ordinal))
            {
                return Error.Funcional("E-SEG-PERMISO-DENEGADO", mensajeDenegado);
            }

            var tieneRol = rolesPermitidos.Any(rol => rolesYPermisos.Roles.Contains(rol, StringComparer.Ordinal));
            var tienePermiso = permisosPermitidos.Any(permiso => rolesYPermisos.Permisos.Contains(permiso, StringComparer.Ordinal));
            return tieneRol || tienePermiso
                ? Resultado.Exito()
                : Error.Funcional("E-SEG-PERMISO-DENEGADO", mensajeDenegado);
        });
    }

    /// <summary>Exige el rol <c>ADMINISTRADOR_SISTEMA</c>.</summary>
    public static PoliticaAutorizacion SoloAdministrador(string mensajeDenegado) =>
        AlgunoDe(mensajeDenegado, ["ADMINISTRADOR_SISTEMA"], []);

    /// <summary>Envuelve un predicado de autorización personalizado.</summary>
    public static PoliticaAutorizacion Personalizada(Func<RolesYPermisosUsuario, Resultado> evaluador)
    {
        ArgumentNullException.ThrowIfNull(evaluador);
        return new PoliticaAutorizacion(evaluador);
    }
}
