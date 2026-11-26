namespace SICAFIN.Escritorio.Navegacion;

/// <summary>
/// Contrato común de cada pantalla descubierta en el menú principal del escritorio (U-01 CA-12).
/// </summary>
public interface IPantalla
{
    /// <summary>Título visible de la pantalla en el menú y cabecera.</summary>
    string Titulo { get; }

    /// <summary>Nombre del módulo funcional al que pertenece (por ejemplo <c>Ventanilla</c>).</summary>
    string Modulo { get; }

    /// <summary>Permisos requeridos para habilitar la pantalla al usuario autenticado.</summary>
    IReadOnlyList<string> Permisos { get; }
}
