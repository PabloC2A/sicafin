using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
namespace SICAFIN.Desktop.ViewModels.Contabilidad;
public sealed partial class BalanceViewModel
{
    [ObservableProperty] private string? _errorConsulta;
    [ObservableProperty] private int? _anioConsultado;
    [ObservableProperty] private int? _mesConsultado;
    public bool HayErrorConsulta => !string.IsNullOrWhiteSpace(ErrorConsulta);
    public bool HayDatos => Balance.Count > 0;
    public bool ConsultaPendiente => AnioConsultado.HasValue && (Anio != AnioConsultado || Mes != MesConsultado);
    public bool MostrarSinDatos => AnioConsultado.HasValue && !IsBusy && !HayErrorConsulta && !HayDatos;
    public bool MostrarResumen => AnioConsultado.HasValue && HayDatos;
    public bool PuedeExportar => HayDatos && !IsBusy && !HayErrorConsulta && !ConsultaPendiente;
    public string PeriodoConsultadoTexto => AnioConsultado.HasValue ? $"Período consultado: {AnioConsultado}-{MesConsultado:D2}" : "Todavía no se ha consultado un período.";
    public string EstadoBalanceTexto => HayDatos ? (BalanceCuadrado ? "Balance cuadrado" : $"Diferencia $ {DiferenciaBalance:N2}") : "Sin datos para comprobar";
    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName is nameof(Anio) or nameof(Mes) or nameof(AnioConsultado) or nameof(MesConsultado) or nameof(ErrorConsulta) or nameof(IsBusy))
            NotificarEstadoConsulta();
    }
    private void NotificarEstadoConsulta()
    {
        foreach (var name in new[] { nameof(HayErrorConsulta), nameof(HayDatos), nameof(ConsultaPendiente), nameof(MostrarSinDatos), nameof(MostrarResumen), nameof(PuedeExportar), nameof(PeriodoConsultadoTexto), nameof(EstadoBalanceTexto) }) OnPropertyChanged(name);
        ExportarExcelCommand.NotifyCanExecuteChanged();
    }
}
