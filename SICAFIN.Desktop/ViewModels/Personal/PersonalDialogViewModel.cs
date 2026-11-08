using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Desktop.ViewModels.Dialogs;

namespace SICAFIN.Desktop.ViewModels.Personal;

/// <summary>
/// Contenedor del formulario de alta de personal.
/// </summary>
public sealed partial class PersonalDialogViewModel : DialogContenedorBase<PersonalViewModel>
{
    [ObservableProperty] private bool _fechaIngresoInvalida;
    public IRelayCommand ConfirmarFechasCommand { get; }
    partial void OnFechaIngresoInvalidaChanged(bool value) => ConfirmarFechasCommand.NotifyCanExecuteChanged();
    public PersonalDialogViewModel(
        PersonalViewModel padre,
        string titulo,
        string subtitulo,
        ICommand confirmarCommand,
        ICommand cancelarCommand,
        string textoAceptar = "Guardar")
        : base(padre, titulo, subtitulo, confirmarCommand, cancelarCommand, textoAceptar)
    {
        ConfirmarFechasCommand = new RelayCommand(() => confirmarCommand.Execute(null),
            () => !FechaIngresoInvalida && confirmarCommand.CanExecute(null));
        confirmarCommand.CanExecuteChanged += (_, _) => ConfirmarFechasCommand.NotifyCanExecuteChanged();
    }
}
