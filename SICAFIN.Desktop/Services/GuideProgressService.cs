using System.Text.Json;

namespace SICAFIN.Desktop.Services;

public sealed record GuideProgress(string LastStep, HashSet<string> Visited, bool Finished);

/// <summary>Avance de lectura por usuario, independiente de la configuración del negocio.</summary>
public sealed class GuideProgressService
{
    private readonly string? path;
    private readonly Dictionary<string, GuideProgress> guides = [];
    public string? Warning { get; private set; }

    public GuideProgressService(Guid userId, string? directory = null)
    {
        if (userId == Guid.Empty) return;
        path = Path.Combine(directory ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Sicafin", "guides"), userId.ToString("N") + ".json");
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

    private void Save()
    {
        if (path is null) return;
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(temporary, JsonSerializer.Serialize(guides));
            File.Move(temporary, path, true);
            Warning = null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { Warning = "No se pudo guardar el avance en este equipo. Se conservará durante esta sesión."; }
        finally
        {
            try { if (File.Exists(temporary)) File.Delete(temporary); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }
}
