using System.Windows.Input;
using SICAFIN.Desktop.Navigation;

namespace SICAFIN.Desktop.ViewModels.Personal;

/// <summary>
/// Contenedor del formulario de alta de personal.
/// </summary>
public sealed partial class PersonalDialogViewModel : ViewModelBase
{
    public PersonalDialogViewModel(
        PersonalViewModel padre,
        string titulo,
        string subtitulo,
        ICommand confirmarCommand,
        ICommand cancelarCommand,
        string textoAceptar = "Guardar")
    {
        Padre = padre;
        Titulo = titulo;
        Subtitulo = subtitulo;
        ConfirmarCommand = confirmarCommand;
        CancelarCommand = cancelarCommand;
        TextoAceptar = textoAceptar;
    }

    public PersonalViewModel Padre { get; }
    public string Titulo { get; }
    public string Subtitulo { get; }
    public ICommand ConfirmarCommand { get; }
    public ICommand CancelarCommand { get; }
    public string TextoAceptar { get; }
}
