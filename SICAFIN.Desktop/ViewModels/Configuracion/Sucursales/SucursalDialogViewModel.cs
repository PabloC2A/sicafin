using System.Windows.Input;
using SICAFIN.Desktop.ViewModels.Dialogs;

namespace SICAFIN.Desktop.ViewModels.Configuracion.Sucursales;

/// <summary>
/// Formulario que muestra el <see cref="SucursalDialogViewModel"/>.
/// </summary>
public enum ModoDialogoSucursal
{
    Crear,
    Jerarquia,
}

/// <summary>
/// Contenedor de los formularios de sucursales (crear y cambiar jerarquía).
/// La vista muestra un <c>FormDialogShell</c> según <see cref="ModoDialogoSucursal"/>.
/// </summary>
public sealed partial class SucursalDialogViewModel : DialogContenedorBase<SucursalesViewModel, ModoDialogoSucursal>
{
    public SucursalDialogViewModel(
        SucursalesViewModel padre,
        string titulo,
        string subtitulo,
        ModoDialogoSucursal modo,
        ICommand confirmarCommand,
        ICommand cancelarCommand,
        string textoAceptar = "Guardar")
        : base(padre, titulo, subtitulo, modo, confirmarCommand, cancelarCommand, textoAceptar)
    {
    }

    public bool EsCrear => Es(ModoDialogoSucursal.Crear);
    public bool EsJerarquia => Es(ModoDialogoSucursal.Jerarquia);
}
