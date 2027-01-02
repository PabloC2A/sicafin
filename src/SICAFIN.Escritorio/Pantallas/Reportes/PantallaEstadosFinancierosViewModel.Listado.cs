using System.Globalization;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Grpc.Core;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Reportes;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion.Paginacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

public sealed partial class PantallaEstadosFinancierosViewModel : IPaginable
{
    private const int TamanoPaginaEmisiones = 8;
    private CancellationTokenSource? _consultaEmisiones;
    private bool _reiniciandoFiltros;
    private bool _historialConsultado;

    [ObservableProperty] public partial string PeriodoFiltro { get; set; } = string.Empty;
    [ObservableProperty] public partial string VersionFiltro { get; set; } = string.Empty;
    [ObservableProperty] public partial bool CargandoEmisiones { get; private set; }
    [ObservableProperty] public partial bool MostrarEmisionesVacias { get; private set; }
    [ObservableProperty] public partial string ErrorEmisiones { get; private set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PuedeEditar))]
    public partial bool PuedeConsultarEmisiones { get; private set; } = true;

    public override bool PuedeEditar => base.PuedeEditar && PuedeConsultarEmisiones && !CargandoEmisiones;

    public int PaginaActual { get; private set; } = 1;
    public int TotalRegistros { get; private set; }
    public int TotalPaginas => ContarPaginas(TotalRegistros);
    public int MostrandoDesde => Vacio ? 0 : ((PaginaActual - 1) * TamanoPaginaEmisiones) + 1;
    public int MostrandoHasta => Vacio ? 0 : MostrandoDesde + Elementos.Count - 1;
    public IEnumerable<int> NumerosPagina
    {
        get
        {
            var fin = Math.Min(TotalPaginas, Math.Max(PaginaActual + 2, 5));
            var inicio = Math.Max(1, fin - 4);
            return Enumerable.Range(inicio, fin - inicio + 1);
        }
    }

    public IReadOnlyList<FilaEstadoFinancieroTabla> Elementos { get; private set; } = [];
    public bool Vacio => Elementos.Count == 0;
    internal Task CargaActual { get; private set; } = Task.CompletedTask;

    ICommand IPaginable.PaginaAnteriorCommand => PaginaAnteriorCommand;
    ICommand IPaginable.PaginaSiguienteCommand => PaginaSiguienteCommand;
    ICommand IPaginable.IrAPaginaCommand => IrAPaginaCommand;

    public override void AplicarSesion(ContextoSesionCliente sesion)
    {
        ArgumentNullException.ThrowIfNull(sesion);
        PuedeConsultarEmisiones = sesion.TieneCapacidad(CatalogoPermisos.EmitirEstadosFinancieros);
        if (!PuedeConsultarEmisiones)
        {
            CancelarConsultaEmisiones();
            ReiniciarListadoEmisiones();
        }
    }

    partial void OnCargandoEmisionesChanged(bool value) => OnPropertyChanged(nameof(PuedeEditar));
    partial void OnPeriodoFiltroChanged(string value) => InvalidarFiltros();
    partial void OnVersionFiltroChanged(string value) => InvalidarFiltros();

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task BuscarEmisionesAsync(CancellationToken ct) => IniciarConsultaEmisionesAsync(1, ct: ct);

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task RecargarEmisionesAsync(CancellationToken ct) => IniciarConsultaEmisionesAsync(PaginaActual, ct: ct);

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task LimpiarBusquedaEmisionesAsync(CancellationToken ct)
    {
        PeriodoFiltro = VersionFiltro = string.Empty;
        return IniciarConsultaEmisionesAsync(1, ct: ct);
    }

    [RelayCommand]
    private Task PaginaAnteriorAsync(CancellationToken ct) => IrAPaginaAsync(PaginaActual - 1, ct);

    [RelayCommand]
    private Task PaginaSiguienteAsync(CancellationToken ct) => IrAPaginaAsync(PaginaActual + 1, ct);

    [RelayCommand]
    private Task IrAPaginaAsync(int pagina, CancellationToken ct) =>
        !CargandoEmisiones && pagina >= 1 && pagina <= TotalPaginas && pagina != PaginaActual
            ? IniciarConsultaEmisionesAsync(pagina, ct: ct)
            : Task.CompletedTask;

    private void InvalidarFiltros()
    {
        if (_reiniciandoFiltros)
        {
            return;
        }

        CancelarConsultaEmisiones();
        DescartarSeleccionEmision();
        ErrorEmisiones = string.Empty;
        MostrarEmisionesVacias = false;
        EstablecerPaginaEmisiones(1, 0, 0, 0, []);
    }

    private void DescartarSeleccionEmision()
    {
        EstadoSeleccionado = null;
        ReporteFirmarId = EmisionAnteriorId = string.Empty;
        if (ModeloFormularioFlotante is FormularioFirmarEstadoFinanciero or FormularioReemplazarEstadoFinanciero)
        {
            CerrarFormularioFlotanteAlExito();
        }

        CancelarConfirmacion();
    }

    private Task IniciarConsultaEmisionesAsync(int pagina, bool preservarSeleccion = false, CancellationToken ct = default)
    {
        CancelarConsultaEmisiones();
        return CargaActual = UsuarioActualId is not null && PuedeConsultarEmisiones && EsSesionVigente(VersionSesion)
            ? ConsultarEmisionesAsync(pagina, preservarSeleccion, ct) : Task.CompletedTask;
    }

    private async Task ConsultarEmisionesAsync(int pagina, bool preservarSeleccion = false, CancellationToken ct = default)
    {
        var solicitud = new ListarEmisionesFinancierasSolicitud
        {
            Periodo = PeriodoFiltro.Trim(),
            Pagina = pagina,
            TamanoPagina = TamanoPaginaEmisiones,
        };
        if (VersionFiltro.Trim() is { Length: > 0 } texto)
        {
            if (!int.TryParse(texto, NumberStyles.None, CultureInfo.InvariantCulture, out var versionFiltro) || versionFiltro < 1)
            {
                ErrorEmisiones = "Ingrese un número de versión válido.";
                return;
            }

            solicitud.Version = versionFiltro;
        }

        var reporteFirmarPreservado = ReporteFirmarId;
        var emisionAnteriorPreservada = EmisionAnteriorId;
        DescartarSeleccionEmision();
        ErrorEmisiones = string.Empty;
        MostrarEmisionesVacias = false;
        EstablecerPaginaEmisiones(pagina, 0, 0, 0, []);

        using var origen = CancellationTokenSource.CreateLinkedTokenSource(ct);
        _consultaEmisiones = origen;
        var version = VersionSesion;
        _historialConsultado = true;
        CargandoEmisiones = true;
        try
        {
            var respuesta = await ObtenerPaginaEmisionesAsync(solicitud, origen.Token);
            if (!EsConsultaVigente())
            {
                return;
            }

            if (respuesta.Exito && respuesta.Filas.Count == 0 && respuesta.TotalRegistros > 0 && pagina > 1)
            {
                solicitud.Pagina = ContarPaginas(respuesta.TotalRegistros);
                respuesta = await ObtenerPaginaEmisionesAsync(solicitud, origen.Token);
                if (!EsConsultaVigente())
                {
                    return;
                }
            }

            if (!respuesta.Exito)
            {
                ErrorEmisiones = respuesta.Error?.Mensaje ?? "No se pudieron consultar las emisiones financieras.";
                NotificarErrorSesion(respuesta.Error?.Codigo);
                return;
            }

            var filas = respuesta.Filas.Select(static f => new FilaEstadoFinancieroTabla(
                f.ReporteEmitidoId, f.TipoEstado, f.FechaCorte, f.Version, f.Estado, f.CantidadLineas, f.Periodo)).ToArray();
            EstablecerPaginaEmisiones(respuesta.Pagina, respuesta.TotalRegistros, respuesta.TotalFirmados,
                respuesta.TotalReemplazos, filas);
            if (preservarSeleccion)
            {
                EstadoSeleccionado = filas.FirstOrDefault(f =>
                        !string.IsNullOrEmpty(reporteFirmarPreservado)
                        && string.Equals(f.ReporteEmitidoId, reporteFirmarPreservado, StringComparison.OrdinalIgnoreCase))
                    ?? filas.FirstOrDefault(f =>
                        !string.IsNullOrEmpty(emisionAnteriorPreservada)
                        && string.Equals(f.ReporteEmitidoId, emisionAnteriorPreservada, StringComparison.OrdinalIgnoreCase));
            }
            MostrarEmisionesVacias = Vacio;
        }
        catch (OperationCanceledException) when (origen.IsCancellationRequested)
        {
        }
        catch (InvalidOperationException) when (Canal.SesionBloqueada)
        {
        }
        catch (RpcException) when (origen.IsCancellationRequested)
        {
        }
        catch (RpcException ex) when (!origen.IsCancellationRequested)
        {
            if (EsConsultaVigente())
            {
                ErrorEmisiones = "No se pudieron consultar las emisiones financieras. Intente recargar.";
                NotificarErrorSesion(ex.Trailers.GetValue("codigo-error"));
            }
        }
        catch (ObjectDisposedException)
        {
            if (EsConsultaVigente())
            {
                ErrorEmisiones = "La conexión ya no está disponible.";
            }
        }
        finally
        {
            if (ReferenceEquals(_consultaEmisiones, origen))
            {
                _consultaEmisiones = null;
                CargandoEmisiones = false;
            }
        }

        bool EsConsultaVigente() =>
            ReferenceEquals(_consultaEmisiones, origen) && !origen.IsCancellationRequested && EsSesionVigente(version);
    }

    private async Task<ListarEmisionesFinancierasRespuesta> ObtenerPaginaEmisionesAsync(
        ListarEmisionesFinancierasSolicitud solicitud, CancellationToken ct)
    {
        using var llamada = Canal.ClienteConSesionFijada<ServicioReportesEIndicadores.ServicioReportesEIndicadoresClient>()
            .ListarEmisionesFinancierasAsync(solicitud, deadline: Plazo(), cancellationToken: ct);
        return await llamada.ResponseAsync;
    }

    internal void CancelarConsultaEmisiones()
    {
        var anterior = _consultaEmisiones;
        _consultaEmisiones = null;
        anterior?.Cancel();
        CargandoEmisiones = false;
    }

    private void ReiniciarListadoEmisiones()
    {
        _reiniciandoFiltros = true;
        try
        {
            PeriodoFiltro = VersionFiltro = string.Empty;
        }
        finally
        {
            _reiniciandoFiltros = false;
        }

        _historialConsultado = false;
        ErrorEmisiones = string.Empty;
        MostrarEmisionesVacias = false;
        DescartarSeleccionEmision();
        EstablecerPaginaEmisiones(1, 0, 0, 0, []);
    }

    protected override void AlCambiarUsuario()
    {
        CancelarConsultaEmisiones();
        UsuariosDisponibles.Clear();
        base.AlCambiarUsuario();
    }

    protected override void AlLiberar()
    {
        CancelarConsultaEmisiones();
        base.AlLiberar();
    }

    protected override Task AlConfirmarVerificacionAsync(string operacion, CancellationToken ct) =>
        IniciarConsultaEmisionesAsync(1, ct: ct);

    private static int ContarPaginas(long total) =>
        Math.Max(1, (int)((Math.Min(total, int.MaxValue) + TamanoPaginaEmisiones - 1) / TamanoPaginaEmisiones));

    private void EstablecerPaginaEmisiones(int pagina, long total, long firmados, long reemplazos,
        IReadOnlyList<FilaEstadoFinancieroTabla> filas)
    {
        TotalRegistros = (int)Math.Min(total, int.MaxValue);
        PaginaActual = TotalRegistros == 0 ? 1 : Math.Clamp(pagina, 1, TotalPaginas);
        TotalFirmados = firmados;
        TotalReemplazos = reemplazos;
        Elementos = filas;
        OnPropertyChanged(nameof(PaginaActual));
        OnPropertyChanged(nameof(TotalRegistros));
        OnPropertyChanged(nameof(TotalPaginas));
        OnPropertyChanged(nameof(MostrandoDesde));
        OnPropertyChanged(nameof(MostrandoHasta));
        OnPropertyChanged(nameof(Elementos));
        OnPropertyChanged(nameof(Vacio));
        OnPropertyChanged(nameof(NumerosPagina));
        ActualizarTotales();
    }
}
