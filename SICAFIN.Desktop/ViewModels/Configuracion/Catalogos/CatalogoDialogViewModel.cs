using System.Windows.Input;
using SICAFIN.Desktop.Navigation;

namespace SICAFIN.Desktop.ViewModels.Configuracion.Catalogos;

/// <summary>
/// Contenedor de los formularios de catálogos (medio de pago, cargo, feriado).
/// La vista muestra un <c>FormDialogShell</c> según <see cref="Modo"/>.
/// </summary>
public sealed partial class CatalogoDialogViewModel : ViewModelBase
{
    public CatalogoDialogViewModel(
        ConfiguracionCatalogosViewModel padre,
        string titulo,
        string subtitulo,
        string modo,
        ICommand confirmarCommand,
        ICommand cancelarCommand,
        string textoAceptar = "Guardar")
    {
        Padre = padre;
        Titulo = titulo;
        Subtitulo = subtitulo;
        Modo = modo;
        ConfirmarCommand = confirmarCommand;
        CancelarCommand = cancelarCommand;
        TextoAceptar = textoAceptar;
    }

    public ConfiguracionCatalogosViewModel Padre { get; }
    public string Titulo { get; }
    public string Subtitulo { get; }
    public string Modo { get; }
    public ICommand ConfirmarCommand { get; }
    public ICommand CancelarCommand { get; }
    public string TextoAceptar { get; }

    public bool EsMedio => Modo == "Medio";
    public bool EsCargo => Modo == "Cargo";
    public bool EsFeriado => Modo == "Feriado";
}
