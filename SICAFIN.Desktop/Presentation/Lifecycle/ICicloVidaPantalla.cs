namespace SICAFIN.Desktop.Presentation.Lifecycle;

/// <summary>
/// Ciclo de vida de una pantalla o modal gobernado por <see cref="Services.NavigationStore"/>:
/// <see cref="Activar"/> al mostrarse y <see cref="Desactivar"/> al reemplazarse o cerrar
/// sesión, lo que cancela sus cargas pendientes (sin trabajo huérfano tras navegar).
/// </summary>
public interface ICicloVidaPantalla
{
    void Activar();

    void Desactivar();
}
