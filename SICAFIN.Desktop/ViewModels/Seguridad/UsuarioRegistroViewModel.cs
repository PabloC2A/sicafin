using SICAFIN.Desktop.ViewModels.Dialogs;
namespace SICAFIN.Desktop.ViewModels.Seguridad;
public sealed class UsuarioRegistroViewModel : DialogContenedorBase<UsuariosViewModel>
{
    public UsuarioRegistroViewModel(UsuariosViewModel padre)
        : base(padre, "Registrar nuevo usuario", "Complete los campos obligatorios.", padre.RegistrarCommand, padre.AlternarFormularioCommand) { }

    protected override void AlDesactivar() => Padre.LimpiarRegistro();
}
