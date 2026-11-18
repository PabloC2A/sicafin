using System.ComponentModel;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;

namespace SICAFIN.Desktop.Services;

public interface IExportadorReportes
{
    Task<string> GuardarYAbrirAsync(byte[] contenido, string nombreArchivo, CancellationToken ct);
}

/// <summary>Guarda el reporte y solicita su apertura a la ventana actual de Avalonia.</summary>
public sealed class ExportadorReportes : IExportadorReportes
{
    private readonly Func<string> carpeta;
    private readonly Func<string, Task<bool>> abrir;

    public ExportadorReportes() : this(ObtenerCarpeta, AbrirAsync) { }

    internal ExportadorReportes(Func<string> carpeta, Func<string, Task<bool>> abrir)
    {
        this.carpeta = carpeta;
        this.abrir = abrir;
    }

    public async Task<string> GuardarYAbrirAsync(byte[] contenido, string nombreArchivo, CancellationToken ct)
    {
        var ruta = await GuardadorReportes.GuardarAsync(contenido, nombreArchivo, carpeta, ct);
        ct.ThrowIfCancellationRequested();
        try { await abrir(ruta); }
        catch (Win32Exception) { /* El archivo queda disponible aunque no haya visor asociado. */ }
        return ruta;
    }

    private static string ObtenerCarpeta() => ResolverCarpetaDestino(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"),
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));

    internal static string ResolverCarpetaDestino(string descargas, string localAppData)
    {
        if (Directory.Exists(descargas))
        {
            return descargas;
        }

        var reportes = Path.Combine(localAppData, "Sicafin", "Reportes");
        Directory.CreateDirectory(reportes);
        return reportes;
    }

    private static Task<bool> AbrirAsync(string ruta)
        => Avalonia.Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime { MainWindow: { } ventana }
            ? ventana.Launcher.LaunchFileInfoAsync(new FileInfo(ruta))
            : Task.FromResult(false);
}
