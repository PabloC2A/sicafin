namespace SICAFIN.Escritorio.Navegacion;

/// <summary>
/// Contrato común de cada pantalla descubierta en el menú principal del escritorio.
///</summary>
public interface IPantalla
{
    /// <summary>Título visible de la pantalla en el menú y cabecera.</summary>
    string Titulo { get; }

    /// <summary>Nombre del módulo funcional al que pertenece (por ejemplo <c>Ventanilla</c>).</summary>
    string Modulo { get; }

    /// <summary>Permisos requeridos para habilitar la pantalla al usuario autenticado.</summary>
    IReadOnlyList<string> Permisos { get; }

    /// <summary>Indica que esta pantalla es el acceso principal de su sección.</summary>
    bool EsAccesoPrincipalDeSeccion => false;
}
