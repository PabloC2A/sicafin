using System.Text.RegularExpressions;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Documentacion;

/// <summary>
/// Verifica la vigencia y completitud de <c>docs/adr/ADR-001_base-en-equipo-principal.md</c>
/// respecto a la medición de concurrencia y los umbrales de migración exigidos por
/// <c>SCRUM-26</c> (<c>CA-3</c>).
/// </summary>
[Trait("Categoria", "Documentacion")]
[Trait("Historia", "SCRUM-26")]
public sealed partial class AdrPruebas
{
    [Fact]
    [Trait("Criterio", "SCRUM-26/CA-3")]
    public void Adr001_ContieneLosTresUmbralesDeMigracion()
    {
        var ruta = RutasRepositorio.Ruta("docs", "adr", "ADR-001_base-en-equipo-principal.md");
        Assert.True(File.Exists(ruta), $"Falta el archivo {ruta}.");

        var contenido = File.ReadAllText(ruta);

        Assert.Contains("# ADR-001", contenido, StringComparison.Ordinal);
        Assert.Contains("## Criterio de migración", contenido, StringComparison.Ordinal);
        Assert.Contains("p95 > 500 ms", contenido, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("más de una estación de escritura fuera de la red local", contenido, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("más de 5 usuarios concurrentes", contenido, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-26/CA-3")]
    public void Adr001_ContieneSeccionDeMedicionScrum26ConTodosSusCampos()
    {
        var ruta = RutasRepositorio.Ruta("docs", "adr", "ADR-001_base-en-equipo-principal.md");
        var contenido = File.ReadAllText(ruta);

        var indiceSeccion = contenido.IndexOf("## Medición SCRUM-26", StringComparison.Ordinal);
        Assert.True(indiceSeccion >= 0, "ADR-001 debe incluir la sección '## Medición SCRUM-26'.");

        var siguienteSeccion = contenido.IndexOf("\n## ", indiceSeccion + 1, StringComparison.Ordinal);
        var bloqueMedicion = siguienteSeccion > indiceSeccion
            ? contenido[indiceSeccion..siguienteSeccion]
            : contenido[indiceSeccion..];

        string[] camposRequeridos = ["Fecha", "Equipo", "Escritores", "Duración", "p95"];
        foreach (var campo in camposRequeridos)
        {
            var patron = new Regex($@"^\s*-\s*\*\*{Regex.Escape(campo)}:\*\*\s*(.+)$", RegexOptions.Multiline | RegexOptions.CultureInvariant);
            var coincidencia = patron.Match(bloqueMedicion);
            Assert.True(coincidencia.Success, $"La sección '## Medición SCRUM-26' debe declarar el campo '**{campo}:**'.");

            var valor = coincidencia.Groups[1].Value.Trim();
            Assert.False(string.IsNullOrWhiteSpace(valor), $"El campo '{campo}' de la medición no puede estar vacío.");
            Assert.DoesNotContain("TBD", valor, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("TODO", valor, StringComparison.OrdinalIgnoreCase);
        }

        Assert.Matches(PatronP95Milisegundos(), bloqueMedicion);
    }

    [GeneratedRegex(@"\*\*p95:\*\*.*\d+(?:[.,]\d+)?\s*ms", RegexOptions.CultureInvariant)]
    private static partial Regex PatronP95Milisegundos();
}
