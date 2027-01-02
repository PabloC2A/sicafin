using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Grpc.Core;
using SICAFIN.Contratos.Contabilidad;
using SICAFIN.Escritorio.Presentacion.Paginacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

public sealed partial class PantallaAsientosContablesViewModel : IPaginable
{
    private const int TamanoPaginaAsientos = 8;
    private readonly DebouncerConsulta _debounceAsientos;
    private CancellationTokenSource? _consultaAsientos;
    private bool _reiniciandoFiltros;

    /// <summary>Modelo para la tabla y la navegación remota de sus páginas.</summary>
    public PantallaAsientosContablesViewModel PaginadorAsientos => this;

    /// <summary>Estados contables disponibles para filtrar los comprobantes.</summary>
    public IReadOnlyList<OpcionTipoAsiento> EstadosAsientos { get; } =
    [
        new("", "Todos los estados"),
        new("BORRADOR", "Borrador"),
        new("APROBADO", "Contabilizado"),
        new("ANULADO", "Anulado"),
    ];

    [ObservableProperty] public partial string PeriodoFiltro { get; set; } = string.Empty;
    [ObservableProperty] public partial string FechaDesdeFiltro { get; set; } = string.Empty;
    [ObservableProperty] public partial string FechaHastaFiltro { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionTipoAsiento? EstadoSeleccionado { get; set; }
    [ObservableProperty] public partial bool CargandoAsientos { get; private set; }
    [ObservableProperty] public partial string ErrorAsientos { get; private set; } = string.Empty;
    [ObservableProperty] public partial bool MostrarAsientosVacios { get; private set; }

    /// <inheritdoc />
    public int PaginaActual { get; private set; } = 1;
    /// <inheritdoc />
    public int TotalRegistros { get; private set; }
    /// <inheritdoc />
    public int TotalPaginas => ContarPaginas(TotalRegistros);
    /// <inheritdoc />
    public int MostrandoDesde => Vacio ? 0 : ((PaginaActual - 1) * TamanoPaginaAsientos) + 1;
    /// <inheritdoc />
    public int MostrandoHasta => Vacio ? 0 : MostrandoDesde + Elementos.Count - 1;
    /// <inheritdoc />
    public IEnumerable<int> NumerosPagina
    {
        get
        {
            var fin = Math.Min(TotalPaginas, Math.Max(PaginaActual + 2, 5));
            var inicio = Math.Max(1, fin - 4);
            return Enumerable.Range(inicio, fin - inicio + 1);
        }
    }

    /// <summary>Filas de la página actual del servidor.</summary>
    public IReadOnlyList<FilaAsientoSesionTabla> Elementos { get; private set; } = [];
    /// <summary>Indica si no se muestran filas.</summary>
    public bool Vacio => Elementos.Count == 0;

    internal Task CargaActual { get; private set; } = Task.CompletedTask;

    ICommand IPaginable.PaginaAnteriorCommand => PaginaAnteriorCommand;
    ICommand IPaginable.PaginaSiguienteCommand => PaginaSiguienteCommand;
    ICommand IPaginable.IrAPaginaCommand => IrAPaginaCommand;

    partial void OnTextoBusquedaChanged(string value) => ProgramarConsultaAsientos();
    partial void OnPeriodoFiltroChanged(string value) => ProgramarConsultaAsientos();
    partial void OnFechaDesdeFiltroChanged(string value) => ProgramarConsultaAsientos();
    partial void OnFechaHastaFiltroChanged(string value) => ProgramarConsultaAsientos();
    partial void OnEstadoSeleccionadoChanged(OpcionTipoAsiento? value) => ProgramarConsultaAsientos();

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task BuscarAsientosAsync(CancellationToken cancellationToken) =>
        IniciarConsultaAsientosAsync(1, cancellationToken);

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task LimpiarBusquedaAsientosAsync(CancellationToken cancellationToken)
    {
        ReiniciarFiltrosAsientos();
        return IniciarConsultaAsientosAsync(1, cancellationToken);
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task RecargarAsientosAsync(CancellationToken cancellationToken) =>
        IniciarConsultaAsientosAsync(PaginaActual, cancellationToken);

    [RelayCommand]
    private Task PaginaAnteriorAsync(CancellationToken cancellationToken) =>
        IrAPaginaAsync(PaginaActual - 1, cancellationToken);

    [RelayCommand]
    private Task PaginaSiguienteAsync(CancellationToken cancellationToken) =>
        IrAPaginaAsync(PaginaActual + 1, cancellationToken);

    [RelayCommand]
    private Task IrAPaginaAsync(int pagina, CancellationToken cancellationToken) =>
        !CargandoAsientos && pagina >= 1 && pagina <= TotalPaginas && pagina != PaginaActual
            ? IniciarConsultaAsientosAsync(pagina, cancellationToken)
            : Task.CompletedTask;

    private void ProgramarConsultaAsientos()
    {
        if (_reiniciandoFiltros || !PuedeConsultarAsientos())
        {
            return;
        }

        CancelarConsultaAsientos();
        MostrarAsientosVacios = false;
        ErrorAsientos = string.Empty;
        EstablecerPaginaAsientos(1, 0, []);
        _debounceAsientos.Programar(() => IniciarConsultaAsientosAsync(1));
    }

    private bool PuedeConsultarAsientos() =>
        UsuarioActualId is not null && (PuedeAsientoManual || PuedeCorregirAsiento) && EsSesionVigente(VersionSesion);

    private void ReiniciarFiltrosAsientos()
    {
        _reiniciandoFiltros = true;
        try
        {
            TextoBusqueda = PeriodoFiltro = FechaDesdeFiltro = FechaHastaFiltro = string.Empty;
            EstadoSeleccionado = EstadosAsientos[0];
        }
        finally
        {
            _reiniciandoFiltros = false;
        }
    }

    private Task IniciarConsultaAsientosAsync(int pagina, CancellationToken cancellationToken = default)
    {
        _debounceAsientos.Cancelar();
        CancelarConsultaAsientos();
        return CargaActual = PuedeConsultarAsientos() ? ConsultarAsientosAsync(pagina, cancellationToken) : Task.CompletedTask;
    }

    private async Task ConsultarAsientosAsync(int pagina, CancellationToken cancellationToken)
    {
        if (!FormatosOperativos.TryParseFechaIsoOpcional(FechaDesdeFiltro, out var fechaDesde)
            || !FormatosOperativos.TryParseFechaIsoOpcional(FechaHastaFiltro, out var fechaHasta))
        {
            ErrorAsientos = "Ingrese fechas válidas en formato DD/MM/AAAA.";
            MostrarAsientosVacios = false;
            return;
        }

        using var origen = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _consultaAsientos = origen;
        var version = VersionSesion;
        CargandoAsientos = true;
        MostrarAsientosVacios = false;
        ErrorAsientos = string.Empty;
        var solicitud = new ListarAsientosContablesSolicitud
        {
            Busqueda = TextoBusqueda.Trim(),
            Estado = EstadoSeleccionado?.Codigo ?? string.Empty,
            Periodo = PeriodoFiltro.Trim(),
            FechaDesde = fechaDesde,
            FechaHasta = fechaHasta,
            Pagina = pagina,
            TamanoPagina = TamanoPaginaAsientos,
        };

        try
        {
            var respuesta = await ObtenerPaginaAsientosAsync(solicitud, origen.Token);
            if (!EsConsultaVigente())
            {
                return;
            }

            if (respuesta.Exito && respuesta.Filas.Count == 0 && respuesta.TotalRegistros > 0 && pagina > 1)
            {
                solicitud.Pagina = ContarPaginas(respuesta.TotalRegistros);
                respuesta = await ObtenerPaginaAsientosAsync(solicitud, origen.Token);
                if (!EsConsultaVigente())
                {
                    return;
                }
            }

            if (!respuesta.Exito)
            {
                ErrorAsientos = respuesta.Error?.Mensaje ?? "No se pudieron consultar los asientos contables.";
                NotificarErrorSesion(respuesta.Error?.Codigo);
                return;
            }

            EstablecerPaginaAsientos(respuesta.Pagina, respuesta.TotalRegistros, [.. respuesta.Filas.Select(static f =>
                new FilaAsientoSesionTabla(f.AsientoId, f.Numero, f.Fecha, f.Tipo, f.Estado,
                    FormatosOperativos.FormatearDolares(f.TotalDebeCentavos),
                    FormatosOperativos.FormatearDolares(f.TotalHaberCentavos),
                    f.Periodo, f.Glosa, f.Origen, f.PuedeAprobar, f.PuedeRechazar, f.PuedeRevertir, f.PuedeAprobarReverso))]);
            MostrarAsientosVacios = Vacio;
        }
        catch (OperationCanceledException) when (origen.IsCancellationRequested)
        {
        }
        catch (InvalidOperationException) when (Canal.SesionBloqueada)
        {
        }
        catch (RpcException ex) when (!origen.IsCancellationRequested)
        {
            if (EsConsultaVigente())
            {
                ErrorAsientos = "No se pudieron consultar los asientos contables. Intente recargar.";
                NotificarErrorSesion(ex.Trailers.GetValue("codigo-error"));
            }
        }
        catch (RpcException) when (origen.IsCancellationRequested)
        {
        }
        catch (ObjectDisposedException)
        {
            if (EsConsultaVigente())
            {
                ErrorAsientos = "La conexión ya no está disponible.";
            }
        }
        finally
        {
            if (ReferenceEquals(_consultaAsientos, origen))
            {
                _consultaAsientos = null;
                CargandoAsientos = false;
            }
        }

        bool EsConsultaVigente() =>
            ReferenceEquals(_consultaAsientos, origen) && !origen.IsCancellationRequested && EsSesionVigente(version);
    }

    private async Task<ListarAsientosContablesRespuesta> ObtenerPaginaAsientosAsync(
        ListarAsientosContablesSolicitud solicitud, CancellationToken cancellationToken)
    {
        using var llamada = Canal.ClienteConSesionFijada<ServicioContabilidadYCierre.ServicioContabilidadYCierreClient>()
            .ListarAsientosContablesAsync(solicitud, deadline: Plazo(), cancellationToken: cancellationToken);
        return await llamada.ResponseAsync;
    }

    private void CancelarConsultaAsientos()
    {
        var anterior = _consultaAsientos;
        _consultaAsientos = null;
        anterior?.Cancel();
        CargandoAsientos = false;
    }

    private static int ContarPaginas(long total) =>
        Math.Max(1, (int)((Math.Min(total, int.MaxValue) + TamanoPaginaAsientos - 1) / TamanoPaginaAsientos));

    internal void RefrescarFuente(IReadOnlyList<FilaAsientoSesionTabla> filas) => EstablecerPaginaAsientos(1, filas.Count, filas);

    private void EstablecerPaginaAsientos(int pagina, long total, IReadOnlyList<FilaAsientoSesionTabla> filas)
    {
        PaginaActual = Math.Max(1, pagina);
        TotalRegistros = (int)Math.Min(total, int.MaxValue);
        Elementos = filas;
        OnPropertyChanged(nameof(PaginaActual));
        OnPropertyChanged(nameof(TotalRegistros));
        OnPropertyChanged(nameof(TotalPaginas));
        OnPropertyChanged(nameof(MostrandoDesde));
        OnPropertyChanged(nameof(MostrandoHasta));
        OnPropertyChanged(nameof(Elementos));
        OnPropertyChanged(nameof(Vacio));
        OnPropertyChanged(nameof(NumerosPagina));
    }
}
