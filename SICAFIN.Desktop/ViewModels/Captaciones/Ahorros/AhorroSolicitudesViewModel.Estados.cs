using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using SICAFIN.Desktop.Presentation.Pagination;

namespace SICAFIN.Desktop.ViewModels.Captaciones.Ahorros;

public sealed record FiltroSolicitudAhorro(string Nombre, string? Estado);

public sealed partial class AhorroSolicitudesViewModel
{
    private bool _consultaCargada;
    private bool _mediosCargados;
    private string? _estadoConsultado;
    public IReadOnlyList<FiltroSolicitudAhorro> Filtros { get; } =
    [new("En trámite", null), new("Por aprobar", "PendienteAprobacion"), new("Aprobadas", "Aprobada"),
     new("Rechazadas", "Rechazada"), new("Retiradas", "Desistida")];

    [ObservableProperty] private FiltroSolicitudAhorro _filtroSeleccionado = new("En trámite", null);
    [ObservableProperty] private string _busqueda = string.Empty;
    [ObservableProperty] private string _errorCarga = string.Empty;
    [ObservableProperty] private string _errorCatalogos = string.Empty;
    [ObservableProperty] private string _errorOperacion = string.Empty;
    public PaginadorLista<SolicitudAhorroFila> Paginador { get; } = new(8);
    public bool HayErrorCarga => !string.IsNullOrWhiteSpace(ErrorCarga);
    public bool HayErrorCatalogos => !string.IsNullOrWhiteSpace(ErrorCatalogos);
    public bool HayErrorOperacion => !string.IsNullOrWhiteSpace(ErrorOperacion);
    public bool FiltroPendiente => _consultaCargada && _estadoConsultado != FiltroSeleccionado.Estado;
    public bool PuedeUsarBandeja => _consultaCargada && !IsBusy && !HayErrorCarga && !FiltroPendiente;
    public bool MostrarVacio => _consultaCargada && !IsBusy && !HayErrorCarga && Paginador.Vacio;
    public bool RequiereReferencia => DepositoInicial is > 0 && MedioPagoSeleccionado is { EsEfectivo: false };
    public string ContextoConsulta => !_consultaCargada ? "Consulte las solicitudes para comenzar."
        : $"Consulta cargada: {Filtros.First(f => f.Estado == _estadoConsultado).Nombre}.";

    partial void OnFiltroSeleccionadoChanged(FiltroSolicitudAhorro value)
    {
        SolicitudSeleccionada = null;
        NotificarEstadoBandeja();
    }

    partial void OnBusquedaChanged(string value) => FiltrarLista(true);

    private void FiltrarLista(bool reiniciar = false)
    {
        var texto = Busqueda.Trim();
        var filas = Solicitudes.Where(f => texto.Length == 0
            || f.Cuenta.NumeroCuenta.Contains(texto, StringComparison.OrdinalIgnoreCase)
            || f.Titular.Contains(texto, StringComparison.OrdinalIgnoreCase)
            || f.Producto.Contains(texto, StringComparison.OrdinalIgnoreCase));
        if (reiniciar) Paginador.RefrescarFuente(filas); else Paginador.EstablecerFuente(filas);
        OnPropertyChanged(nameof(MostrarVacio));
    }

    private void NotificarEstadoBandeja()
    {
        OnPropertyChanged(nameof(HayErrorCarga));
        OnPropertyChanged(nameof(HayErrorCatalogos));
        OnPropertyChanged(nameof(HayErrorOperacion));
        OnPropertyChanged(nameof(FiltroPendiente));
        OnPropertyChanged(nameof(PuedeUsarBandeja));
        OnPropertyChanged(nameof(MostrarVacio));
        OnPropertyChanged(nameof(ContextoConsulta));
        ActivarSolicitudCommand.NotifyCanExecuteChanged();
    }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName is nameof(IsBusy) or nameof(ErrorCarga) or nameof(ErrorCatalogos) or nameof(ErrorOperacion) or nameof(TurnoActivo))
            NotificarEstadoBandeja();
    }
}
