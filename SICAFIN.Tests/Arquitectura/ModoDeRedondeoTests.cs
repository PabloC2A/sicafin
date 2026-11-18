using System.Text.RegularExpressions;

namespace SICAFIN.Tests.Arquitectura;

/// <summary>
/// El redondeo del sistema es uno solo (<c>Redondeo</c>, bancario): ningún proyecto de negocio elige su propio
/// <c>MidpointRounding</c> ni redondea a decimales por su cuenta. Lee el código fuente del checkout.
/// </summary>
public sealed class ModoDeRedondeoTests
{
    private static readonly string[] ProyectosDeNegocio = ["SICAFIN.Domain", "SICAFIN.Application", "SICAFIN.Infrastructure", "SICAFIN.Desktop"];

    [Fact]
    public void ElCodigoDeNegocio_NoEligeUnModoDeRedondeoPropio()
    {
        var raiz = RepoRoot.Encontrar();
        var patron = new Regex(@"\bMidpointRounding\b|\bMath\.Round\([^;]*,\s*\d+\s*,", RegexOptions.CultureInvariant);

        var infractores = ProyectosDeNegocio
            .SelectMany(p => Directory.GetFiles(Path.Combine(raiz, p), "*.cs", SearchOption.AllDirectories))
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                        && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                        && !f.Contains($"{Path.DirectorySeparatorChar}Migrations{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                        && Path.GetFileName(f) != "Redondeo.cs")
            .SelectMany(f => File.ReadAllLines(f).Select((linea, i) => (Archivo: Path.GetFileName(f), Numero: i + 1, Linea: linea)))
            .Where(x => patron.IsMatch(x.Linea))
            .Select(x => $"{x.Archivo}:{x.Numero}: {x.Linea.Trim()}")
            .ToList();

        Assert.Empty(infractores);
    }
}
