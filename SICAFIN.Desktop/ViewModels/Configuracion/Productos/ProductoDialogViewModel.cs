using System.Windows.Input;
using SICAFIN.Desktop.Navigation;

namespace SICAFIN.Desktop.ViewModels.Configuracion.Productos;

/// <summary>
/// Contenedor de los formularios de productos (crédito, ahorro, aporte).
/// La vista muestra un <c>FormDialogShell</c> según <see cref="Modo"/>.
/// </summary>
public sealed partial class ProductoDialogViewModel : ViewModelBase
{
    public ProductoDialogViewModel(
        ProductosViewModel padre,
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

    public ProductosViewModel Padre { get; }
    public string Titulo { get; }
    public string Subtitulo { get; }
    public string Modo { get; }
    public ICommand ConfirmarCommand { get; }
    public ICommand CancelarCommand { get; }
    public string TextoAceptar { get; }

    public bool EsCredito => Modo == "Credito";
    public bool EsAhorro => Modo == "Ahorro";
    public bool EsAporte => Modo == "Aporte";
}
