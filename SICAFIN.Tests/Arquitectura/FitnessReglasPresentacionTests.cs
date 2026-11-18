using System.Text.RegularExpressions;

namespace SICAFIN.Tests.Arquitectura;

/// <summary>
/// Fitness functions de reglas de negocio en presentación: los estados se consultan
/// con los flags de los DTO, la fecha sale de IFechaOperativa y el turno es el del
/// operador. Falla el build si reaparecen los antipatrones.
/// </summary>
public sealed partial class FitnessReglasPresentacionTests
{
    private static readonly string[] CarpetasPresentacion = ["ViewModels", "Shell", "Navigation"];

    private static IEnumerable<(string Archivo, string[] Lineas)> Fuentes()
    {
        string raiz = RepoRoot.Encontrar();
        return CarpetasPresentacion
            .SelectMany(c => Directory.GetFiles(Path.Combine(raiz, "SICAFIN.Desktop", c), "*.cs", SearchOption.AllDirectories))
            .Select(f => (Path.GetFileName(f), File.ReadAllLines(f)));
    }

    private static List<string> Buscar(Regex patron) =>
        Fuentes()
            .SelectMany(f => f.Lineas.Select((l, i) => (f.Archivo, Linea: i + 1, Texto: l)))
            .Where(x => patron.IsMatch(x.Texto))
            .Select(x => $"{x.Archivo}:{x.Linea}: {x.Texto.Trim()}")
            .ToList();

    [GeneratedRegex(@"(\.|\b)Estado\s*(==|!=|\bis(\s+not)?\s*\(?)\s*""|\{\s*[^};]*\bEstado\s*:\s*(not\s+)?""")]
    private static partial Regex ComparacionEstadoConLiteral();

    [GeneratedRegex(@"\b[Ee]stado\s+switch\b|\bswitch\s*\([^)\r\n]*\b[Ee]stado\b")]
    private static partial Regex SwitchSobreEstado();

    [GeneratedRegex(@"(^|[{,])\s*""[^""]*""(\s+or\s+""[^""]*"")*\s*=>|\bcase\s+""[^""]*""\s*:")]
    private static partial Regex BrazoConLiteral();

    [GeneratedRegex(@"\bDateTime(Offset)?\.(Now|Today|UtcNow)\b")]
    private static partial Regex RelojDelSistema();

    [GeneratedRegex(@"ListarTurnos\([^)]*(SoloAbiertos:\s*true|,\s*true\s*\))")]
    private static partial Regex CualquierTurnoAbierto();

    [Fact]
    public void Presentacion_NoComparaEstadosContraStrings()
    {
        Assert.Empty(Buscar(ComparacionEstadoConLiteral()));
    }

    [Fact]
    public void Presentacion_LosSwitchDeEstadoUsanNombresDelDominio()
    {
        var violaciones = new List<string>();
        foreach (var (archivo, lineas) in Fuentes())
        {
            for (int i = 0; i < lineas.Length; i++)
            {
                if (!SwitchSobreEstado().IsMatch(lineas[i]))
                    continue;

                for (int j = i; j < lineas.Length; j++)
                {
                    if (BrazoConLiteral().IsMatch(lineas[j]))
                        violaciones.Add($"{archivo}:{j + 1}: {lineas[j].Trim()}");
                    if (lineas[j].Contains("};", StringComparison.Ordinal))
                        break;
                }
            }
        }

        Assert.Empty(violaciones);
    }

    [Fact]
    public void Presentacion_UsaLaFechaOperativaYNoElRelojDelSistema()
    {
        Assert.Empty(Buscar(RelojDelSistema()));
    }

    [Fact]
    public void Presentacion_NoTomaCualquierTurnoAbierto()
    {
        // CajaAperturaViewModel consulta los turnos abiertos para mostrar ocupación de cajas y cajeros antes de abrir uno nuevo.
        var violaciones = Buscar(CualquierTurnoAbierto())
            .Where(v => !v.StartsWith("CajaAperturaViewModel.cs:", StringComparison.Ordinal));
        Assert.Empty(violaciones);
    }
}
