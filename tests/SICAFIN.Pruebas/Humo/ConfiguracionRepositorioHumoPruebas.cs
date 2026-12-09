using System.Text.Json;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Humo;

/// <summary>Protección de datos y configuración multi-agente desplegada en la raíz (U-00 CA-6).</summary>
[Trait("Categoria", "Humo")]
[Trait("Historia", "U-00")]
public sealed class ConfiguracionRepositorioHumoPruebas
{
    private static readonly string[] RutasProtegidas =
    [
        "Edit(**/database/**)",
        "Edit(**/docs/LICENCIAS_TERCEROS.md)",
        "Edit(**/00_gobernanza/**)",
        "Edit(**/01_diagramas/**)",
        "Edit(**/02_planificacion/**)",
        "Edit(**/03_datos/**)",
        "Edit(**/07_especificaciones_ia/**)",
        "Edit(**/08_agentes/**)",
        "Edit(**/10_producto/**)",
        "Edit(**/Leyes/**)",
    ];

    [Theory]
    [InlineData("SICAFIN.slnx")]
    [InlineData("SICAFIN.slnx.DotSettings")]
    [InlineData(".editorconfig")]
    [InlineData(".gitattributes")]
    [InlineData("AGENTS.md")]
    [InlineData("CLAUDE.md")]
    [InlineData(".claude/settings.json")]
    [InlineData(".claude/agents/producto.md")]
    [InlineData(".claude/agents/normativo.md")]
    [InlineData(".claude/agents/arquitecto.md")]
    [InlineData(".claude/agents/backend.md")]
    [InlineData(".claude/agents/sqlite-datos.md")]
    [InlineData(".claude/agents/frontend.md")]
    [InlineData(".claude/agents/qa.md")]
    [InlineData(".claude/agents/devops-release.md")]
    [InlineData(".claude/agents/revisor-critico.md")]
    [InlineData(".claude/commands/refinar-unidad.md")]
    [InlineData(".claude/commands/implementar-unidad.md")]
    [InlineData(".claude/commands/verificar-compuerta.md")]
    [InlineData(".claude/commands/auditar-pr.md")]
    [InlineData(".claude/commands/preparar-release-pr.md")]
    [InlineData(".agents/rules/sicafin-core.md")]
    [InlineData(".agents/hooks.json")]
    [InlineData(".agents/hooks/guard_seguridad.py")]
    [InlineData(".agents/hooks/check_encoding.py")]
    [InlineData(".agents/hooks/probar_hooks.py")]
    [InlineData(".agents/references/herramientas-mcp.md")]
    [InlineData(".mcp.example.json")]
    [InlineData(".agents/skills/sicafin-producto-normativo/SKILL.md")]
    [InlineData(".agents/skills/sicafin-implementacion/SKILL.md")]
    [InlineData(".agents/skills/sicafin-dotnet-hardening/SKILL.md")]
    [InlineData(".agents/skills/sicafin-dotnet-hardening/references/gotchas.md")]
    [InlineData(".agents/skills/sicafin-sqlite-regulatorio/SKILL.md")]
    [InlineData(".agents/skills/sicafin-frontend-avalonia/SKILL.md")]
    [InlineData(".agents/skills/sicafin-qa-pruebas/SKILL.md")]
    [InlineData(".agents/skills/sicafin-qa-pruebas/scripts/compuerta.ps1")]
    [InlineData(".agents/skills/sicafin-auditoria-adversarial/SKILL.md")]
    [InlineData(".agents/skills/sicafin-devops-operacion/SKILL.md")]
    [InlineData(".agents/skills/sicafin-solid/SKILL.md")]
    [InlineData(".agents/skills/sicafin-clean-architecture/SKILL.md")]
    [InlineData(".agents/skills/sicafin-clean-code/SKILL.md")]
    [InlineData(".agents/skills/sicafin-estilo/SKILL.md")]
    [InlineData(".agents/skills/sicafin-csharp14/SKILL.md")]
    [InlineData(".agents/skills/sicafin-patrones/SKILL.md")]
    [InlineData(".agents/skills/sicafin-asvs/SKILL.md")]
    [InlineData(".agents/skills/sicafin-gh/SKILL.md")]
    [InlineData(".agents/skills/sicafin-powershell/SKILL.md")]
    [InlineData(".agents/skills/sicafin-windows/SKILL.md")]
    [InlineData(".agents/skills/sicafin-sqlite3mc/SKILL.md")]
    [InlineData(".agents/skills/sicafin-dapper/SKILL.md")]
    [InlineData(".agents/skills/sicafin-mapperly/SKILL.md")]
    [InlineData(".agents/skills/sicafin-grpc/SKILL.md")]
    [InlineData(".agents/skills/sicafin-fscheck/SKILL.md")]
    [InlineData(".agents/skills/sicafin-xunit/SKILL.md")]
    [InlineData(".agents/skills/sicafin-questpdf/SKILL.md")]
    [InlineData(".agents/skills/sicafin-closedxml/SKILL.md")]
    [InlineData(".agents/skills/sicafin-argon2/SKILL.md")]
    [InlineData(".agents/skills/sicafin-sqlite-ado/SKILL.md")]
    [InlineData(".agents/skills/sicafin-avalonia/SKILL.md")]
    [InlineData(".agents/skills/sicafin-fluentavalonia/SKILL.md")]
    [InlineData(".agents/skills/sicafin-mvvm/SKILL.md")]
    [InlineData(".claude/skills/run-sicafin/SKILL.md")]
    [InlineData(".github/copilot-instructions.md")]
    [InlineData(".github/instructions/backend-dotnet.instructions.md")]
    [InlineData(".github/instructions/frontend-avalonia.instructions.md")]
    [InlineData(".github/instructions/sqlite-esquema.instructions.md")]
    [InlineData(".github/instructions/pruebas-xunit.instructions.md")]
    [InlineData(".github/agents/producto.agent.md")]
    [InlineData(".github/agents/normativo.agent.md")]
    [InlineData(".github/agents/arquitecto.agent.md")]
    [InlineData(".github/agents/backend.agent.md")]
    [InlineData(".github/agents/sqlite-datos.agent.md")]
    [InlineData(".github/agents/frontend.agent.md")]
    [InlineData(".github/agents/qa.agent.md")]
    [InlineData(".github/agents/devops-release.agent.md")]
    [InlineData(".github/agents/revisor-critico.agent.md")]
    [InlineData(".github/prompts/refinar-unidad.prompt.md")]
    [InlineData(".github/prompts/implementar-unidad.prompt.md")]
    [InlineData(".github/prompts/verificar-compuerta.prompt.md")]
    [InlineData(".github/prompts/auditar-pr.prompt.md")]
    [InlineData(".github/prompts/preparar-release-pr.prompt.md")]
    [InlineData(".gitignore")]
    [InlineData("database/sqlite/LEEME.md")]
    [InlineData("database/sqlite/caja-inicial.db")]
    [InlineData("docs/LICENCIAS_TERCEROS.md")]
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

