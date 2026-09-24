using System.Windows.Input;
using SICAFIN.Desktop.Navigation;

namespace SICAFIN.Desktop.ViewModels.Socios;

/// <summary>
/// Formulario que muestra el <see cref="SocioDialogViewModel"/>.
/// </summary>
public enum ModoDialogoSocio
{
    Direccion,
    Familiar,
    Identificador,
    Cargo,
    Oficial,
    CobroCargo,
    ExonerarCargo,
    AnularCargo,
}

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
        ModoDialogoSocio modo,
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
    public ModoDialogoSocio Modo { get; }
    public ICommand ConfirmarCommand { get; }
    public ICommand CancelarCommand { get; }
    public string TextoAceptar { get; }

    public bool EsDireccion => Modo == ModoDialogoSocio.Direccion;
    public bool EsFamiliar => Modo == ModoDialogoSocio.Familiar;
    public bool EsIdentificador => Modo == ModoDialogoSocio.Identificador;
    public bool EsCargo => Modo == ModoDialogoSocio.Cargo;
    public bool EsOficial => Modo == ModoDialogoSocio.Oficial;
    public bool EsCobroCargo => Modo == ModoDialogoSocio.CobroCargo;
    public bool EsExonerarCargo => Modo == ModoDialogoSocio.ExonerarCargo;
    public bool EsAnularCargo => Modo == ModoDialogoSocio.AnularCargo;
}
