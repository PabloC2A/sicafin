using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace SICAFIN.Pruebas.Arquitectura;

/// <summary>
/// Pruebas estructurales que custodian invariantes arquitectónicas, de precisión financiera
/// y de higiene del código en todas las capas de <c>src/</c>.
/// </summary>
public sealed partial class Ola4InvariantesArquitecturaYCalidadPruebas
{
    private static readonly string RaizRepo = LocalizarRaizRepositorio();

    [Fact]
    public void CodigoFuente_NoContieneReferenciasDeBacklogScrum()
    {
        var carpetaSrc = Path.Combine(RaizRepo, "src");
        var infracciones = new List<string>();

        foreach (var archivo in EnumerarArchivosFuente(carpetaSrc, "*.cs", "*.csproj", "*.axaml", "*.proto"))
        {
            var contenido = File.ReadAllText(archivo);
            if (RegexScrum().IsMatch(contenido))
            {
                infracciones.Add(Path.GetRelativePath(RaizRepo, archivo));
            }
        }

        Assert.Empty(infracciones);
    }

    [Fact]
    public void DominioYAplicacion_NoUsanRelojDeSistemaDirecto()
    {
        var carpetas = new[]
        {
            Path.Combine(RaizRepo, "src", "SICAFIN.Dominio"),
            Path.Combine(RaizRepo, "src", "SICAFIN.Aplicacion"),
        };

        var infracciones = new List<string>();
        foreach (var carpeta in carpetas)
        {
            foreach (var archivo in EnumerarArchivosFuente(carpeta, "*.cs"))
            {
                var contenido = File.ReadAllText(archivo);
                if (RegexRelojSistema().IsMatch(contenido))
                {
                    infracciones.Add(Path.GetRelativePath(RaizRepo, archivo));
                }
            }
        }

        Assert.Empty(infracciones);
    }

    [Fact]
    public void Dominio_NoUsaPuntoFlotanteEnLogicaFinanciera()
    {
        var carpetaDominio = Path.Combine(RaizRepo, "src", "SICAFIN.Dominio");
        var infracciones = new List<string>();

        foreach (var archivo in EnumerarArchivosFuente(carpetaDominio, "*.cs"))
        {
            var lineas = File.ReadAllLines(archivo);
            for (var i = 0; i < lineas.Length; i++)
            {
                var linea = lineas[i].Trim();
                if (linea.StartsWith("//", StringComparison.Ordinal) || linea.StartsWith('*'))
                {
                    continue;
                }

                if (RegexPuntoFlotante().IsMatch(linea))
                {
                    infracciones.Add($"{Path.GetRelativePath(RaizRepo, archivo)}:{i + 1}");
                }
            }
        }

        Assert.Empty(infracciones);
    }

    [Fact]
    public void Aplicacion_TodaHuellaDeIdempotenciaDelegaAHuellaCanonicaComando()
    {
        var carpetaAplicacion = Path.Combine(RaizRepo, "src", "SICAFIN.Aplicacion");
        var infracciones = new List<string>();

        foreach (var archivo in EnumerarArchivosFuente(carpetaAplicacion, "*.cs"))
        {
            var contenido = File.ReadAllText(archivo);
            var matches = RegexMetodoHuella().Matches(contenido);
            foreach (Match match in matches)
            {
                var inicio = match.Index;
                var ventana = contenido.Substring(inicio, Math.Min(600, contenido.Length - inicio));
                if (!ventana.Contains("HuellaCanonicaComando.Calcular(", StringComparison.Ordinal))
                {
                    infracciones.Add($"{Path.GetRelativePath(RaizRepo, archivo)} -> {match.Value.Trim()}");
                }
            }
        }

        Assert.Empty(infracciones);
    }

    [Fact]
    public void CleanArchitecture_FronterasDeProyectosSonEstrictas()
    {
        var refsDominio = LeerReferenciasProyecto(Path.Combine(RaizRepo, "src", "SICAFIN.Dominio", "SICAFIN.Dominio.csproj"));
        Assert.Empty(refsDominio);

        var refsAplicacion = LeerReferenciasProyecto(Path.Combine(RaizRepo, "src", "SICAFIN.Aplicacion", "SICAFIN.Aplicacion.csproj"));
        Assert.Single(refsAplicacion);
        Assert.Equal("SICAFIN.Dominio.csproj", refsAplicacion[0]);

        var refsContratos = LeerReferenciasProyecto(Path.Combine(RaizRepo, "src", "SICAFIN.Contratos", "SICAFIN.Contratos.csproj"));
        Assert.Empty(refsContratos);
    }

    private static string[] LeerReferenciasProyecto(string rutaCsproj)
    {
        var doc = XDocument.Load(rutaCsproj);
        return doc.Descendants("ProjectReference")
            .Select(e => Path.GetFileName(e.Attribute("Include")?.Value ?? string.Empty))
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .OrderBy(s => s, StringComparer.Ordinal)
            .ToArray();
    }

    private static IEnumerable<string> EnumerarArchivosFuente(string carpetaRaiz, params string[] patrones)
    {
        foreach (var patron in patrones)
        {
            foreach (var archivo in Directory.EnumerateFiles(carpetaRaiz, patron, SearchOption.AllDirectories))
            {
                if (archivo.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase)
                    || archivo.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                yield return archivo;
            }
        }
    }

    private static string LocalizarRaizRepositorio()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "SICAFIN.slnx")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("No se pudo localizar SICAFIN.slnx desde el directorio de pruebas.");
    }

    [GeneratedRegex(@"\bSCRUM-\d+\b", RegexOptions.CultureInvariant)]
    private static partial Regex RegexScrum();

    [GeneratedRegex(@"\bDateTime(?:Offset)?\.(?:Now|UtcNow|Today)\b", RegexOptions.CultureInvariant)]
    private static partial Regex RegexRelojSistema();

    [GeneratedRegex(@"\b(?:float|double)\b", RegexOptions.CultureInvariant)]
    private static partial Regex RegexPuntoFlotante();

    [GeneratedRegex(@"private\s+static\s+string\s+CalcularHuellaSolicitud\w*\s*\(", RegexOptions.CultureInvariant)]
    private static partial Regex RegexMetodoHuella();
}
