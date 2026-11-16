using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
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
    [ObservableProperty] private bool _fechaFamiliarInvalida;
    [ObservableProperty] private bool _fechaEmisionInvalida;
    [ObservableProperty] private bool _fechaVencimientoInvalida;
    [ObservableProperty] private bool _fechaCargoInvalida;

    public IRelayCommand ConfirmarFechasCommand { get; }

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
        var vigente = padre.CapturarContextoFicha();
        ConfirmarFechasCommand = new RelayCommand(
            () => { if (vigente() && !TokenVida.IsCancellationRequested) confirmarCommand.Execute(null); },
            () => vigente() && !TokenVida.IsCancellationRequested && !FechaFamiliarInvalida && !FechaEmisionInvalida && !FechaVencimientoInvalida && !FechaCargoInvalida && confirmarCommand.CanExecute(null));
        ObservarConfirmacion(ConfirmarFechasCommand);
    }

    partial void OnFechaFamiliarInvalidaChanged(bool value) => ConfirmarFechasCommand.NotifyCanExecuteChanged();
    partial void OnFechaEmisionInvalidaChanged(bool value) => ConfirmarFechasCommand.NotifyCanExecuteChanged();
    partial void OnFechaVencimientoInvalidaChanged(bool value) => ConfirmarFechasCommand.NotifyCanExecuteChanged();
    partial void OnFechaCargoInvalidaChanged(bool value) => ConfirmarFechasCommand.NotifyCanExecuteChanged();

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
