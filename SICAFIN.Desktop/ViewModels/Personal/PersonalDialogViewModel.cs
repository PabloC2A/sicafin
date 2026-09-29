using System.Windows.Input;
using SICAFIN.Desktop.ViewModels.Dialogs;

namespace SICAFIN.Desktop.ViewModels.Personal;

/// <summary>
/// Contenedor del formulario de alta de personal.
/// </summary>
public sealed partial class PersonalDialogViewModel : DialogContenedorBase<PersonalViewModel>
{
    public PersonalDialogViewModel(
        PersonalViewModel padre,
        string titulo,
        string subtitulo,
        ICommand confirmarCommand,
        ICommand cancelarCommand,
        string textoAceptar = "Guardar")
        : base(padre, titulo, subtitulo, confirmarCommand, cancelarCommand, textoAceptar)
    {
    }
}
