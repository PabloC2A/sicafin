using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MediatR;
using NSubstitute;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Common;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Desktop.Controls.Cards;
using SICAFIN.Desktop.Controls.Charts;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.ViewModels.Inicio;
using SICAFIN.Desktop.Views.Inicio;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Desktop.Controles;

public sealed class InicioDisenoTests
{
    private static readonly string[] FondosComplementarios = ["AhorrosContenido", "RecuperacionVacia", "ProyeccionContenido"];
    private static readonly string[] CeldasMora = ["MoraMonto", "MoraPorcentaje"];

    [Fact]
    public void FlujoComparativo_DibujaImportesGrandesYPermiteSerieVacia() => HeadlessAvalonia.Ejecutar(() =>
    {
        var grafico = new FlujoComparativo
        {
            Puntos = [new PuntoFlujoComparativo("01/10", 9876543210.25m, 1500000000.10m),
                      new PuntoFlujoComparativo("02/10", 0m, 100.50m)]
        };
        var ventana = new Window { Width = 420, Height = 280, Content = grafico };
        try
        {
            ventana.Show(); Dispatcher.UIThread.RunJobs(); ventana.UpdateLayout();
            var canvas = Assert.IsType<Canvas>(grafico.Content);
            Assert.Contains(canvas.Children.OfType<TextBlock>(), t => t.Text == "$9,876,543,210");
            Assert.Equal(3, canvas.Children.OfType<Avalonia.Controls.Shapes.Rectangle>().Count());
            Assert.Contains(canvas.Children.OfType<Avalonia.Controls.Shapes.Ellipse>(),
                p => ToolTip.GetTip(p)?.ToString()?.Contains("8,376,543,210.15") == true);
            grafico.Puntos = [];
            Assert.Contains(canvas.Children.OfType<TextBlock>(), t => t.Text == "Sin movimientos en el período");
            grafico.Puntos = [new PuntoFlujoComparativo("03/10", 0.25m, 0.10m)];
            Assert.Contains(canvas.Children.OfType<TextBlock>(), t => t.Text == "$0.25");
            Assert.Contains(canvas.Children.OfType<TextBlock>(), t => t.Text == "$0.00");
        }
        finally { ventana.Close(); }
    });

    [Fact]
    public async Task Dashboard_ReorganizaTarjetasYPanelesAlReducirYAmpliar()
    {
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<ObtenerTurnoDelOperador>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<TurnoCajaDto?>.Exitoso(null));
        mediador.Send(Arg.Any<ListarCarteraVencida>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<FilaCarteraDto>>.Exitoso([]));
        mediador.Send(Arg.Any<ListarClientes>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<ListaPaginada<ClienteDto>>.Exitoso(new([], 0, 1, 100, 1)));
        mediador.Send(Arg.Any<ListarMovimientosCaja>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<MovimientoCajaDto>>.Exitoso([]));
        using var nav = new NavigationStore();
        var vm = new InicioViewModel(mediador, nav, FechaFija.Defecto);
        await vm.CargaActual;
        Assert.Null(vm.ErrorConsulta);
        vm.BarrasMora = [new DatoGrafico("1–7 días", 1100.24, "$1,100.24", "#5DC1B9")
            { Cantidad = 1, Porcentaje = 46, TextoPorcentaje = "46.0 %" },
            new DatoGrafico("8–30 días", 1291.95, "$1,291.95", "#1B4965")
            { Cantidad = 3, Porcentaje = 54, TextoPorcentaje = "54.0 %" }];

