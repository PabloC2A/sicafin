using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SICAFIN.Contratos.Reportes;
using SICAFIN.Escritorio.Controles.Graficos;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Escritorio;

public sealed class GraficosNativosPruebas
{
    [Fact]
    public Task LosCuatroGraficosRenderizanSeriesVaciasUnipuntoYMontosGrandes()
        => SesionAvalonia.Ejecutar(() =>
        {
            var controles = new GraficoNativoBase[]
            {
                new GraficoBarras(), new GraficoDona(), new GraficoLinea(), new GraficoComparativo(),
            };
            foreach (var control in controles)
            {
                var ventana = new Window { Content = control, Width = 480, Height = 260 };
                try
                {
                    foreach (var serie in new[]
                    {
                        new SerieTableroDatos(),
                        CrearSerie(("Único", 0L, 0L, 0L)),
                        CrearSerie(("Grande", 90_000_000_000L, 45_000_000_000L, 10_000_000_000L)),
                    })
                    {
                        control.Serie = serie;
                        ventana.Show();
                        ventana.UpdateLayout();
                        Dispatcher.UIThread.RunJobs();
                        Assert.NotNull(control.GetVisualDescendants().OfType<VisualGraficoNativo>().Single());
                        var vacio = serie.Puntos.Count == 0 || serie.Puntos.All(p => p.Valor == 0 && p.ValorSecundario == 0 && p.ValorTerciario == 0);
                        Assert.Equal(vacio, control.FindControl<TextBlock>("EstadoVacio")?.IsVisible);
                        Assert.Equal(serie.Puntos.Count, control.FindControl<Canvas>("PuntosTooltips")?.Children.Count);
                    }
                }
                finally
                {
                    ventana.Close();
                }
            }
            return true;
        });

    [Fact]
    public Task VerDatosPresentaValoresExactosYSeCierraConEscape()
        => SesionAvalonia.Ejecutar(() =>
        {
            var serie = CrearSerie(("Enero", 900_000_000_00L, 1200L, 500L));
            serie.Titulo = "Flujo de caja";
            serie.Unidad = "USD";
            var dialogo = new DialogoDatosGrafico(serie);
            try
            {
                Assert.Single(dialogo.Filas);
                Assert.Equal("$ 900,000,000.00", dialogo.Filas[0].Valor);
                Assert.Equal("USD", dialogo.Filas[0].Unidad);
                dialogo.Show();
                dialogo.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape });
                Assert.False(dialogo.IsVisible);
                return true;
            }
            finally
            {
                dialogo.Close();
            }
        });

    [Fact]
    public Task DonaToleraMasDeSeisCategorias()
        => SesionAvalonia.Ejecutar(() =>
        {
            var dona = new GraficoDona { Serie = CrearSerie(Enumerable.Range(1, 8).Select(i => ($"Categoría {i}", (long)i, 0L, 0L)).ToArray()) };
            var ventana = new Window { Content = dona, Width = 400, Height = 220 };
            try
            {
                ventana.Show();
                ventana.UpdateLayout();
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(8, dona.Serie?.Puntos.Count);
                Assert.NotNull(dona.GetVisualDescendants().OfType<VisualGraficoNativo>().Single());
                if (dona.Serie is { } actual)
                {
                    var agrupados = VisualGraficoNativo.AgruparCategorias(actual.Puntos);
                    Assert.Equal(6, agrupados.Count);
                    Assert.Equal("Otros", agrupados[^1].Etiqueta);
                }
                return true;
            }
            finally
            {
                ventana.Close();
            }
        });

    private static SerieTableroDatos CrearSerie(params (string Etiqueta, long Valor, long Secundario, long Terciario)[] puntos)
    {
        var serie = new SerieTableroDatos { Titulo = "Prueba", Subtitulo = "Datos de prueba", Unidad = "USD" };
        foreach (var punto in puntos)
        {
            serie.Puntos.Add(new PuntoTableroDatos
            {
                Etiqueta = punto.Etiqueta,
                Valor = punto.Valor,
                ValorSecundario = punto.Secundario,
                ValorTerciario = punto.Terciario,
            });
        }
        return serie;
    }
}
