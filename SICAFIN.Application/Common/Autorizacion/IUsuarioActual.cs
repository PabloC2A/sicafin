namespace SICAFIN.Application.Common.Autorizacion;

/// <summary>
/// Identidad autenticada que ejecuta el caso de uso. La implementa la capa de
/// presentación (sesión de ventanilla) y la consumen los pipeline behaviors:
/// es la única fuente confiable de "quién" para autorización y auditoría.
/// </summary>
public interface IUsuarioActual
{
    bool Autenticado { get; }

    /// <summary>Código de usuario de la sesión (vacío si no hay sesión).</summary>
    string Codigo { get; }

    bool Tiene(string permiso);
}

/// <summary>
/// Implementación por defecto sin sesión: todo caso de uso protegido se rechaza.
/// La presentación la reemplaza registrando su propia <see cref="IUsuarioActual"/>.
/// </summary>
public sealed class UsuarioNoAutenticado : IUsuarioActual
{
    public bool Autenticado => false;
    public string Codigo => string.Empty;
    public bool Tiene(string permiso) => false;
}
