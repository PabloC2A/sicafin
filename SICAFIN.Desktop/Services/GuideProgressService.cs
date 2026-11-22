using System.Text.Json;

namespace SICAFIN.Desktop.Services;

public sealed record GuideProgress(string LastStep, HashSet<string> Visited, bool Finished);

/// <summary>Avance de lectura por usuario, independiente de la configuración del negocio.</summary>
public sealed class GuideProgressService
{
    private readonly string? path;
    private readonly string? sugerenciasPath;
    private readonly Dictionary<string, GuideProgress> guides = [];
    private PreferenciasSugerencias sugerencias = new(false, []);
    public string? Warning { get; private set; }
    public bool SugerenciasActivas => sugerencias.Activas;

    public GuideProgressService(Guid userId, string? directory = null)
    {
        if (userId == Guid.Empty) return;
        path = Path.Combine(directory ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Sicafin", "guides"), userId.ToString("N") + ".json");
        sugerenciasPath = Path.ChangeExtension(path, ".sugerencias.json");
        CargarSugerencias(sugerenciasPath);
        try
        {
            if (!File.Exists(path)) return;
            var saved = JsonSerializer.Deserialize<Dictionary<string, GuideProgress>>(File.ReadAllText(path));
            if (saved is null || saved.Count > 16 || saved.Any(g => g.Value is null || g.Value.LastStep is null || g.Value.Visited is null || g.Value.Visited.Count > 128))
                throw new JsonException();
            foreach (var entry in saved) guides[entry.Key] = entry.Value;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        { Warning = "No se pudo recuperar el avance anterior. Puede comenzar las guías nuevamente."; }
    }

    public GuideProgress? Get(string guide) => guides.TryGetValue(guide, out var progress)
        ? progress with { Visited = new HashSet<string>(progress.Visited) } : null;

    public void Visit(string guide, string step)
    {
        var previous = Get(guide);
        var visited = previous?.Visited ?? [];
        visited.Add(step);
        guides[guide] = new GuideProgress(step, visited, previous?.Finished ?? false);
        Save();
    }

    public void Finish(string guide)
    {
        if (Get(guide) is { } progress) guides[guide] = progress with { Finished = true };
        Save();
    }

    public void Reset(string guide)
    {
        guides.Remove(guide);
        Save();
    }

    public bool PuedeSugerir(string ruta) => SugerenciasActivas && !sugerencias.Descartadas.Contains(ruta);

    public void ConfigurarSugerencias(bool activar)
    {
        if (SugerenciasActivas == activar) return;
        sugerencias = sugerencias with { Activas = activar };
        GuardarSugerencias();
    }

    public void DescartarSugerencia(string ruta)
    {
        if (sugerencias.Descartadas.Add(ruta)) GuardarSugerencias();
    }

    private void CargarSugerencias(string archivo)
    {
        try
        {
            if (!File.Exists(archivo)) return;
            var preferencias = JsonSerializer.Deserialize<PreferenciasSugerencias>(File.ReadAllText(archivo));
            if (preferencias?.Descartadas is null || preferencias.Descartadas.Count > 128) throw new JsonException();
            sugerencias = preferencias;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        { Warning = "No se pudieron recuperar las preferencias de sugerencias."; }
    }

    private void GuardarSugerencias()
    {
        if (sugerenciasPath is null) return;
        try
        {
            ArchivoPreferencias.Guardar(sugerenciasPath, sugerencias);
            Warning = null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { Warning = "No se pudo guardar esta preferencia. Se aplicará durante esta sesión."; }
    }

    private sealed record PreferenciasSugerencias(bool Activas, HashSet<string> Descartadas);

    private void Save()
    {
        if (path is null) return;
        try
        {
            ArchivoPreferencias.Guardar(path, guides);
            Warning = null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { Warning = "No se pudo guardar el avance en este equipo. Se conservará durante esta sesión."; }
    }
}
