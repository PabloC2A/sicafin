using System.Windows.Input;
using SICAFIN.Desktop.ViewModels.Dialogs;

namespace SICAFIN.Desktop.ViewModels.Socios;

/// <summary>
/// Formulario que muestra el <see cref="SocioDialogViewModel"/>.
/// </summary>
public enum ModoDialogoSocio
{
    Direccion,
    Familiar,
    VerFamiliar,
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
/// La vista muestra un <c>FormDialogShell</c> con el formulario según <see cref="ModoDialogoSocio"/>.
/// </summary>
public sealed partial class SocioDialogViewModel : DialogContenedorBase<SocioFichaViewModel, ModoDialogoSocio>
{
    public SocioDialogViewModel(
        SocioFichaViewModel padre,
        string titulo,
        string subtitulo,
        ModoDialogoSocio modo,
        ICommand confirmarCommand,
        ICommand cancelarCommand,
        string textoAceptar = "Guardar")
        : base(padre, titulo, subtitulo, modo, confirmarCommand, cancelarCommand, textoAceptar)
    {
    }

    public bool EsDireccion => Es(ModoDialogoSocio.Direccion);
    public bool EsFamiliar => Es(ModoDialogoSocio.Familiar);
    public bool EsVerFamiliar => Es(ModoDialogoSocio.VerFamiliar);

    /// <summary>El formulario de familiar sirve para editar y para ver.</summary>
    public bool EsFormaFamiliar => EsFamiliar || EsVerFamiliar;
    public bool EsIdentificador => Es(ModoDialogoSocio.Identificador);
    public bool EsCargo => Es(ModoDialogoSocio.Cargo);
    public bool EsOficial => Es(ModoDialogoSocio.Oficial);
    public bool EsCobroCargo => Es(ModoDialogoSocio.CobroCargo);
    public bool EsExonerarCargo => Es(ModoDialogoSocio.ExonerarCargo);
    public bool EsAnularCargo => Es(ModoDialogoSocio.AnularCargo);
}
