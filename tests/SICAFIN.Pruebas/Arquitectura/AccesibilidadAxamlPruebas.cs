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

        Assert.Empty(hallazgos);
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

        Assert.Empty(hallazgos);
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

        Assert.Empty(hallazgos);
    }

    [Fact]
    public void Pantallas_UsanMargenCompactoYEncabezadoCompartidoEnIncidentes()
    {
        foreach (var archivo in ArchivosAxamlPantallas())
        {
            var vista = XDocument.Load(archivo);
            Assert.DoesNotContain(vista.Descendants(), elemento => elemento.Name.LocalName == "StackPanel"
                && (string?)elemento.Attribute("Margin") == "24,24,24,32");
            if (Path.GetFileName(archivo) == "PantallaIncidentesSeguridad.axaml")
            {
                var encabezado = Assert.Single(vista.Descendants(), elemento => elemento.Name.LocalName == "EncabezadoPagina");
                Assert.Equal("Incidentes de seguridad", (string?)encabezado.Attribute("Titulo"));
                Assert.Equal("24,12,24,32", (string?)encabezado.Parent?.Attribute("Margin"));
            }
        }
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
