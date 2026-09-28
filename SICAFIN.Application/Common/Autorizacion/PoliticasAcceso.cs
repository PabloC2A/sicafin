namespace SICAFIN.Application.Common.Autorizacion;

/// <summary>
/// Exige que la sesión tenga el permiso indicado (catálogo
/// <see cref="Domain.Seguridad.Permisos"/>) para ejecutar el comando o consulta.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
public sealed class RequierePermisoAttribute(string permiso) : Attribute
{
    public string Permiso { get; } = permiso;
}

/// <summary>
/// Solo exige sesión iniciada, sin permiso específico (p. ej. cambiar la propia
/// clave o marcar avisos leídos). Declara explícitamente la política del comando.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
public sealed class AccesoAutenticadoAttribute : Attribute;

/// <summary>
/// Permite ejecutar sin sesión. Reservado para la autenticación misma.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
public sealed class PermitirAnonimoAttribute : Attribute;
