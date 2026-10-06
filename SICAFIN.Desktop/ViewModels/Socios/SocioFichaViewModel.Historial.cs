using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Application.Clientes.Consultas;
namespace SICAFIN.Desktop.ViewModels.Socios;
public sealed record ActividadSocioFila(string Titulo,string FechaUsuario,string Resultado,string Detalle);
public sealed partial class SocioFichaViewModel
{
    [ObservableProperty] private DateTime? _historialDesde;
    [ObservableProperty] private DateTime? _historialHasta;
    [ObservableProperty] private string? _errorHistorial;
    private bool _verTodoHistorial;
    public bool MostrarPaginacionHistorial => !_verTodoHistorial;
    private int _paginaHistorial=1;
    private int _totalHistorial;
    private bool _cargandoHistorial;
    public bool PuedeConsultarHistorial => !_cargandoHistorial;
    public ObservableCollection<ActividadSocioFila> ActividadSocio { get; } = [];
    public bool HayHistorialAnterior => !_cargandoHistorial && _paginaHistorial>1;
    public bool HayHistorialSiguiente => !_cargandoHistorial && _paginaHistorial*8<_totalHistorial;
    public string ResumenPaginaHistorial => $"Página {_paginaHistorial} · {_totalHistorial} registros";
    partial void OnSelectedTabIndexChanged(int value) { if(value==6) _=CargarHistorialAsync(); }
    [RelayCommand] private async Task ConsultarHistorialAsync() { _verTodoHistorial=false; _paginaHistorial=1; await CargarHistorialAsync(); }
    [RelayCommand] private async Task TodoHistorialAsync() { _verTodoHistorial=true;_paginaHistorial=1;HistorialDesde=null;HistorialHasta=null;await CargarHistorialAsync(); }
    [RelayCommand] private async Task LimpiarHistorialAsync() { HistorialDesde=null;HistorialHasta=null;await ConsultarHistorialAsync(); }
    [RelayCommand] private async Task HistorialAnteriorAsync() { if(HayHistorialAnterior){_paginaHistorial--;await CargarHistorialAsync();} }
    [RelayCommand] private async Task HistorialSiguienteAsync() { if(HayHistorialSiguiente){_paginaHistorial++;await CargarHistorialAsync();} }
    private async Task CargarHistorialAsync()
    {
        if(Detalle is null || _cargandoHistorial) return;
        var socio=Detalle.Id;var token=TokenVida;_cargandoHistorial=true;ErrorHistorial=null;NotificarHistorial();
        try
        {
            var r=await _mediador.Send(new ConsultarActividadSocio(socio,HistorialDesde?.Date.ToUniversalTime(),HistorialHasta?.Date.AddDays(1).ToUniversalTime(),_paginaHistorial, _verTodoHistorial ? null : 8),token);
            if(token.IsCancellationRequested || Detalle?.Id!=socio)return;
            ActividadSocio.Clear();
            if(!r.EsExitoso){ErrorHistorial="No se pudo consultar el historial. Revise las fechas y vuelva a intentar.";return;}
            _totalHistorial=r.Valor.Total;
            foreach(var h in r.Valor.Items) ActividadSocio.Add(new(Regex.Replace(h.Accion,"([a-z])([A-Z])","$1 $2"),DateTime.SpecifyKind(h.Fecha,DateTimeKind.Utc).ToLocalTime().ToString("dd/MM/yyyy HH:mm",CultureInfo.CurrentCulture)+" · "+h.Usuario,h.Resultado,h.Detalle));
            if(_totalHistorial==0)ErrorHistorial="No hay actividad en el rango seleccionado.";
        }
        catch(OperationCanceledException){}
        catch(Exception ex){ErrorHistorial="No se pudo consultar el historial.";_navigationStore.RegistrarErrorInesperado(ex,"Historial del socio");}
        finally{_cargandoHistorial=false;NotificarHistorial();}
    }
    private void NotificarHistorial(){OnPropertyChanged(nameof(PuedeConsultarHistorial));OnPropertyChanged(nameof(MostrarPaginacionHistorial));OnPropertyChanged(nameof(HayHistorialAnterior));OnPropertyChanged(nameof(HayHistorialSiguiente));OnPropertyChanged(nameof(ResumenPaginaHistorial));}
}
