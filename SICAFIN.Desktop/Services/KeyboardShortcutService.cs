using System.Text.Json;
using Avalonia.Input;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace SICAFIN.Desktop.Services;

public interface IKeyboardShortcutService
{
    IReadOnlyDictionary<string, string> Bindings { get; }
    bool EnterAdvances { get; }
    string? Save(IReadOnlyDictionary<string, string> bindings, bool enterAdvances);
    string? Match(KeyEventArgs e);
}

public sealed partial class KeyboardShortcutService : IKeyboardShortcutService
{
    public static readonly IReadOnlyDictionary<string, string> Defaults = new Dictionary<string, string>
    {
        ["Search"] = "Ctrl+K", ["Socios"] = "Ctrl+Alt+S", ["Caja"] = "Ctrl+Alt+V",
        ["Cobro"] = "Ctrl+Alt+C", ["Help"] = "F1"
    };
    private readonly string path;
    private readonly ILogger<KeyboardShortcutService> logger;
    public IReadOnlyDictionary<string, string> Bindings { get; private set; } = new Dictionary<string, string>(Defaults);
    public bool EnterAdvances { get; private set; }

    public KeyboardShortcutService(ILogger<KeyboardShortcutService>? logger = null) : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Sicafin", "keyboard.json"), logger) { }
    public KeyboardShortcutService(string path, ILogger<KeyboardShortcutService>? logger = null)
    {
        this.path = path;
        this.logger = logger ?? NullLogger<KeyboardShortcutService>.Instance;
        try
        {
            if (File.Exists(path) && JsonSerializer.Deserialize<Preference>(File.ReadAllText(path)) is { } saved && Validate(saved.Bindings) is null)
            { Bindings = saved.Bindings; EnterAdvances = saved.EnterAdvances; }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { LogReadFailure(this.logger, ex); }
        PublishHints();
    }

    public static string? Validate(IReadOnlyDictionary<string, string>? bindings)
    {
        if (bindings is null || bindings.Count != Defaults.Count || Defaults.Keys.Any(k => !bindings.ContainsKey(k))) return "Faltan acciones de teclado.";
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var text in bindings.Values)
        {
            KeyGesture gesture;
            try { gesture = KeyGesture.Parse(text); }
            catch (Exception ex) when (ex is ArgumentException or FormatException) { return "La combinación de teclas no es válida."; }
            if (!IsAllowed(gesture)) return "Usa Ctrl+Alt, Ctrl+Shift o una tecla F. Tab, Enter, Escape y las teclas de edición se conservan.";
            if (!used.Add(gesture.ToString())) return "Dos acciones tienen el mismo atajo. Elige combinaciones distintas.";
        }
        return null;
    }

    private static bool IsAllowed(KeyGesture g)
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

    public string? Save(IReadOnlyDictionary<string, string> bindings, bool enterAdvances)
    {
        if (Validate(bindings) is { } error) return error;
        var normalized = bindings.ToDictionary(p => p.Key, p => KeyGesture.Parse(p.Value).ToString());
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(new Preference(normalized, enterAdvances)));
            File.Move(path + ".tmp", path, true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogSaveFailure(logger, ex);
            return "No se pudo guardar. Las preferencias anteriores se conservan.";
        }
        Bindings = normalized; EnterAdvances = enterAdvances; PublishHints();
        return null;
    }

    public string? Match(KeyEventArgs e) => Bindings.FirstOrDefault(p => KeyGesture.Parse(p.Value).Matches(e)).Key;
    private void PublishHints()
    {
        if (Avalonia.Application.Current is not { } app) return;
        foreach (var item in Bindings) app.Resources["Shortcut." + item.Key] = item.Value;
    }
    private sealed record Preference(Dictionary<string, string> Bindings, bool EnterAdvances);

    [LoggerMessage(Level = LogLevel.Warning, Message = "No se pudieron leer los atajos; se usarán los valores predeterminados.")]
    private static partial void LogReadFailure(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "No se pudieron guardar los atajos.")]
    private static partial void LogSaveFailure(ILogger logger, Exception exception);
}
