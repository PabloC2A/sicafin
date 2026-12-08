using System.Windows.Input;

namespace SICAFIN.Escritorio.Controles.Dialogos;

/// <summary>
/// Contrato uniforme para pantallas que abren formularios de creación o edición en modal centrado o panel lateral sobre la carcasa.
/// </summary>
public interface IPantallaConFormularioFlotante
{
    /// <summary>Indica si el velo modal o panel lateral de la pantalla está visible.</summary>
    bool MostrarFormularioFlotante { get; }

    /// <summary>Indica si el formulario se presenta como panel lateral anclado a la derecha (<c>true</c>) o modal centrado (<c>false</c>).</summary>
    bool FormularioFlotanteEsLateral { get; }

    /// <summary>Ancho preferido cuando se presenta como modal centrado.</summary>
    double AnchoFormularioFlotante { get; }

    /// <summary>Vista-modelo o marcador tipado resuelto por <c>DataTemplate</c> dentro del diálogo.</summary>
    object? ModeloFormularioFlotante { get; }

    /// <summary>Cierra el formulario flotante activo cuando no hay una operación en curso.</summary>
    ICommand CerrarFormularioFlotanteCommand { get; }
}
