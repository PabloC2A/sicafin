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
                        Assert.NotNull(control.FindControl<Button>("VerDatos"));
                        var vacio = serie.Puntos.Count == 0 || serie.Puntos.All(p => p.Valor == 0 && p.ValorSecundario == 0 && p.ValorTerciario == 0);
                        Assert.Equal(vacio, control.FindControl<TextBlock>("EstadoVacio")?.IsVisible);
                        Assert.Equal(vacio ? 0 : serie.Puntos.Count, control.FindControl<Canvas>("PuntosTooltips")?.Children.Count);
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
    public Task ComparativoYLineaSoportanValoresNegativosYSinOverflow()
        => SesionAvalonia.Ejecutar(() =>
        {
            var serieNegativa = CrearSerie(("Ene", -500L, 0L, 0L), ("Feb", -100L, 0L, 0L));
            var linea = new GraficoLinea { Serie = serieNegativa };
            var ventanaLinea = new Window { Content = linea, Width = 480, Height = 260 };
            try
            {
                ventanaLinea.Show();
                ventanaLinea.UpdateLayout();
                Dispatcher.UIThread.RunJobs();
                Assert.False(linea.FindControl<TextBlock>("EstadoVacio")?.IsVisible);
                var (minL, maxL) = VisualGraficoNativo.ObtenerDominio(serieNegativa.Puntos, ModoGraficoNativo.Linea);
                Assert.True(minL < 0);
                Assert.Equal(0L, maxL);
            }
            finally
            {
                ventanaLinea.Close();
            }

            var serieMixta = CrearSerie(("Ene", 10_000L, 35_000L, -25_000L), ("Feb", 40_000L, 10_000L, 30_000L));
            var (minC, maxC) = VisualGraficoNativo.ObtenerDominio(serieMixta.Puntos, ModoGraficoNativo.Comparativo);
            Assert.True(minC < 0);
            Assert.True(maxC > 0);
            var area = new Avalonia.Rect(0, 0, 200, 100);
            var yCero = VisualGraficoNativo.PosicionY(area, 0L, minC, maxC);
            var yNeg = VisualGraficoNativo.PosicionY(area, -25_000L, minC, maxC);
            Assert.True(yNeg > yCero);

            Assert.Equal(long.MaxValue, VisualGraficoNativo.CalcularTopeRedondeado(long.MaxValue - 10));
            var extremos = CrearSerie(Enumerable.Range(1, 8).Select(i => ($"C{i}", long.MaxValue - i, 0L, 0L)).ToArray());
            var agrupados = VisualGraficoNativo.AgruparCategorias(extremos.Puntos);
            Assert.Equal(6, agrupados.Count);
            Assert.Equal(long.MaxValue, agrupados[^1].Valor);
            return true;
        });

    [Fact]
    public Task TooltipsDeBarrasYDonaUsanCategoriasAgrupadas()
        => SesionAvalonia.Ejecutar(() =>
        {
            var serie = CrearSerie(Enumerable.Range(1, 8).Select(i => ($"Categoría {i}", (long)(i * 100), 0L, 0L)).ToArray());
            foreach (var control in new GraficoNativoBase[] { new GraficoBarras(), new GraficoDona() })
            {
                control.Serie = serie;
                var ventana = new Window { Content = control, Width = 480, Height = 260 };
                try
                {
                    ventana.Show();
                    ventana.UpdateLayout();
                    Dispatcher.UIThread.RunJobs();
                    var tooltips = control.FindControl<Canvas>("PuntosTooltips");
                    Assert.NotNull(tooltips);
                    Assert.Equal(6, tooltips.Children.Count);
                    var ultimoTip = ToolTip.GetTip(tooltips.Children[^1]) as string;
                    Assert.NotNull(ultimoTip);
                    Assert.Contains("Otros", ultimoTip, StringComparison.Ordinal);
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
