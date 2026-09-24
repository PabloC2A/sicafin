using System.Windows.Input;
using SICAFIN.Desktop.Navigation;

namespace SICAFIN.Desktop.ViewModels.Configuracion.Catalogos;

/// <summary>
/// Formulario que muestra el <see cref="CatalogoDialogViewModel"/>.
/// </summary>
public enum ModoDialogoCatalogo
{
    Medio,
    Cargo,
    Feriado,
}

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
        ModoDialogoCatalogo modo,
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
    public ModoDialogoCatalogo Modo { get; }
    public ICommand ConfirmarCommand { get; }
    public ICommand CancelarCommand { get; }
    public string TextoAceptar { get; }

    public bool EsMedio => Modo == ModoDialogoCatalogo.Medio;
    public bool EsCargo => Modo == ModoDialogoCatalogo.Cargo;
    public bool EsFeriado => Modo == ModoDialogoCatalogo.Feriado;
}
