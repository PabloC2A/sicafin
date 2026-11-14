using System.Xml.Linq;

namespace SICAFIN.Tests.Desktop.Controles;

public sealed class IconosAccionesFitnessTests
{
    [Fact]
    public void AccionesEquivalentesUsanElRecursoCompartidoEnTodoElFrontend()
    {
        var root = Path.Combine(RepoRoot.Encontrar(), "SICAFIN.Desktop");
        var inspected = 0;
        foreach (var file in Directory.EnumerateFiles(root, "*.axaml", SearchOption.AllDirectories)
                     .Where(p => !p.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar, StringComparison.Ordinal)
                              && !p.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar, StringComparison.Ordinal)))
        {
            var document = XDocument.Load(file);
            foreach (var button in document.Descendants().Where(e => e.Name.LocalName == "Button"))
            {
                var command = button.Attribute("Command")?.Value ?? "";
                var key = command.Contains("Editar", StringComparison.Ordinal) ? "ActionIconEdit"
                    : command.Contains("Eliminar", StringComparison.Ordinal) ? "ActionIconDelete"
                    : command.Contains("Desactivar", StringComparison.Ordinal) ? "ActionIconDeactivate"
                    : command.Contains("Reactivar", StringComparison.Ordinal) ? "ActionIconReactivate"
                    : command.Contains("Actualizar", StringComparison.Ordinal) || command.Contains("Refrescar", StringComparison.Ordinal) || command.Contains("Recargar", StringComparison.Ordinal) ? "ActionIconRefresh" : null;
                if (key is null) continue;
                foreach (var icon in button.Descendants().Where(e => e.Name.LocalName is "MaterialIcon" or "IconLabel"))
                {
                    var value = (icon.Attribute("Kind") ?? icon.Attribute("Icon"))?.Value;
                    Assert.True(value == "{StaticResource " + key + "}", $"{Path.GetRelativePath(root, file)}: {command} debe usar {key}, encontrado {value}.");
                    inspected++;
                }
            }
        }
        Assert.True(inspected >= 25, "Debe inspeccionarse el conjunto de acciones de las pantallas actuales.");
    }
}
