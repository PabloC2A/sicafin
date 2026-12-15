using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;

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
            var tienePermiso = permisosPermitidos.Any(permiso => TienePermisoOEquivalente(rolesYPermisos, permiso));
            return tieneRol || tienePermiso
                ? Resultado.Exito()
                : Error.Funcional("E-SEG-PERMISO-DENEGADO", mensajeDenegado);
        });
    }

    /// <summary>Exige el rol <c>ADMINISTRADOR_SISTEMA</c> o permiso efectivo de administración institucional.</summary>
    public static PoliticaAutorizacion SoloAdministrador(string mensajeDenegado) =>
        AlgunoDe(mensajeDenegado, ["ADMINISTRADOR_SISTEMA"], [PermisosSistema.AdministrarUsuariosYRoles]);

    /// <summary>
    /// Exige un permiso efectivo vigente en <c>aud_rol_permiso</c> sin acoplar a nombres literales de rol,
    /// bloqueando escritura para el rol <c>AUDITOR</c> y verificando el tope monetario <c>monto_limite</c> cuando aplica.
    /// Soporta equivalencia bidireccional entre nombres ubicuos y códigos históricos durante la migración.
    /// </summary>
    public static PoliticaAutorizacion PermisoEfectivo(
        string permiso,
        string mensajeDenegado,
        bool excluirAuditor = true,
        long? montoCentavos = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(permiso);
        ArgumentException.ThrowIfNullOrWhiteSpace(mensajeDenegado);

        return new PoliticaAutorizacion(rolesYPermisos =>
        {
            if (excluirAuditor && rolesYPermisos.Roles.Contains("AUDITOR", StringComparer.Ordinal))
            {
                return Error.Funcional(
                    "E-SEG-AUDITOR-SOLO-LECTURA",
                    "El rol Auditor tiene acceso exclusivo de solo lectura evaluadora y no puede ejecutar escrituras.");
            }

            var equivalentes = PermisosSistema.ExpandirEquivalentes(permiso);
            var permisoEncontrado = equivalentes.FirstOrDefault(p => rolesYPermisos.Permisos.Contains(p, StringComparer.Ordinal));
            if (permisoEncontrado is null)
            {
                return Error.Funcional("E-SEG-PERMISO-DENEGADO", mensajeDenegado);
            }

            if (montoCentavos is { } monto && monto > 0 && !rolesYPermisos.CumpleMontoLimite(permisoEncontrado, monto))
            {
                return Error.Funcional(
                    "E-SEG-MONTO-LIMITE",
                    $"El importe de la operación supera el límite monetario autorizado para el permiso {permiso}.");
            }

            return Resultado.Exito();
        });
    }

    private static bool TienePermisoOEquivalente(RolesYPermisosUsuario rolesYPermisos, string permiso) =>
        PermisosSistema.ExpandirEquivalentes(permiso)
            .Any(p => rolesYPermisos.Permisos.Contains(p, StringComparer.Ordinal));

    /// <summary>Envuelve un predicado de autorización personalizado.</summary>
    public static PoliticaAutorizacion Personalizada(Func<RolesYPermisosUsuario, Resultado> evaluador)
    {
        ArgumentNullException.ThrowIfNull(evaluador);
        return new PoliticaAutorizacion(evaluador);
    }
}
