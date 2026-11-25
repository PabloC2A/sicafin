using System.Text.Json;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Humo;

/// <summary>Protección de datos y configuración multi-agente desplegada en la raíz (U-00 CA-6).</summary>
[Trait("Categoria", "Humo")]
[Trait("Historia", "U-00")]
public sealed class ConfiguracionRepositorioHumoPruebas
{
    private static readonly string[] CarpetasProtegidas =
        ["00_gobernanza", "01_diagramas", "02_planificacion", "03_datos", "07_especificaciones_ia", "08_agentes", "10_producto", "Leyes"];

    [Theory]
    [InlineData("AGENTS.md")]
    [InlineData("CLAUDE.md")]
    [InlineData(".claude/settings.json")]
    [InlineData(".claude/agents/arquitecto.md")]
    [InlineData(".claude/agents/revisor-critico.md")]
    [InlineData(".agents/rules/sicafin-core.md")]
    [InlineData(".agents/rules/sicafin-egm-calidad.md")]
    [InlineData(".agents/skills/sicafin-implementacion/SKILL.md")]
    [InlineData(".github/copilot-instructions.md")]
    [InlineData(".github/instructions/backend-dotnet.instructions.md")]
    [InlineData(".github/agents/revisor-critico.agent.md")]
    [InlineData(".gitignore")]
    [InlineData("sqlite/LEEME.md")]
    [InlineData(".github/CODEOWNERS")]
    [InlineData(".github/workflows/ci.yml")]
    [InlineData("docs/adr/ADR-001_base-en-equipo-principal.md")]
    [InlineData("README.md")]
    [InlineData("global.json")]
    [Trait("Criterio", "U-00/CA-6")]
    public void ArchivoDelRepositorio_Existe(string ruta) =>
        Assert.True(File.Exists(RutasRepositorio.Ruta(ruta.Split('/'))), $"Falta {ruta}.");

    [Fact]
    [Trait("Criterio", "U-00/CA-6")]
    public void ReglasDeClaude_ProhibenEditarLasCarpetasProtegidas()
    {
        using var documento = JsonDocument.Parse(File.ReadAllText(RutasRepositorio.Ruta(".claude", "settings.json")));
        var prohibidas = documento.RootElement.GetProperty("permissions").GetProperty("deny")
            .EnumerateArray().Select(e => e.GetString()).ToHashSet(StringComparer.Ordinal);

        Assert.All(CarpetasProtegidas, c => Assert.Contains($"Edit(**/{c}/**)", prohibidas));
    }

    [Fact]
    [Trait("Criterio", "U-00/CA-6")]
    public void Codeowners_AsignaLosDatosAlPropietario()
    {
        var reglas = File.ReadAllLines(RutasRepositorio.Ruta(".github", "CODEOWNERS"))
            .Where(l => !string.IsNullOrWhiteSpace(l) && !l.TrimStart().StartsWith('#'))
            .Select(l => l.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .ToArray();

        Assert.Contains(reglas, r => r[0] == "/03_datos/**" && r.Contains("@PabloC2A"));
        Assert.Contains(reglas, r => r[0] == "/00_gobernanza/**" && r.Contains("@PabloC2A"));
        Assert.Contains(reglas, r => r[0] == "/.github/workflows/**" && r.Contains("@PabloC2A"));
    }

    [Fact]
    [Trait("Criterio", "U-00/CA-6")]
    public void Integracion_TieneElTrabajoBloqueanteProteccionDatos()
    {
        var flujo = File.ReadAllText(RutasRepositorio.Ruta(".github", "workflows", "ci.yml"));

        Assert.Contains("proteccion-datos:", flujo, StringComparison.Ordinal);
        Assert.Contains("-warnaserror", flujo, StringComparison.Ordinal);
        Assert.Contains("--locked-mode", flujo, StringComparison.Ordinal);
        Assert.Contains("dotnet format SICAFIN.sln --verify-no-changes", flujo, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "U-00/CA-8")]
    public void Gitignore_NoExcluyeCodigoNiLaBaseEntregada()
    {
        var reglas = File.ReadAllLines(RutasRepositorio.Ruta(".gitignore"))
            .Select(l => l.Trim())
            .Where(l => l.Length > 0 && !l.StartsWith('#'))
            .ToArray();

        Assert.DoesNotContain(reglas, r => r is "src/" or "/src/" or "tests/" or "/tests/" or "*.db" or "03_datos/");
    }

    [Fact]
    [Trait("Criterio", "U-00/CA-6")]
    public void Readme_RemiteAAgentsYALasEspecificaciones()
    {
        var readme = File.ReadAllText(RutasRepositorio.Ruta("README.md"));

        Assert.Contains("AGENTS.md", readme, StringComparison.Ordinal);
        Assert.Contains("07_especificaciones_ia", readme, StringComparison.Ordinal);
    }
}
