using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Grpc.Core;
using SICAFIN.Contratos.Comun;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Vista compartida de un reporte, independiente de la pantalla consumidora.</summary>
public sealed partial class VistaPreviaReporteViewModel : ObservableObject
{
    private const int TamanoMaximoFragmentoBytes = 65_536;
    private const long TamanoMaximoArchivoBytes = 64L * 1024 * 1024;
    private const string TipoContenidoPdf = "application/pdf";
    private const string TipoContenidoExcel = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    private static readonly TimeSpan PlazoConsulta = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan PlazoExportacion = TimeSpan.FromMinutes(2);

    private readonly CanalServicio _canal;
    private readonly ConsultaReporteContableSolicitud _consulta;
    private readonly Func<FormatoSalidaProto, Task<string?>> _elegirDestino;
    private string? _ultimoArchivo;

    /// <summary>Construye el componente con el canal y el selector local del consumidor.</summary>
    public VistaPreviaReporteViewModel(
        CanalServicio canal,
        ConsultaReporteContableSolicitud consulta,
        Func<FormatoSalidaProto, Task<string?>> elegirDestino)
    {
        ArgumentNullException.ThrowIfNull(canal);
        ArgumentNullException.ThrowIfNull(consulta);
        ArgumentNullException.ThrowIfNull(elegirDestino);

        _canal = canal;
        _consulta = consulta.Clone();
        _elegirDestino = elegirDestino;
    }

    /// <summary>Título del reporte cargado.</summary>
    [ObservableProperty]
    public partial string Titulo { get; set; } = string.Empty;

    /// <summary>Mensaje funcional de estado o error visible para el usuario.</summary>
    [ObservableProperty]
    public partial string Mensaje { get; set; } = string.Empty;

    /// <summary>Indica si el reporte corresponde a un corte preliminar no cerrado.</summary>
    [ObservableProperty]
    public partial bool EsPreliminar { get; set; }