        Assert.All(RutasProtegidas, regla => Assert.Contains(regla, prohibidas));
    }

    [Fact]
    [Trait("Criterio", "U-00/CA-6")]
    public void Codeowners_AsignaLosDatosAlPropietario()
    {
        var reglas = File.ReadAllLines(RutasRepositorio.Ruta(".github", "CODEOWNERS"))
            .Where(l => !string.IsNullOrWhiteSpace(l) && !l.TrimStart().StartsWith('#'))
            .Select(l => l.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .ToArray();

        Assert.Contains(reglas, r => r[0] == "/database/**" && r.Contains("@PabloC2A"));
        Assert.Contains(reglas, r => r[0] == "/docs/LICENCIAS_TERCEROS.md" && r.Contains("@PabloC2A"));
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
        Assert.Contains("dotnet format SICAFIN.slnx --verify-no-changes", flujo, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "U-00/CA-8")]
    public void Gitignore_NoExcluyeCodigoNiLaBaseEntregada()
    {
        var reglas = File.ReadAllLines(RutasRepositorio.Ruta(".gitignore"))
            .Select(l => l.Trim())
            .Where(l => l.Length > 0 && !l.StartsWith('#'))
            .ToArray();

        Assert.DoesNotContain(reglas, r => r is "src/" or "/src/" or "tests/" or "/tests/" or "*.db" or "database/" or "/database/" or "*.DotSettings");
    }

    [Fact]
    [Trait("Criterio", "U-00/CA-6")]
    public void Readme_RemiteAAgentsYALasEspecificaciones()
    {
        var readme = File.ReadAllText(RutasRepositorio.Ruta("README.md"));

        Assert.Contains("AGENTS.md", readme, StringComparison.Ordinal);
        Assert.Contains("07_especificaciones_ia", readme, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "U-00/CA-6")]
    public void ConfiguracionAgentes_RespetaPresupuestoDeContexto()
    {
        var agentsBytes = new FileInfo(RutasRepositorio.Ruta("AGENTS.md")).Length;
        Assert.InRange(agentsBytes, 1, 6_000);

        var carpetaReglas = RutasRepositorio.Ruta(".agents", "rules");
        var totalReglas = Directory.EnumerateFiles(carpetaReglas, "*.md", SearchOption.TopDirectoryOnly)
            .Sum(static ruta => new FileInfo(ruta).Length);

        Assert.InRange(agentsBytes + totalReglas, 1, 9_000);
    }

    [Fact]
    [Trait("Criterio", "U-00/CA-6")]
    public void ConfiguracionMcp_NoIncluyePuertosLocalesNiTransporteSse()
    {
        Assert.False(File.Exists(RutasRepositorio.Ruta(".agents", "mcp_config.json")));

        var archivosMcp = Directory.EnumerateFiles(RutasRepositorio.Raiz, ".mcp*.json", SearchOption.TopDirectoryOnly)
            .Concat(Directory.EnumerateFiles(RutasRepositorio.Ruta(".agents"), "*mcp*.json", SearchOption.AllDirectories))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        Assert.NotEmpty(archivosMcp);
        foreach (var ruta in archivosMcp)
        {
            var contenido = File.ReadAllText(ruta);
            using var json = JsonDocument.Parse(contenido);
            Assert.Equal(JsonValueKind.Object, json.RootElement.ValueKind);
            Assert.DoesNotContain("127.0.0.1", contenido, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("localhost:", contenido, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("/sse", contenido, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    [Trait("Criterio", "U-00/CA-6")]
    public void HooksAgentes_SonJsonValidosYRegistranGuardas()
    {
        var hooksAntigravity = File.ReadAllText(RutasRepositorio.Ruta(".agents", "hooks.json"));
        using (var doc = JsonDocument.Parse(hooksAntigravity))
        {
            Assert.Equal(JsonValueKind.Object, doc.RootElement.ValueKind);
        }

        Assert.Contains("guard_seguridad.py", hooksAntigravity, StringComparison.Ordinal);
        Assert.Contains("check_encoding.py", hooksAntigravity, StringComparison.Ordinal);

        var settingsClaude = File.ReadAllText(RutasRepositorio.Ruta(".claude", "settings.json"));
        using (var doc = JsonDocument.Parse(settingsClaude))
        {
            var hooks = doc.RootElement.GetProperty("hooks");
            Assert.True(hooks.TryGetProperty("PreToolUse", out _));
            Assert.True(hooks.TryGetProperty("PostToolUse", out _));
        }

        Assert.Contains("guard_seguridad.py", settingsClaude, StringComparison.Ordinal);
        Assert.Contains("check_encoding.py", settingsClaude, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "U-00/CA-6")]
    public void SkillsDelProyecto_TienenFrontmatterValidoYVersionado()
    {
        var carpetaSkills = RutasRepositorio.Ruta(".agents", "skills");
        var directorios = Directory.GetDirectories(carpetaSkills);
        Assert.NotEmpty(directorios);

        foreach (var dir in directorios)
        {
            var nombre = Path.GetFileName(dir);
            var rutaSkill = Path.Combine(dir, "SKILL.md");
            Assert.True(File.Exists(rutaSkill), $"Falta SKILL.md en {nombre}.");

            var lineas = File.ReadAllLines(rutaSkill);
            Assert.True(lineas.Length >= 5 && lineas[0].Trim() == "---", $"{nombre} debe iniciar con frontmatter YAML.");

            var cierre = Array.FindIndex(lineas, 1, static l => l.Trim() == "---");
            Assert.True(cierre > 1, $"{nombre} no cierra su frontmatter YAML.");

            var frontmatter = string.Join('\n', lineas[1..cierre]);
            Assert.Contains($"name: {nombre}", frontmatter, StringComparison.Ordinal);
            Assert.Contains("description:", frontmatter, StringComparison.Ordinal);

            if (nombre.StartsWith("sicafin-", StringComparison.Ordinal))
            {
                var lineaDesc = lineas[1..cierre].FirstOrDefault(static l => l.StartsWith("description:", StringComparison.Ordinal));
                Assert.NotNull(lineaDesc);
                Assert.StartsWith("description: \"Trigger:", lineaDesc, StringComparison.Ordinal);
                Assert.Contains("version:", frontmatter, StringComparison.Ordinal);
            }
        }
    }
}
