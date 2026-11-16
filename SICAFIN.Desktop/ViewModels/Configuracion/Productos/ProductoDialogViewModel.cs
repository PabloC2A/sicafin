using System.Windows.Input;
using SICAFIN.Desktop.Controls.Dialogs;
using SICAFIN.Desktop.ViewModels.Dialogs;

namespace SICAFIN.Desktop.ViewModels.Configuracion.Productos;

/// <summary>
/// Formulario que muestra el <see cref="ProductoDialogViewModel"/>.
/// </summary>
public enum ModoDialogoProducto
{
    Credito,
    Ahorro,
    Aporte,
}

/// <summary>
/// Contenedor de los formularios de productos (crédito, ahorro, aporte).
/// La vista muestra un <c>FormDialogShell</c> según <see cref="ModoDialogoProducto"/>.
/// </summary>
public sealed partial class ProductoDialogViewModel : DialogContenedorBase<ProductosViewModel, ModoDialogoProducto>, IDrawerDialog
{
    public ProductoDialogViewModel(
        ProductosViewModel padre,
        string titulo,
        string subtitulo,
        ModoDialogoProducto modo,
        ICommand confirmarCommand,
        ICommand cancelarCommand,
        string textoAceptar = "Guardar")
        : base(padre, titulo, subtitulo, modo, confirmarCommand, cancelarCommand, textoAceptar)
    {
    }

    private SICAFIN.Desktop.Presentation.Lifecycle.ViewModelBase Editor => Modo switch
    {
        ModoDialogoProducto.Credito => Padre.EditorCredito,
        ModoDialogoProducto.Ahorro => Padre.EditorAhorro,
        _ => Padre.EditorAporte
    };

    protected override void AlActivar() => Editor.Activar();
    protected override void AlDesactivar() => Editor.Desactivar();

    public bool UseDrawer => EsAhorro;

    public bool EsCredito => Es(ModoDialogoProducto.Credito);
    public bool EsAhorro => Es(ModoDialogoProducto.Ahorro);
    public bool EsAporte => Es(ModoDialogoProducto.Aporte);
}
