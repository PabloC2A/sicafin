using System.Text.Json;
using Avalonia.Input;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace SICAFIN.Desktop.Services;

public interface IServicioAtajosTeclado
{
    IReadOnlyDictionary<string, string> Atajos { get; }
    bool EnterAvanza { get; }
    string? Guardar(IReadOnlyDictionary<string, string> atajos, bool enterAvanza);
    string? Resolver(KeyEventArgs evento);
}

public sealed partial class ServicioAtajosTeclado : IServicioAtajosTeclado
{
    public static readonly IReadOnlyDictionary<string, string> Predeterminados = new Dictionary<string, string>
    {
        ["Search"] = "Ctrl+K", ["Socios"] = "Ctrl+Alt+S", ["Caja"] = "Ctrl+Alt+V",
        ["Cobro"] = "Ctrl+Alt+C", ["Help"] = "F1"
    };
    private readonly string path;
    private readonly ILogger<ServicioAtajosTeclado> logger;
    public IReadOnlyDictionary<string, string> Atajos { get; private set; } = new Dictionary<string, string>(Predeterminados);
    public bool EnterAvanza { get; private set; }

    public ServicioAtajosTeclado(ILogger<ServicioAtajosTeclado>? logger = null) : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Sicafin", "keyboard.json"), logger) { }
    public ServicioAtajosTeclado(string path, ILogger<ServicioAtajosTeclado>? logger = null)
    {
        this.path = path;
        this.logger = logger ?? NullLogger<ServicioAtajosTeclado>.Instance;
        try
        {
            if (File.Exists(path) && JsonSerializer.Deserialize<Preference>(File.ReadAllText(path)) is { } saved && Validar(saved.Bindings) is null)
            { Atajos = saved.Bindings; EnterAvanza = saved.EnterAdvances; }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { LogReadFailure(this.logger, ex); }
        PublicarIndicaciones();
    }

    public static string? Validar(IReadOnlyDictionary<string, string>? atajos)
    {
        if (atajos is null || atajos.Count != Predeterminados.Count || Predeterminados.Keys.Any(k => !atajos.ContainsKey(k))) return "Faltan acciones de teclado.";
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var text in atajos.Values)
        {
            KeyGesture gesture;
            try { gesture = KeyGesture.Parse(text); }
            catch (Exception ex) when (ex is ArgumentException or FormatException) { return "La combinación de teclas no es válida."; }
            if (!EsPermitido(gesture)) return "Usa Ctrl+Alt, Ctrl+Shift o una tecla F. Tab, Enter, Escape y las teclas de edición se conservan.";
            if (!used.Add(gesture.ToString())) return "Dos acciones tienen el mismo atajo. Elige combinaciones distintas.";
        }
        return null;
    }

    private static bool EsPermitido(KeyGesture g)
    {
        if (g.Key is Key.None or Key.Tab or Key.Enter or Key.Escape or Key.Space or Key.Back or Key.Delete
            or Key.Left or Key.Right or Key.Up or Key.Down or Key.LeftCtrl or Key.RightCtrl
            or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin) return false;
        if ((g.KeyModifiers & KeyModifiers.Meta) != 0) return false;
        if (g.KeyModifiers == KeyModifiers.None) return g.Key >= Key.F1 && g.Key <= Key.F12 && g.Key is not (Key.F4 or Key.F10);
        if (g.KeyModifiers == KeyModifiers.Control && g.Key == Key.K) return true;
        return g.KeyModifiers == (KeyModifiers.Control | KeyModifiers.Alt)
            || (g.KeyModifiers == (KeyModifiers.Control | KeyModifiers.Shift) && g.Key is not (Key.C or Key.V or Key.X or Key.Z or Key.A));
    }

    public string? Guardar(IReadOnlyDictionary<string, string> atajos, bool enterAvanza)
    {
        if (Validar(atajos) is { } error) return error;
        var normalized = atajos.ToDictionary(p => p.Key, p => KeyGesture.Parse(p.Value).ToString());
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(new Preference(normalized, enterAvanza)));
            File.Move(path + ".tmp", path, true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogSaveFailure(logger, ex);
            return "No se pudo guardar. Las preferencias anteriores se conservan.";
        }
        Atajos = normalized; EnterAvanza = enterAvanza; PublicarIndicaciones();
        return null;
    }

    public string? Resolver(KeyEventArgs evento) => Atajos.FirstOrDefault(p => KeyGesture.Parse(p.Value).Matches(evento)).Key;
    private void PublicarIndicaciones()
    {
        if (Avalonia.Application.Current is not { } app) return;
        foreach (var item in Atajos) app.Resources["Shortcut." + item.Key] = item.Value;
    }
    private sealed record Preference(Dictionary<string, string> Bindings, bool EnterAdvances);

    [LoggerMessage(Level = LogLevel.Warning, Message = "No se pudieron leer los atajos; se usarán los valores predeterminados.")]
    private static partial void LogReadFailure(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "No se pudieron guardar los atajos.")]
    private static partial void LogSaveFailure(ILogger logger, Exception exception);
}
