using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Shell;
using SICAFIN.Domain.Seguridad;
namespace SICAFIN.Desktop.ViewModels.Creditos;
public sealed partial class CreditoCobranzaViewModel
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HayErrorCarga))]
    private string? _errorCarga;
    public bool HayErrorCarga => !string.IsNullOrWhiteSpace(ErrorCarga);
    public bool PuedeEditar => Credito is not null && !IsBusy && !HayErrorCarga;
    private bool TienePermisoCobro => PermisosPorRuta.PuedeNavegar(Rutas.CobroCredito, _sesion.Tiene);
    public bool PuedeRegistrarCobro => PuedeEditar && !_requiereRecarga && TienePermisoCobro && Credito?.PuedeCobrarse == true;
    public bool MostrarFormularioCobro => !MostrarRecibo && Credito?.PuedeCobrarse == true && TienePermisoCobro;
    public bool MostrarCobroNoDisponible => Credito is not null && !IsBusy && !MostrarRecibo && !MostrarFormularioCobro;
    public string MensajeCobroNoDisponible => Credito?.PuedeCobrarse == true
        ? "Su rol no puede registrar cobros."
        : MostrarReembolso || MostrarReversion
            ? "El estado del crédito no permite registrar cobros. Puede revisar los ajustes disponibles."
            : "El estado del crédito no permite registrar cobros ni hay ajustes disponibles para su rol.";
    public bool MostrarReembolso => HaySaldoAFavor && AjustesCobranzaCredito.PuedeRevisar(Credito, _sesion);
    public bool MostrarReversion => HayUltimoPagoReversible && AjustesCobranzaCredito.PuedeRevisar(Credito, _sesion);
    public bool PuedeNavegarACaja => _sesion.Tiene(Permisos.AhorrosOperar);
    public bool MostrarSinCredito => Credito is null && !IsBusy && !HayErrorCarga;

    private void NotificarAccionesDisponibles()
    {
        OnPropertyChanged(nameof(PuedeRegistrarCobro));
        OnPropertyChanged(nameof(MostrarFormularioCobro));
        OnPropertyChanged(nameof(MostrarCobroNoDisponible));
        OnPropertyChanged(nameof(MensajeCobroNoDisponible));
        OnPropertyChanged(nameof(MostrarReembolso));
        OnPropertyChanged(nameof(MostrarReversion));
        OnPropertyChanged(nameof(PuedeNavegarACaja));
        IrATurnoCommand.NotifyCanExecuteChanged();
        ElegirCreditoCommand.NotifyCanExecuteChanged();
        ConfirmarCobroCommand.NotifyCanExecuteChanged();
        ReversarCommand.NotifyCanExecuteChanged();
        ReembolsarFavorCommand.NotifyCanExecuteChanged();
    }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName == nameof(TurnoActivo)) OnPropertyChanged(nameof(NecesitaTurno));
        if (e.PropertyName is nameof(Credito) or nameof(IsBusy) or nameof(HayErrorCarga))
        {
            OnPropertyChanged(nameof(MostrarCabeceraCredito));
            OnPropertyChanged(nameof(MostrarSinCredito));
            OnPropertyChanged(nameof(PuedeEditar));
            NotificarAccionesDisponibles();
        }
    }
}