        HeadlessAvalonia.Ejecutar(() =>
        {
            var vista = new InicioView { DataContext = vm };
            var scroll = new ScrollViewer { Content = vista, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            var ventana = new Window { Width = 1500, Height = 900, Content = scroll };
            try
            {
                ventana.Show(); Dispatcher.UIThread.RunJobs(); ventana.UpdateLayout();
                var tarjetas = vista.FindControl<UniformGrid>("KpiGrid")!;
                var graficos = vista.FindControl<Grid>("PrincipalGrid")!;
                var socios = vista.FindControl<Control>("SociosPanel")!;
                Assert.Equal(6, tarjetas.Columns);
                Assert.Equal(2, graficos.ColumnDefinitions.Count);
                Assert.Equal(1, Grid.GetColumn(socios));
                Assert.Null(vista.FindControl<Control>("InsightsPanel"));
                Assert.DoesNotContain(vista.GetVisualDescendants().OfType<TextBlock>(),
                    t => t.Text is "Resumen y recomendaciones" or "Recomendación");
                Assert.True(scroll.Extent.Height > scroll.Viewport.Height);
                var kpis = tarjetas.GetVisualDescendants().OfType<KpiCard>().ToArray();
                Assert.Equal(6, kpis.Length);
                var posiciones = kpis.Select(k => k.GetVisualDescendants().OfType<TextBlock>()
                    .Single(t => t.Classes.Contains("kpi-value")).TranslatePoint(default, vista)!.Value.Y).ToArray();
                Assert.InRange(posiciones.Max() - posiciones.Min(), 0, 1);
                Assert.InRange(kpis.Max(k => k.Bounds.Width) - kpis.Min(k => k.Bounds.Width), 0, 1);
                Assert.NotNull(vista.GetVisualDescendants().OfType<FlujoComparativo>().Single());
                var fondos = FondosComplementarios
                    .Select(n => vista.FindControl<Border>(n)!).ToArray();
                var fondosArriba = fondos.Select(f => f.TranslatePoint(default, vista)!.Value.Y).ToArray();
                var fondosAbajo = fondos.Select(f => f.TranslatePoint(new Point(0, f.Bounds.Height), vista)!.Value.Y).ToArray();
                Assert.InRange(fondosArriba.Max() - fondosArriba.Min(), 0, 1);
                Assert.InRange(fondosAbajo.Max() - fondosAbajo.Min(), 0, 1);
                var encabezadoMonto = vista.FindControl<TextBlock>("MoraHeaderMonto")!;
                var encabezadoPorcentaje = vista.FindControl<TextBlock>("MoraHeaderPorcentaje")!;
                foreach (var nombre in CeldasMora)
                {
                    var encabezado = nombre == "MoraMonto" ? encabezadoMonto : encabezadoPorcentaje;
                    var bordeEncabezado = encabezado.TranslatePoint(new Point(encabezado.Bounds.Width, 0), vista)!.Value.X;
                    var celdas = vista.GetVisualDescendants().OfType<TextBlock>().Where(t => t.Name == nombre).ToArray();
                    Assert.Equal(2, celdas.Length);
                    Assert.All(celdas, celda => Assert.InRange(Math.Abs(celda.TranslatePoint(new Point(celda.Bounds.Width, 0), vista)!.Value.X - bordeEncabezado), 0, 1));
                }
                var barras = vista.GetVisualDescendants().OfType<ProgressBar>().Where(p => p.Name == "MoraBarra").ToArray();
                Assert.Equal(2, barras.Length);
                foreach (var barra in barras)
                {
                    var monto = vista.GetVisualDescendants().OfType<TextBlock>()
                        .Single(t => t.Name == "MoraMonto" && ReferenceEquals(t.DataContext, barra.DataContext));
                    var finMonto = monto.TranslatePoint(new Point(monto.Bounds.Width, 0), vista)!.Value.X;
                    var inicioBarra = barra.TranslatePoint(default, vista)!.Value.X;
                    Assert.True(inicioBarra >= finMonto + 7, "La barra de porcentaje no debe invadir la columna del monto.");
                }
                var carteraVacia = vista.FindControl<Border>("ComposicionCarteraVacia")!;
                var donaCartera = vista.FindControl<DonutChart>("ComposicionCarteraDonut")!;
                var ahorrosVacios = vista.FindControl<Border>("MayoresAhorrosVacio")!;
                Assert.True(carteraVacia.IsVisible);
                Assert.True(ahorrosVacios.IsVisible);
                vm.Complementarios.ComposicionCartera.Add(new DatoGrafico("Vigente", 4, "4", "#2E8B57"));
                vm.Complementarios.MayoresAhorros.Add(new SocioMayorAhorroInicio(1, "Socio de prueba", "$100.00"));
                Dispatcher.UIThread.RunJobs(); ventana.UpdateLayout();
                Assert.False(carteraVacia.IsVisible);
                Assert.False(ahorrosVacios.IsVisible);
                Assert.True(donaCartera.IsVisible);
                Assert.NotEmpty(donaCartera.FindControl<Panel>("Anillo")!.Children);
                vm.Complementarios.ComposicionCartera.Clear();
                vm.Complementarios.MayoresAhorros.Clear();
                Dispatcher.UIThread.RunJobs(); ventana.UpdateLayout();
                Assert.True(carteraVacia.IsVisible);
                Assert.True(ahorrosVacios.IsVisible);

                ventana.Width = 700; Dispatcher.UIThread.RunJobs(); ventana.UpdateLayout();
                Assert.Equal(2, tarjetas.Columns);
                Assert.Single(graficos.ColumnDefinitions);
                Assert.Equal(1, Grid.GetRow(socios));
                Assert.Equal(ScrollBarVisibility.Disabled, scroll.HorizontalScrollBarVisibility);

                ventana.Width = 1500; Dispatcher.UIThread.RunJobs(); ventana.UpdateLayout();
                Assert.Equal(6, tarjetas.Columns);
                Assert.Equal(2, graficos.ColumnDefinitions.Count);
                Assert.Equal(1, Grid.GetColumn(socios));
            }
            finally { ventana.Close(); }
        });
    }
}
