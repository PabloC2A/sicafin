using System;
using System.IO;
using System.Text.Json;
using Avalonia.Styling;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace SICAFIN.Desktop.Services;

public enum AppearanceMode { Light, Dark, System }

public interface IAppearanceService
{
    AppearanceMode Mode { get; }
    void Apply();
    string? SetMode(AppearanceMode mode);
}

/// <summary>Preferencia local de este equipo; no modifica la sesión ni los datos financieros.</summary>
public sealed partial class AppearanceService : IAppearanceService
{
    private readonly string path;
    private readonly ILogger<AppearanceService> logger;
    public AppearanceMode Mode { get; private set; } = AppearanceMode.Light;

    public AppearanceService(ILogger<AppearanceService>? logger = null)
        : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Sicafin", "appearance.json"), logger) { }

    public AppearanceService(string path, ILogger<AppearanceService>? logger = null)
    {
        this.path = path;
        this.logger = logger ?? NullLogger<AppearanceService>.Instance;
        try
        {
            if (File.Exists(path))
            {
                var preference = JsonSerializer.Deserialize<Preference>(File.ReadAllText(path));
                if (Enum.TryParse<AppearanceMode>(preference?.Mode, out var mode) && Enum.IsDefined(mode))
                    Mode = mode;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            LogReadFailure(this.logger, ex);
        }
    }

    public void Apply()
    {
        if (Avalonia.Application.Current is { } app)
            app.RequestedThemeVariant = Mode switch
            {
                AppearanceMode.Dark => ThemeVariant.Dark,
                AppearanceMode.System => ThemeVariant.Default,
                _ => ThemeVariant.Light,
            };
    }

    public string? SetMode(AppearanceMode mode)
    {
        if (!Enum.IsDefined(mode)) throw new ArgumentOutOfRangeException(nameof(mode));
        Mode = mode;
        Apply();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            var temporary = path + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(new Preference(mode.ToString())));
            File.Move(temporary, path, overwrite: true);
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogSaveFailure(logger, ex);
            return "El tema se aplicó, pero no pudo guardarse para el próximo inicio.";
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "No se pudo leer la preferencia de apariencia; se usará modo claro.")]
    private static partial void LogReadFailure(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "No se pudo guardar la preferencia de apariencia.")]
    private static partial void LogSaveFailure(ILogger logger, Exception exception);

    private sealed record Preference(string Mode);
}
