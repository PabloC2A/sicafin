using System.Net.Http;
using System.Reflection;
using SICAFIN.Contratos.Cobranza;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Pruebas.Credito;

[Trait("Categoria", "Escritorio")]
public sealed class CobranzaUxPruebas
{
    [Fact]
    public void CambiarCreditoLuegoDeSimular_InvalidaElContextoAnterior()
    {
        using var canal = new CanalServicio(new HttpClientHandler());
        using var viewModel = new PantallaCobranzaYPrecancelacionViewModel(canal);
        var respuesta = new SimulacionPrecancelacionContrato();
        var tipoSimulacion = typeof(PantallaCobranzaYPrecancelacionViewModel)
            .GetNestedType("SimulacionVigente", BindingFlags.NonPublic)!;
        var simulacion = Activator.CreateInstance(
            tipoSimulacion,
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
            binder: null,
            args: [respuesta, Guid.CreateVersion7().ToString("D"), "OP-ANTERIOR", true, 0L, "REDUCE_PLAZO"],
            culture: null);
        Assert.NotNull(simulacion);

        typeof(PantallaCobranzaYPrecancelacionViewModel)
            .GetField("_simulacionVigente", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(viewModel, simulacion);
        typeof(PantallaCobranzaYPrecancelacionViewModel)
            .GetProperty(nameof(viewModel.TieneSimulacionVigente))!
            .SetValue(viewModel, true);
        typeof(PantallaCobranzaYPrecancelacionViewModel)
            .GetProperty(nameof(viewModel.ResumenSimulacion))!
            .SetValue(viewModel, "Simulación de la operación anterior");

        viewModel.CreditoPrecancelacion = Guid.CreateVersion7().ToString("D");

        Assert.False(viewModel.TieneSimulacionVigente);
        Assert.Empty(viewModel.ResumenSimulacion);
        Assert.Null(typeof(PantallaCobranzaYPrecancelacionViewModel)
            .GetField("_simulacionVigente", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(viewModel));
    }

    [Fact]
    public void EditarNumeroOperacion_LimpiaElIdentificadorAnterior()
    {
        using var canal = new CanalServicio(new HttpClientHandler());
        using var viewModel = new PantallaCobranzaYPrecancelacionViewModel(canal);
        viewModel.CreditoPrecancelacion = Guid.CreateVersion7().ToString("D");

        viewModel.NumeroOperacionPrecancelacion = "OP-NUEVA";

        Assert.Empty(viewModel.CreditoPrecancelacion);
    }

    [Fact]
    public void CarteraEnMora_ExponeEtiquetasHumanasYColumnasSinHuecos()
    {
        var fila = new FilaCreditoMoraTabla(
            Guid.CreateVersion7().ToString("D"), "OP-204", Guid.CreateVersion7().ToString("D"),
            "SOC-10", "Ana Pérez", "$1,000.00", "$250.00", 45, 2,
            "VENCIDO", "EXTRAJUDICIAL", "No", "2026-11-01");
        Assert.Equal("Vencido", fila.EstadoCarteraVisible);
        Assert.Equal("Extrajudicial", fila.EtapaSugeridaVisible);

        var ruta = Path.Combine(BuscarRaizRepositorio(),
            "src", "SICAFIN.Escritorio", "Pantallas", "Cobranza", "PantallaCobranzaYPrecancelacion.axaml");
        var xaml = File.ReadAllText(ruta);
        Assert.DoesNotContain("<ProgressBar", xaml, StringComparison.Ordinal);
        Assert.Contains("FAProgressRing", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("FAInfoBar", xaml, StringComparison.Ordinal);
        Assert.Contains("GrillaCamposAdaptativa ColumnasMaximas=\"3\"", xaml, StringComparison.Ordinal);
        Assert.Equal(2, Contar(xaml, "ColumnDefinitions=\"150,*,105,105,55,65,95,105\""));
        Assert.DoesNotContain("Text=\"{Binding EstadoCartera}\"", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("Text=\"{Binding EtapaSugerida}\"", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("BarraFiltros", xaml, StringComparison.Ordinal);
        Assert.Contains("Consultar crédito seleccionado en la sesión", xaml, StringComparison.Ordinal);
    }

    private static int Contar(string texto, string buscado) =>
        (texto.Length - texto.Replace(buscado, string.Empty, StringComparison.Ordinal).Length) / buscado.Length;

    private static string BuscarRaizRepositorio()
    {
        for (var directorio = new DirectoryInfo(AppContext.BaseDirectory);
             directorio is not null;
             directorio = directorio.Parent)
        {
            if (File.Exists(Path.Combine(directorio.FullName, "SICAFIN.slnx")))
            {
                return directorio.FullName;
            }
        }

        throw new DirectoryNotFoundException("No se encontró la raíz del repositorio SICAFIN.");
    }
}
