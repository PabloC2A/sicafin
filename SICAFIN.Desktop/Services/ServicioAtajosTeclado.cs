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
    string Mostrar(string texto);
    string TextoAyuda { get; }
}

public sealed partial class ServicioAtajosTeclado : IServicioAtajosTeclado
{
    public static readonly IReadOnlyDictionary<string, string> Predeterminados = new Dictionary<string, string>
    {
        ["Search"] = "Ctrl+K", ["Socios"] = "Ctrl+Alt+S", ["Caja"] = "Ctrl+Alt+V",
        ["Cobro"] = "Ctrl+Alt+C", ["Help"] = "F1"
    };
    private readonly bool esMac;
    private readonly string path;
    private readonly ILogger<ServicioAtajosTeclado> logger;
    public IReadOnlyDictionary<string, string> Atajos { get; private set; } = new Dictionary<string, string>(Predeterminados);
    public bool EnterAvanza { get; private set; }

    public ServicioAtajosTeclado(ILogger<ServicioAtajosTeclado>? logger = null) : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Sicafin", "keyboard.json"), logger) { }
    public ServicioAtajosTeclado(string path, ILogger<ServicioAtajosTeclado>? logger = null) : this(path, OperatingSystem.IsMacOS(), logger) { }
    internal ServicioAtajosTeclado(string path, bool esMac, ILogger<ServicioAtajosTeclado>? logger = null)
    {
        this.esMac = esMac;
        this.path = path;
        this.logger = logger ?? NullLogger<ServicioAtajosTeclado>.Instance;
        try
        {
            if (File.Exists(path) && JsonSerializer.Deserialize<Preference>(File.ReadAllText(path)) is { } saved && Validar(saved.Bindings, esMac) is null)
            { Atajos = saved.Bindings.ToDictionary(p => p.Key, p => Normalizar(p.Value, esMac).ToString()); EnterAvanza = saved.EnterAdvances; }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { LogReadFailure(this.logger, ex); }
        PublicarIndicaciones();
    }

    public static string? Validar(IReadOnlyDictionary<string, string>? atajos) => Validar(atajos, OperatingSystem.IsMacOS());

    internal static string? Validar(IReadOnlyDictionary<string, string>? atajos, bool esMac)
    {
        if (atajos is null || atajos.Count != Predeterminados.Count || Predeterminados.Keys.Any(k => !atajos.ContainsKey(k))) return "Faltan acciones de teclado.";
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var text in atajos.Values)
        {
            KeyGesture gesture;
            try { gesture = Normalizar(text, esMac); }
            catch (Exception ex) when (ex is ArgumentException or FormatException) { return "La combinación de teclas no es válida."; }
            if (!EsPermitido(gesture)) return esMac ? "Usa Cmd+Alt, Cmd+Shift o una tecla F. Tab, Enter, Escape y las teclas de edición se conservan." : "Usa Ctrl+Alt, Ctrl+Shift o una tecla F. Tab, Enter, Escape y las teclas de edición se conservan.";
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
        if (Validar(atajos, esMac) is { } error) return error;
        var normalized = atajos.ToDictionary(p => p.Key, p => Normalizar(p.Value, esMac).ToString());
        try
        {
            ArchivoPreferencias.Guardar(path, new Preference(normalized, enterAvanza));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogSaveFailure(logger, ex);
            return "No se pudo guardar. Las preferencias anteriores se conservan.";
        }
        Atajos = normalized; EnterAvanza = enterAvanza; PublicarIndicaciones();
        return null;
    }

    private static KeyGesture Normalizar(string texto, bool esMac)
    {
        var gesto = KeyGesture.Parse(texto);
        var modificadores = gesto.KeyModifiers;
        if (esMac && (modificadores & KeyModifiers.Meta) != 0 && (modificadores & KeyModifiers.Control) == 0)
            modificadores = (modificadores & ~KeyModifiers.Meta) | KeyModifiers.Control;
        return new KeyGesture(gesto.Key, modificadores);
    }

    private KeyGesture GestoFisico(string texto)
    {
        var gesto = Normalizar(texto, esMac);
        var modificadores = gesto.KeyModifiers;
        if (esMac && (modificadores & KeyModifiers.Control) != 0 && (modificadores & KeyModifiers.Meta) == 0)
            modificadores = (modificadores & ~KeyModifiers.Control) | KeyModifiers.Meta;
        return new KeyGesture(gesto.Key, modificadores);
    }

    public string Mostrar(string texto) => esMac ? GestoFisico(texto).ToString().Replace("Meta", "Cmd", StringComparison.Ordinal) : GestoFisico(texto).ToString();
    public string TextoAyuda => esMac ? "Usa Cmd+Alt, Cmd+Shift o una tecla F; se evitan atajos de edición y combinaciones repetidas." : "Usa Ctrl+Alt, Ctrl+Shift o una tecla F; se evitan atajos de edición y combinaciones repetidas.";
    public string? Resolver(KeyEventArgs evento) => Atajos.FirstOrDefault(p => GestoFisico(p.Value).Matches(evento)).Key;
    private void PublicarIndicaciones()
    {
        foreach (var item in Atajos)
            SICAFIN.Desktop.Presentation.Lifecycle.AdaptadorUiAvalonia.AplicarRecurso("Shortcut." + item.Key, Mostrar(item.Value));
    }
    private sealed record Preference(Dictionary<string, string> Bindings, bool EnterAdvances);

    [LoggerMessage(Level = LogLevel.Warning, Message = "No se pudieron leer los atajos; se usarán los valores predeterminados.")]
    private static partial void LogReadFailure(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "No se pudieron guardar los atajos.")]
    private static partial void LogSaveFailure(ILogger logger, Exception exception);
}
