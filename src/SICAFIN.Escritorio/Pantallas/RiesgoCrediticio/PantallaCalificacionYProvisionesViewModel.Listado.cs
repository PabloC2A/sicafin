using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Grpc.Core;
using SICAFIN.Contratos.RiesgoCrediticio;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Presentacion.Paginacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

public sealed record FilaInformeCalificacionTabla(string InformeId, string Corte, string Estado, string Presentacion);
public sealed record OpcionArchivoInforme(string ArchivoId, string Etiqueta);

public sealed partial class PantallaCalificacionYProvisionesViewModel : IPaginable
{
    private const int TamanoPaginaInformes = 8;
    private CancellationTokenSource? _consultaInformes;

    public PantallaCalificacionYProvisionesViewModel PaginadorInformes => this;

    public IReadOnlyList<OpcionTipoActivoRiesgo> EstadosInformes { get; } =
    [
        new("", "Todos los estados"),
        new("BORRADOR", "Borrador"),
        new("APROBADO", "Aprobado"),
        new("PRESENTADO", "Presentado"),
    ];

    [ObservableProperty] public partial string BusquedaInformes { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionTipoActivoRiesgo? EstadoInformeFiltro { get; set; }
    [ObservableProperty] public partial bool CargandoInformes { get; private set; }
    [ObservableProperty] public partial bool MostrarInformesVacios { get; private set; }
    [ObservableProperty] public partial string ErrorInformes { get; private set; } = string.Empty;
    [ObservableProperty] public partial IReadOnlyList<OpcionArchivoInforme> ArchivosInformeDisponibles { get; private set; } = [];
    [ObservableProperty] public partial OpcionArchivoInforme? ArchivoInformeSeleccionado { get; set; }

    public int PaginaActual { get; private set; } = 1;
    public int TotalRegistros { get; private set; }
    public int TotalPaginas => ContarPaginas(TotalRegistros);
    public int MostrandoDesde => Elementos.Count == 0 ? 0 : ((PaginaActual - 1) * TamanoPaginaInformes) + 1;
    public int MostrandoHasta => Elementos.Count == 0 ? 0 : MostrandoDesde + Elementos.Count - 1;
    public IEnumerable<int> NumerosPagina
    {
        get
        {
            var fin = Math.Min(TotalPaginas, Math.Max(PaginaActual + 2, 5));
            var inicio = Math.Max(1, fin - 4);
            return Enumerable.Range(inicio, fin - inicio + 1);
        }
    }

    public IReadOnlyList<FilaInformeCalificacionTabla> Elementos { get; private set; } = [];
    public bool HayInformes => Elementos.Count > 0;

    ICommand IPaginable.PaginaAnteriorCommand => PaginaAnteriorCommand;
    ICommand IPaginable.PaginaSiguienteCommand => PaginaSiguienteCommand;
    ICommand IPaginable.IrAPaginaCommand => IrAPaginaCommand;

    partial void OnBusquedaInformesChanged(string value) => InvalidarListadoInformes();
    partial void OnEstadoInformeFiltroChanged(OpcionTipoActivoRiesgo? value) => InvalidarListadoInformes();
    partial void OnArchivoInformeSeleccionadoChanged(OpcionArchivoInforme? value) =>
        ArchivoInformeId = value?.ArchivoId ?? string.Empty;

    private void ActualizarArchivoAsociado(string archivoId)
    {
        ArchivosInformeDisponibles = string.IsNullOrWhiteSpace(archivoId)
            ? []
            : [new OpcionArchivoInforme(archivoId, "Archivo vinculado al informe")];
        ArchivoInformeSeleccionado = ArchivosInformeDisponibles.Count == 0 ? null : ArchivosInformeDisponibles[0];
        ArchivoInformeId = ArchivoInformeSeleccionado?.ArchivoId ?? string.Empty;
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task BuscarInformesAsync(CancellationToken ct) => IniciarConsultaInformesAsync(1, ct);

    [RelayCommand]
    private Task PaginaAnteriorAsync(CancellationToken ct) => IrAPaginaAsync(PaginaActual - 1, ct);

    [RelayCommand]
    private Task PaginaSiguienteAsync(CancellationToken ct) => IrAPaginaAsync(PaginaActual + 1, ct);

    [RelayCommand]
    private Task IrAPaginaAsync(int pagina, CancellationToken ct) =>
        !CargandoInformes && pagina >= 1 && pagina <= TotalPaginas && pagina != PaginaActual
            ? IniciarConsultaInformesAsync(pagina, ct)
            : Task.CompletedTask;

    [RelayCommand]
    private async Task ConsultarFilaInformeAsync(FilaInformeCalificacionTabla? fila)
    {
        if (fila is null || !PuedeConsultarInformes() || Ocupado || !Elementos.Contains(fila))
        {
            return;
        }

        InformeId = fila.InformeId;
        await ConsultarInformeCommand.ExecuteAsync(null);
    }

    private bool PuedeConsultarInformes() =>
        UsuarioActualId is not null && PuedeInforme && EsSesionVigente(VersionSesion);

    private void InvalidarListadoInformes()
    {
        CancelarConsultaInformes();
        DescartarDetalleInforme();
        MostrarInformesVacios = false;
        ErrorInformes = string.Empty;
        EstablecerPaginaInformes(1, 0, []);
    }

    private async Task IniciarConsultaInformesAsync(int pagina, CancellationToken ct)
    {
        CancelarConsultaInformes();
        if (!PuedeConsultarInformes())
        {
            return;
        }

        DescartarDetalleInforme();

        using var origen = CancellationTokenSource.CreateLinkedTokenSource(ct);
        _consultaInformes = origen;
        var version = VersionSesion;
        CargandoInformes = true;
        MostrarInformesVacios = false;
        ErrorInformes = string.Empty;
        EstablecerPaginaInformes(pagina, 0, []);
        var solicitud = new ListarInformesCalificacionSolicitud
        {
            Busqueda = BusquedaInformes.Trim(),
            Estado = EstadoInformeFiltro?.Codigo ?? string.Empty,
            Pagina = pagina,
            TamanoPagina = TamanoPaginaInformes,
        };

        try
        {
            var respuesta = await ObtenerPaginaInformesAsync(solicitud, origen.Token);
            if (!EsConsultaVigente())
            {
                return;
            }

            if (respuesta.Exito && respuesta.Filas.Count == 0 && respuesta.TotalRegistros > 0 && pagina > 1)
            {
                solicitud.Pagina = ContarPaginas(respuesta.TotalRegistros);
                respuesta = await ObtenerPaginaInformesAsync(solicitud, origen.Token);
                if (!EsConsultaVigente())
                {
                    return;
                }
            }

            if (!respuesta.Exito)
            {
                ErrorInformes = respuesta.Error?.Mensaje ?? "No se pudieron consultar los informes de calificación.";
                NotificarErrorSesion(respuesta.Error?.Codigo);
                return;
            }

            EstablecerPaginaInformes(respuesta.Pagina, respuesta.TotalRegistros, [.. respuesta.Filas.Select(static fila =>
                new FilaInformeCalificacionTabla(fila.InformeCalificacionId, FechaVisible.Formatear(fila.FechaCorte),
                    EtiquetaEstadoInforme(fila.Estado), string.IsNullOrWhiteSpace(fila.FechaPresentacion)
                        ? "Sin presentar" : FechaVisible.Formatear(fila.FechaPresentacion)))]);
            MostrarInformesVacios = !HayInformes;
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
                ErrorInformes = "No se pudieron consultar los informes de calificación. Intente buscar de nuevo.";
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
                ErrorInformes = "La conexión ya no está disponible.";
            }
        }
        finally
        {
            if (ReferenceEquals(_consultaInformes, origen))
            {
                _consultaInformes = null;
                CargandoInformes = false;
            }
        }

        bool EsConsultaVigente() =>
            ReferenceEquals(_consultaInformes, origen) && !origen.IsCancellationRequested
                && EsSesionVigente(version) && PuedeInforme;
    }

    private async Task<ListarInformesCalificacionRespuesta> ObtenerPaginaInformesAsync(
        ListarInformesCalificacionSolicitud solicitud, CancellationToken ct)
    {
        using var llamada = Canal.ClienteConSesionFijada<ServicioRiesgoYProvisiones.ServicioRiesgoYProvisionesClient>()
            .ListarInformesCalificacionAsync(solicitud, deadline: Plazo(), cancellationToken: ct);
        return await llamada.ResponseAsync;
    }

    private void DescartarDetalleInforme()
    {
        if (InformeId.Length == 0)
        {
            CancelarConsultaActiva(ConsultarInformeCommand);
            LimpiarInforme();
            return;
        }

        // El cambio de identificador cancela la consulta anterior y limpia el detalle.
        InformeId = string.Empty;
    }

    private void CancelarConsultaInformes()
    {
        var anterior = _consultaInformes;
        _consultaInformes = null;
        anterior?.Cancel();
        CargandoInformes = false;
    }

    private static int ContarPaginas(long total) =>
        Math.Max(1, (int)((Math.Min(total, int.MaxValue) + TamanoPaginaInformes - 1L) / TamanoPaginaInformes));

    private void EstablecerPaginaInformes(int pagina, long total, IReadOnlyList<FilaInformeCalificacionTabla> filas)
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
        OnPropertyChanged(nameof(HayInformes));
        OnPropertyChanged(nameof(NumerosPagina));
    }
}