    /// <summary>Etiquetas en el orden del reporte.</summary>
    public ObservableCollection<string> Columnas { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AnchoTabla))]
    public partial IReadOnlyList<CeldaVisualReporte> CabeceraVisual { get; private set; } = [];

    public double AnchoTabla => CabeceraVisual.Sum(c => c.Ancho);

    /// <summary>Filas de la proyección mostrada.</summary>
    public ObservableCollection<FilaVistaReporte> Filas { get; } = [];

    /// <summary>Consulta la vista previa mediante el canal autenticado.</summary>
    [RelayCommand]
    public async Task ConsultarAsync(CancellationToken cancelacion = default)
    {
        Titulo = string.Empty;
        Mensaje = string.Empty;
        EsPreliminar = false;
        Columnas.Clear();
        Filas.Clear();
        CabeceraVisual = [];
        try
        {
            var cliente = _canal.Cliente<ServicioReportes.ServicioReportesClient>();
            using var llamada = cliente.ConsultarReporteContableAsync(
                _consulta,
                deadline: _canal.CalcularPlazoUtc(PlazoConsulta),
                cancellationToken: cancelacion);
            var respuesta = await llamada.ResponseAsync;
            cancelacion.ThrowIfCancellationRequested();
            if (respuesta.Error is not null)
            {
                Mensaje = respuesta.Error.Mensaje;
                return;
            }

            Titulo = respuesta.Titulo;
            EsPreliminar = respuesta.EsPreliminar;
            Columnas.Clear();
            Filas.Clear();
            foreach (var columna in respuesta.Columnas)
            {
                Columnas.Add(columna.Etiqueta);
            }

            var tabla = TablaVisualReporte.Crear(
                respuesta.Columnas.Select(c => (c.Nombre, c.Etiqueta)),
                respuesta.Filas.Select(f => f.Celdas.Select(c => (c.Columna, c.Valor))));
            CabeceraVisual = tabla.Cabecera;
            foreach (var fila in tabla.Filas)
            {
                Filas.Add(new FilaVistaReporte(fila.Celdas.Select(c => c.Texto).ToArray())
                {
                    CeldasVisuales = fila.Celdas
                });
            }
            if (Filas.Count == 0)
            {
                Mensaje = "El reporte no contiene filas para estos filtros.";
            }
        }
        catch (OperationCanceledException) when (cancelacion.IsCancellationRequested)
        {
            Mensaje = "Consulta cancelada por el usuario.";
        }
        catch (RpcException ex)
        {
            Trace.TraceWarning("Error gRPC al consultar vista previa de reporte: {0}", ex.StatusCode);
            Mensaje = TraducirErrorRpc(ex);
        }
        catch (IOException ex)
        {
            Trace.TraceWarning("Error de E/S al consultar vista previa de reporte: {0}", ex.GetType().Name);
            Mensaje = "No se pudo completar la consulta del reporte por un error de comunicación.";
        }
    }

    [RelayCommand]
    private Task DescargarPdfAsync(CancellationToken cancelacion = default) =>
        DescargarAsync(FormatoSalidaProto.Pdf, cancelacion);

    [RelayCommand]
    private Task DescargarExcelAsync(CancellationToken cancelacion = default) =>
        DescargarAsync(FormatoSalidaProto.Excel, cancelacion);

    [ObservableProperty]
    public partial string ConfirmacionExportacion { get; private set; } = string.Empty;

    private async Task DescargarAsync(FormatoSalidaProto formato, CancellationToken cancelacion)
    {
        ConfirmacionExportacion = string.Empty;
        try
        {
            var destino = await _elegirDestino(formato);
            if (destino is null)
            {
                return;
            }

            await ExportarAsync(formato, destino, cancelacion);
            ConfirmacionExportacion = formato == FormatoSalidaProto.Pdf ? "preview-pdf" : "preview-excel";
        }
        catch (OperationCanceledException) when (cancelacion.IsCancellationRequested)
        {
            Mensaje = "Exportación cancelada por el usuario.";
        }
        catch (RpcException ex)
        {
            Trace.TraceWarning("Error gRPC al exportar reporte: {0}", ex.StatusCode);
            Mensaje = TraducirErrorRpc(ex);
        }
        catch (InvalidDataException ex)
        {
            Trace.TraceWarning("Archivo de reporte inválido al exportar: {0}", ex.GetType().Name);
            Mensaje = "No se pudo validar el archivo del reporte. Verifique la ruta, el formato y la extensión e intente nuevamente.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            Trace.TraceWarning("Error al guardar el archivo de reporte: {0}", ex.GetType().Name);
            Mensaje = "No se pudo guardar el reporte en la ubicación seleccionada. Verifique permisos y extensión del archivo.";
        }
    }

    /// <summary>Exporta al destino seleccionado solo después de validar toda la transferencia.</summary>
    public async Task ExportarAsync(FormatoSalidaProto formato, string destino, CancellationToken cancelacion = default)
    {
        var rutaSegura = ValidarRutaLocalSegura(destino, formato);
        var cliente = _canal.Cliente<ServicioReportes.ServicioReportesClient>();
        using var llamada = cliente.ExportarReporte(
            new ExportarReporteSolicitud { Consulta = _consulta, Formato = formato },
            deadline: _canal.CalcularPlazoUtc(PlazoExportacion),
            cancellationToken: cancelacion);
        await RecibirArchivoAsync(LeerFragmentos(llamada.ResponseStream, cancelacion), rutaSegura, formato, cancelacion);
        _ultimoArchivo = rutaSegura;
        Mensaje = string.Empty;
    }

    private static async IAsyncEnumerable<FragmentoArchivoReporte> LeerFragmentos(
        IAsyncStreamReader<FragmentoArchivoReporte> flujo,
        [EnumeratorCancellation] CancellationToken cancelacion)
    {
        while (await flujo.MoveNext(cancelacion))
        {
            yield return flujo.Current;
        }
    }

    /// <summary>Recibe secuencialmente en un archivo temporal y verifica índice, fin, tamaño máximo y SHA-256.</summary>
    public static Task RecibirArchivoAsync(
        IAsyncEnumerable<FragmentoArchivoReporte> fragmentos,
        string destino,
        CancellationToken cancelacion) =>
        RecibirArchivoAsync(fragmentos, destino, formatoEsperado: null, cancelacion);

    private static async Task RecibirArchivoAsync(
        IAsyncEnumerable<FragmentoArchivoReporte> fragmentos,
        string destino,
        FormatoSalidaProto? formatoEsperado,
        CancellationToken cancelacion)
    {
        var ruta = ValidarRutaLocalSegura(destino, formatoEsperado);
        var directorio = Path.GetDirectoryName(ruta)
            ?? throw new InvalidDataException("La ruta de destino del reporte no tiene un directorio válido.");
        var temporal = Path.Combine(directorio, ".sicafin-" + Guid.CreateVersion7().ToString("N") + ".tmp");
        try
        {
            using var huella = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            string? esperada = null;
            string? nombre = null;
            string? contenido = null;
            var indice = 0;
            var terminado = false;
            long bytesAcumulados = 0;

            await using (var archivo = new FileStream(temporal, FileMode.CreateNew, FileAccess.Write, FileShare.None, TamanoMaximoFragmentoBytes, true))
            {
                await foreach (var parte in fragmentos.WithCancellation(cancelacion))
                {
                    if (parte.Error is not null)
                    {
                        throw new InvalidDataException(parte.Error.Mensaje);
                    }

                    if (terminado
                        || parte.Indice != indice++
                        || parte.Datos.Length > TamanoMaximoFragmentoBytes
                        || (!parte.EsUltimo && parte.Datos.Length != TamanoMaximoFragmentoBytes))
                    {
                        throw new InvalidDataException("La secuencia del archivo no es válida.");
                    }

                    bytesAcumulados += parte.Datos.Length;
                    if (bytesAcumulados > TamanoMaximoArchivoBytes)
                    {
                        throw new InvalidDataException("El archivo del reporte supera el tamaño máximo permitido.");
                    }

                    esperada ??= parte.HuellaSha256;
                    nombre ??= parte.NombreArchivo;
                    contenido ??= parte.TipoContenido;
                    if (esperada.Length != 64
                        || !string.Equals(esperada, parte.HuellaSha256, StringComparison.OrdinalIgnoreCase)
                        || nombre != parte.NombreArchivo
                        || contenido != parte.TipoContenido
                        || !EsTipoContenidoPermitido(contenido, formatoEsperado))
                    {
                        throw new InvalidDataException("Los metadatos del archivo no son válidos.");
                    }

                    huella.AppendData(parte.Datos.Span);
                    await archivo.WriteAsync(parte.Datos.Memory, cancelacion);
                    terminado = parte.EsUltimo;
                }

                if (!terminado || !string.Equals(Convert.ToHexString(huella.GetHashAndReset()), esperada, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidDataException("La huella del archivo no coincide.");
                }

                await archivo.FlushAsync(cancelacion);
            }

            cancelacion.ThrowIfCancellationRequested();
            ValidarSinEnlaceSimbolico(ruta);
            File.Move(temporal, ruta, true);
        }
        finally
        {
            EliminarTemporalSeguro(temporal);
        }
    }

    [RelayCommand]
    private void Abrir()
    {
        if (_ultimoArchivo is null)
        {
            Mensaje = "Primero descargue un reporte.";
            return;
        }

        try
        {
            var rutaSegura = ValidarRutaLocalSegura(_ultimoArchivo, formatoEsperado: null);
            using var _ = Process.Start(new ProcessStartInfo(rutaSegura) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Win32Exception or InvalidOperationException or InvalidDataException or ArgumentException)
        {
            Trace.TraceWarning("No se pudo abrir el reporte descargado: {0}", ex.GetType().Name);
            Mensaje = "No se pudo abrir el archivo del reporte con la aplicación predeterminada.";
        }
    }

    [RelayCommand]
    private Task ImprimirAsync(CancellationToken cancelacion = default) =>
        ImprimirConCancelacionAsync(cancelacion);

    internal async Task ImprimirConCancelacionAsync(CancellationToken cancelacion)
    {
        try
        {
            var ruta = await _elegirDestino(FormatoSalidaProto.Pdf);
            if (ruta is null)
            {
                return;
            }

            cancelacion.ThrowIfCancellationRequested();
            await ExportarAsync(FormatoSalidaProto.Pdf, ruta, cancelacion);
            cancelacion.ThrowIfCancellationRequested();
            var rutaSegura = ValidarRutaLocalSegura(ruta, FormatoSalidaProto.Pdf);
            using var _ = Process.Start(new ProcessStartInfo(rutaSegura) { UseShellExecute = true, Verb = "print" });
        }
        catch (OperationCanceledException) when (cancelacion.IsCancellationRequested)
        {
            Mensaje = "Impresión cancelada por el usuario.";
        }
        catch (RpcException ex)
        {
            Trace.TraceWarning("Error gRPC al preparar impresión de reporte: {0}", ex.StatusCode);
            Mensaje = TraducirErrorRpc(ex);
        }
        catch (InvalidDataException ex)
        {
            Trace.TraceWarning("Archivo de reporte inválido al imprimir: {0}", ex.GetType().Name);
            Mensaje = "No se pudo validar el archivo del reporte. Verifique la ruta, el formato y la extensión e intente nuevamente.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Win32Exception or InvalidOperationException or ArgumentException)
        {
            Trace.TraceWarning("Error al imprimir reporte: {0}", ex.GetType().Name);
            Mensaje = "No se pudo enviar el reporte a imprimir. Verifique la impresora predeterminada y los permisos de carpeta.";
        }
    }

    private static string ValidarRutaLocalSegura(string destino, FormatoSalidaProto? formatoEsperado)
    {
        if (string.IsNullOrWhiteSpace(destino))
        {
            throw new InvalidDataException("Seleccione una ruta válida para guardar el reporte.");
        }

        var ruta = Path.GetFullPath(destino);
        if (ruta.StartsWith(@"\\", StringComparison.Ordinal))
        {
            throw new InvalidDataException("No se permite guardar ni abrir reportes en rutas de red.");
        }

        var directorio = Path.GetDirectoryName(ruta);
        if (string.IsNullOrWhiteSpace(directorio))
        {
            throw new InvalidDataException("Seleccione una carpeta válida para guardar el reporte.");
        }

        var extension = Path.GetExtension(ruta);
        var extensionValida = formatoEsperado switch
        {
            FormatoSalidaProto.Pdf => string.Equals(extension, ".pdf", StringComparison.OrdinalIgnoreCase),
            FormatoSalidaProto.Excel => string.Equals(extension, ".xlsx", StringComparison.OrdinalIgnoreCase),
            _ => string.Equals(extension, ".pdf", StringComparison.OrdinalIgnoreCase)
                 || string.Equals(extension, ".xlsx", StringComparison.OrdinalIgnoreCase),
        };
        if (!extensionValida)
        {
            throw new InvalidDataException("El archivo del reporte debe tener extensión .pdf o .xlsx según el formato elegido.");
        }

        ValidarSinEnlaceSimbolico(directorio);
        ValidarSinEnlaceSimbolico(ruta);
        return ruta;
    }

    private static void ValidarSinEnlaceSimbolico(string ruta)
    {
        if ((File.Exists(ruta) || Directory.Exists(ruta))
            && File.GetAttributes(ruta).HasFlag(FileAttributes.ReparsePoint))
        {
            throw new InvalidDataException("No se permiten enlaces simbólicos como destino de reportes.");
        }
    }

    private static bool EsTipoContenidoPermitido(string? tipoContenido, FormatoSalidaProto? formatoEsperado)
    {
        if (string.IsNullOrWhiteSpace(tipoContenido))
        {
            return false;
        }

        return formatoEsperado switch
        {
            FormatoSalidaProto.Pdf => string.Equals(tipoContenido, TipoContenidoPdf, StringComparison.OrdinalIgnoreCase),
            FormatoSalidaProto.Excel => string.Equals(tipoContenido, TipoContenidoExcel, StringComparison.OrdinalIgnoreCase),
            _ => string.Equals(tipoContenido, TipoContenidoPdf, StringComparison.OrdinalIgnoreCase)
                 || string.Equals(tipoContenido, TipoContenidoExcel, StringComparison.OrdinalIgnoreCase),
        };
    }

    private static void EliminarTemporalSeguro(string temporal)
    {
        try
        {
            if (File.Exists(temporal))
            {
                File.Delete(temporal);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Trace.TraceWarning("No se pudo eliminar el archivo temporal de reporte: {0}", ex.GetType().Name);
        }
    }

    private static string TraducirErrorRpc(RpcException ex) => ex.StatusCode switch
    {
        StatusCode.Unauthenticated => "Su sesión expiró o dejó de ser válida. Inicie sesión nuevamente.",
        StatusCode.PermissionDenied => "No tiene permisos para consultar o exportar este reporte.",
        StatusCode.Unavailable or StatusCode.DeadlineExceeded => "No se pudo conectar con el servidor para obtener el reporte. Intente nuevamente.",
        _ => "No se pudo completar la operación del reporte. Intente nuevamente.",
    };
}

/// <summary>Valores de una fila en el orden de columnas de la vista.</summary>
public sealed record FilaVistaReporte(string[] Celdas)
{
    public IReadOnlyList<CeldaVisualReporte> CeldasVisuales { get; init; } = [];
}
