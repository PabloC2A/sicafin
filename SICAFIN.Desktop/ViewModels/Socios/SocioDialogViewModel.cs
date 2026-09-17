using System.Windows.Input;
using SICAFIN.Desktop.Navigation;

namespace SICAFIN.Desktop.ViewModels.Socios;

/// <summary>
/// Contenedor de los formularios de ficha (dirección, familiar,
/// identificador, cargo, oficial, cobro/exoneración/anulación de cargo).
/// La vista muestra un <c>FormDialogShell</c> con el formulario según <see cref="Modo"/>.
/// </summary>
public sealed partial class SocioDialogViewModel : ViewModelBase
{
    public SocioDialogViewModel(
        SocioFichaViewModel padre,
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

    public SocioFichaViewModel Padre { get; }
    public string Titulo { get; }
    public string Subtitulo { get; }
    public string Modo { get; }
    public ICommand ConfirmarCommand { get; }
    public ICommand CancelarCommand { get; }
    public string TextoAceptar { get; }

    public bool EsDireccion => Modo == "Direccion";
    public bool EsFamiliar => Modo == "Familiar";
    public bool EsIdentificador => Modo == "Identificador";
    public bool EsCargo => Modo == "Cargo";
    public bool EsOficial => Modo == "Oficial";
    public bool EsCobroCargo => Modo == "CobroCargo";
    public bool EsExonerarCargo => Modo == "ExonerarCargo";
    public bool EsAnularCargo => Modo == "AnularCargo";
}
