using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Grpc.Core;
using SICAFIN.Contratos.Comun;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Comun;

/// <summary>Vista compartida de un reporte, independiente de la pantalla consumidora.</summary>
public sealed partial class VistaPreviaReporteViewModel : ObservableObject
{
    private readonly CanalServicio _canal;
    private readonly ConsultaReporteContableSolicitud _consulta;
    private readonly Func<FormatoSalidaProto, Task<string?>> _elegirDestino;
    private string? _ultimoArchivo;

    /// <summary>Construye el componente con el canal y el selector local del consumidor.</summary>
    public VistaPreviaReporteViewModel(CanalServicio canal, ConsultaReporteContableSolicitud consulta, Func<FormatoSalidaProto, Task<string?>> elegirDestino)
    {
        _canal = canal;
        _consulta = consulta.Clone();
        _elegirDestino = elegirDestino;
    }

    [ObservableProperty] private string _titulo = string.Empty;
    [ObservableProperty] private string _mensaje = string.Empty;
    [ObservableProperty] private bool _esPreliminar;
    /// <summary>Etiquetas en el orden del reporte.</summary>
    public ObservableCollection<string> Columnas { get; } = [];
    /// <summary>Filas de la proyección mostrada.</summary>
    public ObservableCollection<FilaVistaReporte> Filas { get; } = [];

    /// <summary>Consulta la vista previa mediante el canal autenticado.</summary>
    [RelayCommand]
    public async Task ConsultarAsync(CancellationToken cancelacion = default)
    {
        try
        {
            var cliente = _canal.Cliente<ServicioReportes.ServicioReportesClient>();
            var respuesta = await cliente.ConsultarReporteContableAsync(_consulta, cancellationToken: cancelacion);
            if (respuesta.Error is not null) { Mensaje = respuesta.Error.Mensaje; return; }
            Titulo = respuesta.Titulo;
            EsPreliminar = respuesta.EsPreliminar;
            Columnas.Clear(); Filas.Clear();
            foreach (var columna in respuesta.Columnas) { Columnas.Add(columna.Etiqueta); }
            foreach (var fila in respuesta.Filas) { Filas.Add(new FilaVistaReporte(respuesta.Columnas.Select(c => fila.Celdas.FirstOrDefault(x => x.Columna == c.Nombre)?.Valor ?? string.Empty).ToArray())); }
            Mensaje = string.Empty;
        }
        catch (Exception ex) when (ex is RpcException or IOException) { Mensaje = ex.Message; }
    }

    [RelayCommand] private Task DescargarPdfAsync() => DescargarAsync(FormatoSalidaProto.Pdf);
    [RelayCommand] private Task DescargarExcelAsync() => DescargarAsync(FormatoSalidaProto.Excel);

    private async Task DescargarAsync(FormatoSalidaProto formato)
    {
        try
        {
            var destino = await _elegirDestino(formato);
            if (destino is null) { return; }
            await ExportarAsync(formato, destino);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or RpcException or InvalidDataException) { Mensaje = ex.Message; }
    }

    /// <summary>Exporta al destino seleccionado solo después de validar toda la transferencia.</summary>
    public async Task ExportarAsync(FormatoSalidaProto formato, string destino, CancellationToken cancelacion = default)
    {
        var cliente = _canal.Cliente<ServicioReportes.ServicioReportesClient>();
        using var llamada = cliente.ExportarReporte(new ExportarReporteSolicitud { Consulta = _consulta, Formato = formato }, cancellationToken: cancelacion);
        await RecibirArchivoAsync(LeerFragmentos(llamada.ResponseStream, cancelacion), destino, cancelacion);
        _ultimoArchivo = destino;
        Mensaje = string.Empty;
    }

    private static async IAsyncEnumerable<FragmentoArchivoReporte> LeerFragmentos(IAsyncStreamReader<FragmentoArchivoReporte> flujo, [EnumeratorCancellation] CancellationToken cancelacion)
    {
        while (await flujo.MoveNext(cancelacion)) { yield return flujo.Current; }
    }

    /// <summary>Recibe secuencialmente en un archivo temporal y verifica índice, fin y SHA-256.</summary>
    public static async Task RecibirArchivoAsync(IAsyncEnumerable<FragmentoArchivoReporte> fragmentos, string destino, CancellationToken cancelacion)
    {
        var ruta = Path.GetFullPath(destino);
        var temporal = Path.Combine(Path.GetDirectoryName(ruta)!, ".sicafin-" + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            using var huella = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            string? esperada = null; string? nombre = null; string? contenido = null;
            var indice = 0; var terminado = false;
            await using (var archivo = new FileStream(temporal, FileMode.CreateNew, FileAccess.Write, FileShare.None, 65536, true))
            {
                await foreach (var parte in fragmentos.WithCancellation(cancelacion))
                {
                    if (parte.Error is not null) { throw new InvalidDataException(parte.Error.Mensaje); }
                    if (terminado || parte.Indice != indice++ || parte.Datos.Length > 65536 || (!parte.EsUltimo && parte.Datos.Length != 65536)) { throw new InvalidDataException("La secuencia del archivo no es válida."); }
                    esperada ??= parte.HuellaSha256; nombre ??= parte.NombreArchivo; contenido ??= parte.TipoContenido;
                    if (esperada.Length != 64 || !string.Equals(esperada, parte.HuellaSha256, StringComparison.OrdinalIgnoreCase) || nombre != parte.NombreArchivo || contenido != parte.TipoContenido) { throw new InvalidDataException("Los metadatos del archivo no son válidos."); }
                    huella.AppendData(parte.Datos.Span);
                    await archivo.WriteAsync(parte.Datos.Memory, cancelacion);
                    terminado = parte.EsUltimo;
                }
                if (!terminado || !string.Equals(Convert.ToHexString(huella.GetHashAndReset()), esperada, StringComparison.OrdinalIgnoreCase)) { throw new InvalidDataException("La huella del archivo no coincide."); }
                await archivo.FlushAsync(cancelacion);
            }
            cancelacion.ThrowIfCancellationRequested();
            File.Move(temporal, ruta, true);
        }
        finally { if (File.Exists(temporal)) { File.Delete(temporal); } }
    }

    [RelayCommand]
    private void Abrir()
    {
        if (_ultimoArchivo is null) { Mensaje = "Primero descargue un reporte."; return; }
        try { Process.Start(new ProcessStartInfo(_ultimoArchivo) { UseShellExecute = true }); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception or InvalidOperationException) { Mensaje = ex.Message; }
    }
    [RelayCommand]
    private async Task ImprimirAsync()
    {
        try
        {
            var ruta = await _elegirDestino(FormatoSalidaProto.Pdf);
            if (ruta is null) { return; }
            await ExportarAsync(FormatoSalidaProto.Pdf, ruta);
            Process.Start(new ProcessStartInfo(ruta) { UseShellExecute = true, Verb = "print" });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or RpcException or InvalidDataException or System.ComponentModel.Win32Exception or InvalidOperationException) { Mensaje = ex.Message; }
    }
}

/// <summary>Valores de una fila en el orden de columnas de la vista.</summary>
public sealed record FilaVistaReporte(string[] Celdas);
