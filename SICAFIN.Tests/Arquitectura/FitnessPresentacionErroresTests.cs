using System.Text.RegularExpressions;

namespace SICAFIN.Tests.Arquitectura;

/// <summary>
/// Fitness functions del manejo de errores y del ciclo de vida en presentación
/// (docs 02.1 §5, 02.4 §1.1 y 03.4): falla el build si reaparecen los antipatrones.
/// </summary>
public sealed partial class FitnessPresentacionErroresTests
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

    [GeneratedRegex(@"\bex\.Message\b")]
    private static partial Regex ExMessage();

    [GeneratedRegex(@"^\s*catch\s*(\{\s*\}?)?\s*$")]
    private static partial Regex CatchGenericoSinVariable();

    [GeneratedRegex(@"CancellationToken\.None")]
    private static partial Regex TokenNone();

    [Fact]
    public void Presentacion_NoMuestraElTextoTecnicoDeLasExcepciones()
    {
        Assert.Empty(Buscar(ExMessage()));
    }

    [Fact]
    public void Presentacion_NoTieneCatchGenericosSilenciosos()
    {
        Assert.Empty(Buscar(CatchGenericoSinVariable()));
    }

    [Fact]
    public void Presentacion_NoUsaCancellationTokenNone()
    {
        Assert.Empty(Buscar(TokenNone()));
    }
}
