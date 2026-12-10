using System.Text.RegularExpressions;
using System.Xml.Linq;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Arquitectura;

/// <summary>
/// Verifica que todas las vistas de escritorio mantengan nombres accesibles en campos interactivos,
/// jerarquía de encabezados y lenguaje de negocio libre de tecnicismos visibles.
/// </summary>
[Trait("Categoria", "Arquitectura")]
public sealed partial class AccesibilidadAxamlPruebas
{
    private static readonly HashSet<string> ControlesEntrada = new(StringComparer.Ordinal)
    {
        "TextBox",
        "ComboBox",
        "NumericUpDown",
        "DatePicker",
        "CalendarDatePicker",
        "CampoFecha",
    };

    private static readonly HashSet<string> AtributosVisibles = new(StringComparer.Ordinal)
    {
        "Text",
        "Etiqueta",
        "PlaceholderText",
        "Marcador",
        "MarcadorPosicion",
        "MarcadorBusqueda",
        "Mensaje",
        "Header",
        "Ayuda",
        "Subtitulo",
        "Titulo",
        "Content",
    };

    [Fact]
    public void TodosLosCamposInteractivos_DeclaranNombreOEtiquetaAccesible()
    {
        var hallazgos = new List<string>();
        foreach (var archivo in ArchivosAxamlPantallas())
        {
            var doc = XDocument.Load(archivo);
            foreach (var elemento in doc.Descendants())
            {
                if (!ControlesEntrada.Contains(elemento.Name.LocalName))
                {
                    continue;
                }

                var tieneAccesible = elemento.Attributes().Any(a =>
                    a.Name.LocalName is "AutomationProperties.Name" or "AutomationProperties.LabeledBy");

                if (!tieneAccesible)
                {
                    hallazgos.Add($"{RutaRelativa(archivo)} -> <{elemento.Name.LocalName}> sin nombre accesible");
                }
            }
        }

        Assert.True(hallazgos.Count == 0, "Campos interactivos sin accesibilidad:\n" + string.Join("\n", hallazgos));
    }

    [Fact]
    public void TodosLosEncabezadosDeTarjeta_DeclaranNivelDeEncabezado()
    {
        var hallazgos = new List<string>();
        foreach (var archivo in ArchivosAxamlPantallas())
        {
            var doc = XDocument.Load(archivo);
            foreach (var elemento in doc.Descendants())
            {
                if (elemento.Name.LocalName != "TextBlock")
                {
                    continue;
                }

                var clases = (string?)elemento.Attribute("Classes") ?? string.Empty;
                if (!clases.Split(' ', StringSplitOptions.RemoveEmptyEntries).Contains("encabezado-tarjeta", StringComparer.Ordinal))
                {
                    continue;
                }

                var tieneNivel = elemento.Attributes().Any(a => a.Name.LocalName == "AutomationProperties.HeadingLevel");
                if (!tieneNivel)
                {
                    hallazgos.Add($"{RutaRelativa(archivo)} -> encabezado-tarjeta '{(string?)elemento.Attribute("Text")}' sin HeadingLevel");
                }
            }
        }

        Assert.True(hallazgos.Count == 0, "Encabezados de tarjeta sin HeadingLevel:\n" + string.Join("\n", hallazgos));
    }

    [Fact]
    public void TextosVisiblesEnPantallas_UsanLenguajeDeNegocioSinUuidUtcNiTuteo()
    {
        var hallazgos = new List<string>();
        foreach (var archivo in ArchivosAxamlPantallas())
        {
            var doc = XDocument.Load(archivo);
            foreach (var elemento in doc.Descendants())
            {
                foreach (var atributo in elemento.Attributes())
                {
                    if (!AtributosVisibles.Contains(atributo.Name.LocalName))
                    {
                        continue;
                    }

                    var valor = atributo.Value;
                    if (valor.StartsWith('{'))
                    {
                        continue;
                    }

                    if (TecnicismoVisible().IsMatch(valor))
                    {
                        hallazgos.Add($"{RutaRelativa(archivo)} -> {atributo.Name.LocalName}=\"{valor}\"");
                    }
                }
            }
        }

        Assert.True(hallazgos.Count == 0, "Textos visibles con tecnicismos o tuteo:\n" + string.Join("\n", hallazgos));
    }

    private static IEnumerable<string> ArchivosAxamlPantallas() =>
        Directory.EnumerateFiles(
            RutasRepositorio.Ruta("src", "SICAFIN.Escritorio", "Pantallas"),
            "*.axaml",
            SearchOption.AllDirectories)
        .Order(StringComparer.Ordinal);

    private static string RutaRelativa(string archivo) =>
        Path.GetRelativePath(RutasRepositorio.Raiz, archivo).Replace('\\', '/');

    [GeneratedRegex(@"\b(?:UUID|UTC)\b|\btu\s+caja\b", RegexOptions.IgnoreCase)]
    private static partial Regex TecnicismoVisible();
}
