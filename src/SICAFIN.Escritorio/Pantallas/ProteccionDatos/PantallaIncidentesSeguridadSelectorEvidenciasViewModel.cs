using System.ComponentModel;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Grpc.Core;
using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Presentacion.Paginacion;

namespace SICAFIN.Escritorio.Pantallas;

public sealed class EvidenciaIncidenteOpcion(EvidenciaIncidenteResumen fila)
{
    internal string ArchivoId { get; } = fila.ArchivoId;
    public string Etiqueta { get; } = $"{fila.Referencia} · {FechaVisible.Formatear(fila.RegistradoEn)}";
}

public sealed partial class PantallaIncidentesSeguridadViewModel
{
    private const int TamanoPaginaEvidencias = 8;
    private CancellationTokenSource? _consultaEvidencias;
    private int _versionEvidencias;
    private int _paginaEvidencias = 1;
    private long _totalEvidencias;
    private PaginadorEvidencias? _paginacionEvidencias;

    [ObservableProperty] public partial string BusquedaEvidencias { get; set; } = string.Empty;
    [ObservableProperty] public partial IReadOnlyList<EvidenciaIncidenteOpcion> EvidenciasDisponibles { get; private set; } = [];
    [ObservableProperty] public partial IReadOnlyList<EvidenciaIncidenteOpcion> EvidenciasAgregadas { get; private set; } = [];
    [ObservableProperty] public partial EvidenciaIncidenteOpcion? EvidenciaSeleccionada { get; set; }
    [ObservableProperty] public partial string MensajeEvidencias { get; private set; } = "Busque evidencias propias por referencia o fecha.";
    [ObservableProperty] public partial string ErrorEvidencias { get; private set; } = string.Empty;
    [ObservableProperty] public partial bool CargandoEvidencias { get; private set; }
    public bool PuedeRetrocederEvidencias => !CargandoEvidencias && _paginaEvidencias > 1;
    public bool PuedeAvanzarEvidencias => !CargandoEvidencias && (long)_paginaEvidencias * TamanoPaginaEvidencias < _totalEvidencias;
    public bool HayEvidenciasDisponibles => EvidenciasDisponibles.Count > 0;
    public bool HayErrorEvidencias => !string.IsNullOrEmpty(ErrorEvidencias);
    public bool SinEvidenciasDisponibles => !CargandoEvidencias && !HayErrorEvidencias && !HayEvidenciasDisponibles;
    public IPaginable PaginacionEvidencias => _paginacionEvidencias ??= new PaginadorEvidencias(this);

