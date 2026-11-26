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
    public void Adr001_ContieneLosTresUmbralesDeMigracionUnaSolaVezYAntesDelPie()
    {
        var ruta = RutasRepositorio.Ruta("docs", "adr", "ADR-001_base-en-equipo-principal.md");
        Assert.True(File.Exists(ruta), $"Falta el archivo {ruta}.");

        var contenido = File.ReadAllText(ruta);

        Assert.Contains("# ADR-001", contenido, StringComparison.Ordinal);

        var indiceMedicion = contenido.IndexOf("## Medición SCRUM-26", StringComparison.Ordinal);
        var indiceCriterio = contenido.IndexOf("## Criterio de migración", StringComparison.Ordinal);
        var indicePie = contenido.IndexOf("Copia de trabajo de", StringComparison.Ordinal);

        Assert.True(indiceMedicion >= 0, "ADR-001 debe incluir la sección '## Medición SCRUM-26'.");
        Assert.True(indiceCriterio >= 0, "ADR-001 debe incluir la sección '## Criterio de migración'.");
        Assert.True(indicePie >= 0, "ADR-001 debe conservar el pie 'Copia de trabajo de ...'.");
        Assert.True(indiceMedicion < indicePie, "'## Medición SCRUM-26' debe ubicarse antes del pie del documento.");
        Assert.True(indiceCriterio < indicePie, "'## Criterio de migración' debe ubicarse antes del pie del documento.");

        var bloqueCriterio = ExtraerSeccion(contenido, indiceCriterio);

        // Los tres umbrales existen dentro de «## Criterio de migración» y no se duplican en el resto del ADR (SEGS §26).
        Assert.Equal(1, PatronUmbralP95().Count(contenido));
        Assert.Equal(1, PatronUmbralFueraLan().Count(contenido));
        Assert.Equal(1, PatronUmbralUsuarios().Count(contenido));

        Assert.Equal(1, PatronUmbralP95().Count(bloqueCriterio));
        Assert.Equal(1, PatronUmbralFueraLan().Count(bloqueCriterio));
        Assert.Equal(1, PatronUmbralUsuarios().Count(bloqueCriterio));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-26/CA-3")]
    public void Adr001_ContieneSeccionDeMedicionScrum26ConTodosSusCampos()
    {
        var ruta = RutasRepositorio.Ruta("docs", "adr", "ADR-001_base-en-equipo-principal.md");
        var contenido = File.ReadAllText(ruta);

        var indiceSeccion = contenido.IndexOf("## Medición SCRUM-26", StringComparison.Ordinal);
        Assert.True(indiceSeccion >= 0, "ADR-001 debe incluir la sección '## Medición SCRUM-26'.");

        var bloqueMedicion = ExtraerSeccion(contenido, indiceSeccion);
        Assert.DoesNotContain("corrida corta", bloqueMedicion, StringComparison.OrdinalIgnoreCase);

        string[] camposRequeridos = ["Fecha", "Equipo", "Escritores", "Duración", "p95"];
        var valores = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var campo in camposRequeridos)
        {
            var patron = new Regex($@"^\s*-\s*\*\*{Regex.Escape(campo)}:\*\*\s*(.+)$", RegexOptions.Multiline | RegexOptions.CultureInvariant);
            var coincidencia = patron.Match(bloqueMedicion);
            Assert.True(coincidencia.Success, $"La sección '## Medición SCRUM-26' debe declarar el campo '**{campo}:**'.");

            var valor = coincidencia.Groups[1].Value.Trim();
            Assert.False(string.IsNullOrWhiteSpace(valor), $"El campo '{campo}' de la medición no puede estar vacío.");
            Assert.DoesNotContain("TBD", valor, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("TODO", valor, StringComparison.OrdinalIgnoreCase);
            valores[campo] = valor;
        }

        var p95EsPendiente = valores["p95"].Contains("pendiente de la corrida de 30 min del operador", StringComparison.OrdinalIgnoreCase);
        var p95EsMedicion = PatronP95Milisegundos().IsMatch(valores["p95"]);
        Assert.True(
            p95EsPendiente ^ p95EsMedicion,
            "El campo 'p95' debe registrar la medición oficial en milisegundos o indicar explícitamente que está pendiente de la corrida de 30 min del operador.");

        if (p95EsPendiente)
        {
            Assert.Contains("pendiente de la corrida de 30 min del operador", valores["Duración"], StringComparison.OrdinalIgnoreCase);
        }
        else
        {
            Assert.Matches(PatronDuracionOficial(), valores["Duración"]);
        }
    }

    private static string ExtraerSeccion(string contenido, int indiceInicio)
    {
        var fin = contenido.Length;
        var siguienteEncabezado = contenido.IndexOf("\n## ", indiceInicio + 1, StringComparison.Ordinal);
        if (siguienteEncabezado > indiceInicio && siguienteEncabezado < fin)
        {
            fin = siguienteEncabezado;
        }

        var separadorPie = contenido.IndexOf("\n---", indiceInicio + 1, StringComparison.Ordinal);
        if (separadorPie > indiceInicio && separadorPie < fin)
        {
            fin = separadorPie;
        }

        return contenido[indiceInicio..fin];
    }

    [GeneratedRegex(@"p95\s*>\s*500\s*ms", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PatronUmbralP95();

    [GeneratedRegex(@"fuera\s+de\s+la\s+red\s+local", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PatronUmbralFueraLan();

    [GeneratedRegex(@"m[aá]s\s+de\s+(?:5|cinco)\s+usuarios\s+concurrentes", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PatronUmbralUsuarios();

    [GeneratedRegex(@"\d+(?:[.,]\d+)?\s*ms", RegexOptions.CultureInvariant)]
    private static partial Regex PatronP95Milisegundos();

    [GeneratedRegex(@"\b30\s*min", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PatronDuracionOficial();
}
