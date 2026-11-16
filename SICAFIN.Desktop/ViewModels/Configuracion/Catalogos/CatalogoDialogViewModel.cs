using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Desktop.Controls.Dialogs;
using SICAFIN.Desktop.ViewModels.Dialogs;

namespace SICAFIN.Desktop.ViewModels.Configuracion.Catalogos;

/// <summary>
/// Formulario que muestra el <see cref="CatalogoDialogViewModel"/>.
/// </summary>
public enum ModoDialogoCatalogo
{
    Medio,
    Cargo,
    Feriado,
    Proceso,
    CanastaMora,
    RangoMora,
    Moneda,
    Fondo,
    GrupoImpuesto,
    TarifaImpuesto,
    ServicioExterno,
    PropiedadServicio,
    ParametroProceso,
    ConfiguracionGeneral,
}

/// <summary>
/// Contenedor de los formularios de catálogos (medio de pago, cargo, feriado).
/// La vista muestra un <c>FormDialogShell</c> según <see cref="ModoDialogoCatalogo"/>.
/// </summary>
public sealed partial class CatalogoDialogViewModel : DialogContenedorBase<ConfiguracionCatalogosViewModel, ModoDialogoCatalogo>, IDrawerDialog
{
    [ObservableProperty] private bool _desdeInvalida;
    [ObservableProperty] private bool _hastaInvalida;
    [ObservableProperty] private bool _ejecucionInvalida;
    [ObservableProperty] private bool _vigenteDesdeInvalida;
    [ObservableProperty] private bool _vigenteHastaInvalida;
    public IRelayCommand ConfirmarFechasCommand { get; }
    partial void OnDesdeInvalidaChanged(bool value) => ConfirmarFechasCommand.NotifyCanExecuteChanged();
    partial void OnHastaInvalidaChanged(bool value) => ConfirmarFechasCommand.NotifyCanExecuteChanged();
    partial void OnEjecucionInvalidaChanged(bool value) => ConfirmarFechasCommand.NotifyCanExecuteChanged();
    partial void OnVigenteDesdeInvalidaChanged(bool value) => ConfirmarFechasCommand.NotifyCanExecuteChanged();
    partial void OnVigenteHastaInvalidaChanged(bool value) => ConfirmarFechasCommand.NotifyCanExecuteChanged();
    public CatalogoDialogViewModel(
        ConfiguracionCatalogosViewModel padre,
        string titulo,
        string subtitulo,
        ModoDialogoCatalogo modo,
        ICommand confirmarCommand,
        ICommand cancelarCommand,
        string textoAceptar = "Guardar")
        : base(padre, titulo, subtitulo, modo, confirmarCommand, cancelarCommand, textoAceptar)
    {
        ConfirmarFechasCommand = new RelayCommand(() => confirmarCommand.Execute(null),
            () => !DesdeInvalida && !HastaInvalida && !EjecucionInvalida && !VigenteDesdeInvalida && !VigenteHastaInvalida && confirmarCommand.CanExecute(null));
        ObservarConfirmacion(ConfirmarFechasCommand);
    }

    protected override void AlDesactivar()
    {
        base.AlDesactivar();
        if (EsPropiedadServicio) Padre.LimpiarPropiedadServicioSensible();
    }

    public bool UseDrawer => Modo is ModoDialogoCatalogo.Cargo
        or ModoDialogoCatalogo.TarifaImpuesto
        or ModoDialogoCatalogo.ParametroProceso;

    public bool EsMedio => Es(ModoDialogoCatalogo.Medio);
    public bool EsCargo => Es(ModoDialogoCatalogo.Cargo);
    public bool EsFeriado => Es(ModoDialogoCatalogo.Feriado);
    public bool EsProceso => Es(ModoDialogoCatalogo.Proceso);
    public bool EsCanastaMora => Es(ModoDialogoCatalogo.CanastaMora);
    public bool EsRangoMora => Es(ModoDialogoCatalogo.RangoMora);
    public bool EsMoneda => Es(ModoDialogoCatalogo.Moneda);
    public bool EsFondo => Es(ModoDialogoCatalogo.Fondo);
    public bool EsGrupoImpuesto => Es(ModoDialogoCatalogo.GrupoImpuesto);
    public bool EsTarifaImpuesto => Es(ModoDialogoCatalogo.TarifaImpuesto);
    public bool EsServicioExterno => Es(ModoDialogoCatalogo.ServicioExterno);
    public bool EsPropiedadServicio => Es(ModoDialogoCatalogo.PropiedadServicio);
    public bool EsParametroProceso => Es(ModoDialogoCatalogo.ParametroProceso);
    public bool EsConfiguracionGeneral => Es(ModoDialogoCatalogo.ConfiguracionGeneral);
}
