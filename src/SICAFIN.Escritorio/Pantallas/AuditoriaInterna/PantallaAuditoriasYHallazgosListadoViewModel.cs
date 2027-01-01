using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Grpc.Core;
using SICAFIN.Contratos.AuditoriaInterna;
using SICAFIN.Escritorio.Presentacion;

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
    Func<ListadoAuditoriaSolicitud, CancellationToken, AsyncUnaryCall<ListadoAuditoriaRespuesta>> invocar,
    Func<string, Task> consultarDetalle,
    Action limpiarDetalle,
    Func<int> versionSesion,
    Func<int, bool> sesionVigente,
    Action<string?> errorSesion) : ObservableObject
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
    [ObservableProperty] public partial int Pagina { get; private set; } = 1;
    [ObservableProperty] public partial long Total { get; private set; }
    public bool PuedeAnterior => !Cargando && Pagina > 1;
    public bool PuedeSiguiente => !Cargando && (long)Pagina * TamanoPagina < Total;
    public bool PuedeAbrir => !Cargando && Seleccionada is not null;
    public string ResumenPagina => $"Página {Pagina} · {Total} registros";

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
        Seleccionada = null;
        Filas = [];
        Total = 0;
        Pagina = 1;
        Cargando = false;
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
    private Task AbrirAsync() => Seleccionada is { } fila && PuedeAbrir && Filas.Contains(fila) && sesionVigente(versionSesion())
        ? consultarDetalle(fila.Id) : Task.CompletedTask;

    internal async Task CargarAsync(int pagina, CancellationToken ct)
    {
        var version = versionSesion();
        if (!sesionVigente(version))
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
        Mensaje = "Consultando…";
        ActualizarEstado();
        try
        {
            using var llamada = invocar(new ListadoAuditoriaSolicitud
            {
                Busqueda = Busqueda.Trim(),
                Filtro = Filtro?.Codigo ?? string.Empty,
                Pagina = pagina,
                TamanoPagina = TamanoPagina,
            }, ct);
            var respuesta = await llamada.ResponseAsync;
            if (ct.IsCancellationRequested || consulta != _consulta || !sesionVigente(version))
            {
                return;
            }
            if (!respuesta.Exito)
            {
                Mensaje = respuesta.Error?.Mensaje ?? "No se pudo consultar el listado.";
                errorSesion(respuesta.Error?.Codigo);
                return;
            }
            Filas = [.. respuesta.Filas.Select(f => new RegistroListadoAuditoriaFila(f))];
            Total = respuesta.TotalRegistros;
            Pagina = respuesta.Pagina;
            Mensaje = Filas.Count == 0 ? "No hay registros que coincidan con la búsqueda." : string.Empty;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        catch (RpcException ex) when (!ct.IsCancellationRequested)
        {
            if (consulta == _consulta && sesionVigente(version))
            {
                Mensaje = "No se pudo consultar el listado. Compruebe la conexión e intente nuevamente.";
                errorSesion(ex.Trailers.GetValue("codigo-error"));
            }
        }
        catch (RpcException) when (ct.IsCancellationRequested) { }
        finally
        {
            if (consulta == _consulta && sesionVigente(version))
            {
                _cts = null;
                Cargando = false;
                ActualizarEstado();
            }
        }
    }

    private void ActualizarEstado()
    {
        OnPropertyChanged(nameof(PuedeAnterior));
        OnPropertyChanged(nameof(PuedeSiguiente));
        OnPropertyChanged(nameof(PuedeAbrir));
        OnPropertyChanged(nameof(ResumenPagina));
    }
}