    partial void OnBusquedaEvidenciasChanged(string value) => InvalidarResultadosEvidencias();

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName == nameof(ModeloFormularioFlotante))
        {
            InvalidarSelectorEvidencias();
        }
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task BuscarEvidenciasAsync(CancellationToken ct) => CargarEvidenciasAsync(1, ct);

    [RelayCommand]
    private Task RetrocederEvidenciasAsync(CancellationToken ct) => PuedeRetrocederEvidencias
        ? CargarEvidenciasAsync(_paginaEvidencias - 1, ct) : Task.CompletedTask;

    [RelayCommand]
    private Task AvanzarEvidenciasAsync(CancellationToken ct) => PuedeAvanzarEvidencias
        ? CargarEvidenciasAsync(_paginaEvidencias + 1, ct) : Task.CompletedTask;

    [RelayCommand]
    private Task IrAPaginaEvidenciasAsync(int pagina, CancellationToken ct) =>
        !CargandoEvidencias && pagina >= 1 && pagina <= CalcularTotalPaginasEvidencias() && pagina != _paginaEvidencias
            ? CargarEvidenciasAsync(pagina, ct)
            : Task.CompletedTask;

    [RelayCommand]
    private void AgregarEvidencia() => AgregarEvidenciaSiValida(EvidenciaSeleccionada);

    [RelayCommand]
    private void AgregarEvidenciaFila(EvidenciaIncidenteOpcion? evidencia)
    {
        EvidenciaSeleccionada = evidencia;
        AgregarEvidenciaSiValida(evidencia);
    }

    private void AgregarEvidenciaSiValida(EvidenciaIncidenteOpcion? evidencia)
    {
        if (!PuedeEscribir || !EsFormularioConEvidencias() || evidencia is null
            || !EvidenciasDisponibles.Contains(evidencia) || EvidenciasAgregadas.Any(e => e.ArchivoId == evidencia.ArchivoId))
        {
            return;
        }
        EvidenciasAgregadas = [.. EvidenciasAgregadas, evidencia];
        ActualizarArchivosElegidos();
    }

    [RelayCommand]
    private void QuitarEvidencia(EvidenciaIncidenteOpcion? evidencia)
    {
        if (!PuedeEscribir || !EsFormularioConEvidencias() || evidencia is null)
        {
            return;
        }
        EvidenciasAgregadas = [.. EvidenciasAgregadas.Where(e => e.ArchivoId != evidencia.ArchivoId)];
        ActualizarArchivosElegidos();
    }

    private int CalcularTotalPaginasEvidencias() =>
        Math.Max(1, (int)(((int)Math.Min(_totalEvidencias, int.MaxValue) + (long)TamanoPaginaEvidencias - 1) / TamanoPaginaEvidencias));

    private bool EsFormularioConEvidencias() => ModeloFormularioFlotante is FormularioRegistrarIncidente
        or FormularioGestionIncidenteSeguridad { Accion: AccionIncidenteSeguridad.Contencion or AccionIncidenteSeguridad.Cierre };

    private void ActualizarArchivosElegidos()
    {
        string ids = string.Join(',', EvidenciasAgregadas.Select(e => e.ArchivoId));
        switch (ModeloFormularioFlotante)
        {
            case FormularioRegistrarIncidente:
                EvidenciasInicialesTexto = ids;
                break;
            case FormularioGestionIncidenteSeguridad { Accion: AccionIncidenteSeguridad.Contencion }:
                EvidenciasContencionTexto = ids;
                break;
            case FormularioGestionIncidenteSeguridad { Accion: AccionIncidenteSeguridad.Cierre }:
                EvidenciasCierreTexto = ids;
                break;
        }
    }

    private async Task CargarEvidenciasAsync(int pagina, CancellationToken ct)
    {
        if (UsuarioActualId is null || !PuedeEscribir || !EsFormularioConEvidencias())
        {
            return;
        }
        InvalidarResultadosEvidencias();
        using var origen = CancellationTokenSource.CreateLinkedTokenSource(ct);
        _consultaEvidencias = origen;
        var consulta = _versionEvidencias;
        var version = VersionSesion;
        ct = origen.Token;
        CargandoEvidencias = true;
        ErrorEvidencias = string.Empty;
        MensajeEvidencias = "Consultando evidencias…";
        NotificarPaginacionEvidencias();
        try
        {
            using var llamada = Cliente.ListarEvidenciasIncidenteAsync(new()
            {
                Busqueda = FechaVisible.AFechaIso(BusquedaEvidencias.Trim()),
                Pagina = pagina,
                TamanoPagina = TamanoPaginaEvidencias,
            }, deadline: Plazo(), cancellationToken: ct);
            var respuesta = await llamada.ResponseAsync;
            if (ct.IsCancellationRequested || consulta != _versionEvidencias || !EsSesionVigente(version))
            {
                return;
            }
            if (!respuesta.Exito)
            {
                ErrorEvidencias = respuesta.Error?.Mensaje ?? "No se pudieron consultar las evidencias.";
                MensajeEvidencias = ErrorEvidencias;
                NotificarErrorSesion(respuesta.Error?.Codigo);
                return;
            }
            EvidenciasDisponibles = [.. respuesta.Filas.Select(fila => new EvidenciaIncidenteOpcion(fila))];
            _totalEvidencias = respuesta.TotalRegistros;
            _paginaEvidencias = _totalEvidencias == 0 ? 1 : Math.Clamp(respuesta.Pagina, 1, CalcularTotalPaginasEvidencias());
            MensajeEvidencias = EvidenciasDisponibles.Count == 0
                ? "No hay evidencias propias que coincidan con la búsqueda."
                : $"Página {_paginaEvidencias} · {_totalEvidencias} evidencias";
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        catch (InvalidOperationException) when (Canal.SesionBloqueada) { }
        catch (ObjectDisposedException)
        {
            if (consulta == _versionEvidencias && EsSesionVigente(version))
            {
                ErrorEvidencias = "La conexión ya no está disponible.";
                MensajeEvidencias = ErrorEvidencias;
            }
        }
        catch (RpcException error) when (!ct.IsCancellationRequested)
        {
            if (consulta == _versionEvidencias && EsSesionVigente(version))
            {
                ErrorEvidencias = "No se pudieron consultar las evidencias. Compruebe la conexión e intente nuevamente.";
                MensajeEvidencias = ErrorEvidencias;
                NotificarErrorSesion(error.Trailers.GetValue("codigo-error"));
            }
        }
        catch (RpcException) when (ct.IsCancellationRequested) { }
        finally
        {
            if (ReferenceEquals(_consultaEvidencias, origen))
            {
                _consultaEvidencias = null;
            }
            if (consulta == _versionEvidencias && EsSesionVigente(version))
            {
                CargandoEvidencias = false;
                NotificarPaginacionEvidencias();
            }
        }
    }

    private void InvalidarSelectorEvidencias()
    {
        BusquedaEvidencias = string.Empty;
        EvidenciasAgregadas = [];
        InvalidarResultadosEvidencias();
    }

    private void InvalidarResultadosEvidencias()
    {
        _versionEvidencias++;
        var anterior = _consultaEvidencias;
        _consultaEvidencias = null;
        anterior?.Cancel();
        EvidenciaSeleccionada = null;
        EvidenciasDisponibles = [];
        _paginaEvidencias = 1;
        _totalEvidencias = 0;
        CargandoEvidencias = false;
        ErrorEvidencias = string.Empty;
        MensajeEvidencias = "Busque evidencias propias por referencia o fecha.";
        NotificarPaginacionEvidencias();
    }

    private void NotificarPaginacionEvidencias()
    {
        OnPropertyChanged(nameof(PuedeRetrocederEvidencias));
        OnPropertyChanged(nameof(PuedeAvanzarEvidencias));
        OnPropertyChanged(nameof(HayEvidenciasDisponibles));
        OnPropertyChanged(nameof(HayErrorEvidencias));
        OnPropertyChanged(nameof(SinEvidenciasDisponibles));
        _paginacionEvidencias?.Notificar();
    }

    private sealed class PaginadorEvidencias(PantallaIncidentesSeguridadViewModel padre) : ObservableObject, IPaginable
    {
        public int PaginaActual => padre._paginaEvidencias;
        public int TotalRegistros => (int)Math.Min(padre._totalEvidencias, int.MaxValue);
        public int TotalPaginas => padre.CalcularTotalPaginasEvidencias();
        public int MostrandoDesde => padre.HayEvidenciasDisponibles ? ((padre._paginaEvidencias - 1) * TamanoPaginaEvidencias) + 1 : 0;
        public int MostrandoHasta => padre.HayEvidenciasDisponibles ? MostrandoDesde + padre.EvidenciasDisponibles.Count - 1 : 0;
        public IEnumerable<int> NumerosPagina
        {
            get
            {
                var fin = Math.Min(TotalPaginas, Math.Max(PaginaActual + 2, 5));
                var inicio = Math.Max(1, fin - 4);
                return Enumerable.Range(inicio, fin - inicio + 1);
            }
        }
        public ICommand PaginaAnteriorCommand => padre.RetrocederEvidenciasCommand;
        public ICommand PaginaSiguienteCommand => padre.AvanzarEvidenciasCommand;
        public ICommand IrAPaginaCommand => padre.IrAPaginaEvidenciasCommand;

        public void Notificar()
        {
            OnPropertyChanged(nameof(PaginaActual));
            OnPropertyChanged(nameof(TotalRegistros));
            OnPropertyChanged(nameof(TotalPaginas));
            OnPropertyChanged(nameof(MostrandoDesde));
            OnPropertyChanged(nameof(MostrandoHasta));
            OnPropertyChanged(nameof(NumerosPagina));
        }
    }
}
