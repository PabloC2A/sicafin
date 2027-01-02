using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Grpc.Core;
using SICAFIN.Contratos.AuditoriaInterna;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Presentacion.Paginacion;

namespace SICAFIN.Escritorio.Pantallas;

public sealed record FiltroAuditoriaOpcion(string Codigo, string Etiqueta);

public sealed class RegistroListadoAuditoriaFila(RegistroAuditoriaResumen fila)
{
    internal string Id { get; } = fila.Id;
    public string Referencia { get; } = fila.Referencia;
    public string Tipo { get; } = ReferenciaAuditoria.Etiqueta(fila.Tipo);
    public string Fecha { get; } = string.IsNullOrEmpty(fila.FechaHasta)
        ? FechaVisible.Formatear(fila.Fecha) : $"{FechaVisible.Formatear(fila.Fecha)} – {FechaVisible.Formatear(fila.FechaHasta)}";
    public string Estado { get; } = ReferenciaAuditoria.Etiqueta(fila.Estado);
    public string Descripcion { get; } = fila.Descripcion;
}

/// <summary>Listado de solo lectura, paginado en servidor, con selección contextual.</summary>
public sealed partial class ListadoAuditoriaViewModel(
    IReadOnlyList<FiltroAuditoriaOpcion> filtros,
    Func<string, string, int, int, CancellationToken, AsyncUnaryCall<ListadoAuditoriaRespuesta>> invocar,
    Func<string, Task> consultarDetalle,
    Action limpiarDetalle,
    Func<int> versionSesion,
    Func<int, bool> sesionVigente,
    Func<bool> usuarioActivo,
    Func<bool> sesionBloqueada,
    Action<string?> errorSesion) : ObservableObject, IPaginable
{
    private const int TamanoPagina = 8;
    private CancellationTokenSource? _cts;
    private int _consulta;
    [ObservableProperty] public partial string Busqueda { get; set; } = string.Empty;
    public IReadOnlyList<FiltroAuditoriaOpcion> Filtros { get; } = filtros;
    [ObservableProperty] public partial FiltroAuditoriaOpcion? Filtro { get; set; } = filtros[0];
    [ObservableProperty] public partial IReadOnlyList<RegistroListadoAuditoriaFila> Filas { get; private set; } = [];
    [ObservableProperty] public partial RegistroListadoAuditoriaFila? Seleccionada { get; set; }
    [ObservableProperty] public partial bool Cargando { get; private set; }
    [ObservableProperty] public partial string Mensaje { get; private set; } = "Busque o filtre los registros.";
    [ObservableProperty] public partial string Error { get; private set; } = string.Empty;
    [ObservableProperty] public partial int Pagina { get; private set; } = 1;
    [ObservableProperty] public partial long Total { get; private set; }
    public bool PuedeAnterior => !Cargando && Pagina > 1;
    public bool PuedeSiguiente => !Cargando && (long)Pagina * TamanoPagina < Total;
    public bool PuedeAbrir => !Cargando && Seleccionada is not null;
    public bool HayFilas => Filas.Count > 0;
    public bool HayError => !string.IsNullOrEmpty(Error);
    public bool SinFilas => !Cargando && !HayError && !HayFilas;
    public string ResumenPagina => $"Página {Pagina} · {Total} registros";

    public int PaginaActual => Pagina;
    public int TotalRegistros => (int)Math.Min(Total, int.MaxValue);
    public int TotalPaginas => Math.Max(1, (int)((TotalRegistros + (long)TamanoPagina - 1) / TamanoPagina));
    public int MostrandoDesde => HayFilas ? ((Pagina - 1) * TamanoPagina) + 1 : 0;
    public int MostrandoHasta => HayFilas ? MostrandoDesde + Filas.Count - 1 : 0;
    public IEnumerable<int> NumerosPagina
    {
        get
        {
            var fin = Math.Min(TotalPaginas, Math.Max(Pagina + 2, 5));
            var inicio = Math.Max(1, fin - 4);
            return Enumerable.Range(inicio, fin - inicio + 1);
        }
    }
    ICommand IPaginable.PaginaAnteriorCommand => AnteriorCommand;
    ICommand IPaginable.PaginaSiguienteCommand => SiguienteCommand;
    ICommand IPaginable.IrAPaginaCommand => IrAPaginaCommand;

    partial void OnBusquedaChanged(string value) => Invalidar();
    partial void OnFiltroChanged(FiltroAuditoriaOpcion? value) => Invalidar();
    partial void OnSeleccionadaChanged(RegistroListadoAuditoriaFila? value)
    {
        limpiarDetalle();
        OnPropertyChanged(nameof(PuedeAbrir));
    }

    private void Cancelar()
    {
        _consulta++;
        var anterior = _cts;
        _cts = null;
        anterior?.Cancel();
    }

    private void Invalidar()
    {
        Cancelar();
        var teniaSeleccion = Seleccionada is not null;
        Seleccionada = null;
        if (!teniaSeleccion)
        {
            limpiarDetalle();
        }
        Filas = [];
        Total = 0;
        Pagina = 1;
        Cargando = false;
        Error = string.Empty;
        Mensaje = "Busque o filtre los registros.";
        ActualizarEstado();
    }

    internal void Limpiar()
    {
        Invalidar();
        Busqueda = string.Empty;
        Filtro = Filtros[0];
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task BuscarAsync(CancellationToken ct) => CargarAsync(1, ct);

    [RelayCommand]
    private Task AnteriorAsync(CancellationToken ct) => PuedeAnterior ? CargarAsync(Pagina - 1, ct) : Task.CompletedTask;

    [RelayCommand]
    private Task SiguienteAsync(CancellationToken ct) => PuedeSiguiente ? CargarAsync(Pagina + 1, ct) : Task.CompletedTask;

    [RelayCommand]
    private Task IrAPaginaAsync(int pagina, CancellationToken ct) =>
        !Cargando && pagina >= 1 && pagina <= TotalPaginas && pagina != Pagina
            ? CargarAsync(pagina, ct)
            : Task.CompletedTask;

    [RelayCommand]
    private Task AbrirAsync() => Seleccionada is { } fila && PuedeAbrir && Filas.Contains(fila) && SesionActiva(versionSesion())
        ? consultarDetalle(fila.Id) : Task.CompletedTask;

    [RelayCommand]
    private Task AbrirFilaAsync(RegistroListadoAuditoriaFila? fila)
    {
        if (fila is null || Cargando || !Filas.Contains(fila) || !SesionActiva(versionSesion()))
        {
            return Task.CompletedTask;
        }

        Seleccionada = fila;
        return consultarDetalle(fila.Id);
    }

    internal async Task CargarAsync(int pagina, CancellationToken ct)
    {
        var version = versionSesion();
        if (!SesionActiva(version))
        {
            return;
        }
        Cancelar();
        using var origen = CancellationTokenSource.CreateLinkedTokenSource(ct);
        _cts = origen;
        var consulta = _consulta;
        ct = origen.Token;
        Cargando = true;
        Seleccionada = null;
        Filas = [];
        Total = 0;
        Error = string.Empty;
        Mensaje = "Consultando…";
        ActualizarEstado();
        try
        {
            using var llamada = invocar(Busqueda.Trim(), Filtro?.Codigo ?? string.Empty, pagina, TamanoPagina, ct);
            var respuesta = await llamada.ResponseAsync;
            if (ct.IsCancellationRequested || consulta != _consulta || !SesionActiva(version))
            {
                return;
            }
            if (respuesta.Exito && respuesta.Filas.Count == 0 && respuesta.TotalRegistros > 0 && pagina > 1)
            {
                var totalSeguro = (int)Math.Min(respuesta.TotalRegistros, int.MaxValue);
                var ultimaPagina = Math.Max(1, (int)((totalSeguro + (long)TamanoPagina - 1) / TamanoPagina));
                using var reintento = invocar(Busqueda.Trim(), Filtro?.Codigo ?? string.Empty, ultimaPagina, TamanoPagina, ct);
                respuesta = await reintento.ResponseAsync;
                if (ct.IsCancellationRequested || consulta != _consulta || !SesionActiva(version))
                {
                    return;
                }
            }
            if (!respuesta.Exito)
            {
                Error = respuesta.Error?.Mensaje ?? "No se pudo consultar el listado.";
                Mensaje = Error;
                errorSesion(respuesta.Error?.Codigo);
                return;
            }
            Filas = [.. respuesta.Filas.Select(f => new RegistroListadoAuditoriaFila(f))];
            Total = respuesta.TotalRegistros;
            Pagina = Total == 0 ? 1 : Math.Clamp(respuesta.Pagina, 1, TotalPaginas);
            Mensaje = Filas.Count == 0 ? "No hay registros que coincidan con la búsqueda." : string.Empty;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        catch (InvalidOperationException) when (sesionBloqueada())
        {
            if (consulta == _consulta && SesionActiva(version))
            {
                Mensaje = string.Empty;
            }
        }
        catch (ObjectDisposedException)
        {
            if (consulta == _consulta && SesionActiva(version))
            {
                Error = "La conexión ya no está disponible.";
                Mensaje = Error;
            }
        }
        catch (RpcException ex) when (!ct.IsCancellationRequested)
        {
            if (consulta == _consulta && SesionActiva(version))
            {
                Error = "No se pudo consultar el listado. Compruebe la conexión e intente nuevamente.";
                Mensaje = Error;
                errorSesion(ex.Trailers.GetValue("codigo-error"));
            }
        }
        catch (RpcException) when (ct.IsCancellationRequested) { }
        finally
        {
            if (ReferenceEquals(_cts, origen))
            {
                _cts = null;
            }
            if (consulta == _consulta && SesionActiva(version))
            {
                Cargando = false;
                ActualizarEstado();
            }
        }
    }

    private bool SesionActiva(int version) => usuarioActivo() && sesionVigente(version);

    private void ActualizarEstado()
    {
        OnPropertyChanged(nameof(PuedeAnterior));
        OnPropertyChanged(nameof(PuedeSiguiente));
        OnPropertyChanged(nameof(PuedeAbrir));
        OnPropertyChanged(nameof(HayFilas));
        OnPropertyChanged(nameof(HayError));
        OnPropertyChanged(nameof(SinFilas));
        OnPropertyChanged(nameof(ResumenPagina));
        OnPropertyChanged(nameof(PaginaActual));
        OnPropertyChanged(nameof(TotalRegistros));
        OnPropertyChanged(nameof(TotalPaginas));
        OnPropertyChanged(nameof(MostrandoDesde));
        OnPropertyChanged(nameof(MostrandoHasta));
        OnPropertyChanged(nameof(NumerosPagina));
    }
}
