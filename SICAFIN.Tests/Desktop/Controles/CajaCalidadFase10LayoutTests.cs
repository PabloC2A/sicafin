using Avalonia.Controls;
using Avalonia.Styling;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MediatR;
using NSubstitute;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Desktop.Controls;
using SICAFIN.Desktop.Controls.Caja;
using SICAFIN.Desktop.Controls.Forms;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Views.Ventanilla;
using SICAFIN.Desktop.ViewModels.Ventanilla;
using SICAFIN.Domain.Common;
using SICAFIN.Tests.Desktop.ViewModels;

namespace SICAFIN.Tests.Desktop.Controles;

public sealed class CajaCalidadFase10LayoutTests
{
    [Fact]
    public Task Movimientos_FocoDeTecladoMuestraDescripcionCompleta()
        => HeadlessAvalonia.EjecutarAsync(() =>
        {
            const string descripcion = "Reposición de efectivo para operaciones en ventanilla con detalle suficiente para ocupar varias líneas";
            var tabla = new MovimientosCajaTable
            {
                Movimientos = [new MovimientoCajaDto("Entrada", 10m, 10m, new(2026, 11, 15), descripcion, "cajero")]
            };
            var ventana = new Window { Width = 650, Height = 400, Content = tabla };
            try
            {
                ventana.Show(); Dispatcher.UIThread.RunJobs(); ventana.UpdateLayout();
                var lista = Assert.Single(tabla.GetVisualDescendants().OfType<ListBox>());
                var fila = Assert.Single(lista.GetVisualDescendants().OfType<ListBoxItem>());
                Assert.True(fila.Focus(NavigationMethod.Tab));
                Dispatcher.UIThread.RunJobs(); ventana.UpdateLayout();
                Assert.Same(fila, ventana.FocusManager!.GetFocusedElement());
                var texto = Assert.Single(lista.GetVisualDescendants().OfType<TextBlock>(), t => t.Classes.Contains("descripcion-movimiento"));
                Assert.Equal(descripcion, texto.Text);
                Assert.Equal(TextWrapping.Wrap, texto.TextWrapping);
                Assert.Equal(TextTrimming.None, texto.TextTrimming);
            }
            finally { ventana.Close(); }
            return Task.CompletedTask;
        });

    [Fact]
    public Task Ventanilla_MuestraElErrorDeMontoEnElEditorYLimpiaAlCorregir()
        => HeadlessAvalonia.EjecutarAsync(async () =>
        {
            var mediador = Substitute.For<IMediator>();
            mediador.Send(Arg.Any<ObtenerTurnoDelOperador>(), Arg.Any<CancellationToken>())
                .Returns(Resultado<TurnoCajaDto?>.Exitoso(CajaCalidadFase10Datos.Turno()));
            using var navegacion = new NavigationStore();
            var tablero = new VentanillaViewModel(mediador, CajaCalidadFase10Datos.Sesion(), navegacion);
            await tablero.CargaActual;

            var vista = new VentanillaView { DataContext = tablero };
            var ventana = new Window { Content = vista };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                var monto = vista.FindControl<AmountInput>("montoInput")!;
                var editor = monto.FindControl<NumericUpDown>("NumeroInterno")!;

                await tablero.RegistrarMovimientoCommand.ExecuteAsync(null);
                Dispatcher.UIThread.RunJobs();
                Assert.True(DataValidationErrors.GetHasErrors(editor));

                monto.SetCurrentValue(AmountInput.AmountProperty, 10m);
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(10m, tablero.MontoMovimiento);
                Assert.False(DataValidationErrors.GetHasErrors(editor));
            }
            finally { ventana.Close(); }
        });

    [Theory]
    [InlineData(720, false)]
    [InlineData(1280, false)]
    [InlineData(720, true)]
    [InlineData(1280, true)]
    public Task TableroEHistorial_ReutilizanTablaConImportesYColumnasAlineadas(int ancho, bool oscuro)
        => HeadlessAvalonia.EjecutarAsync(async () =>
    {
        var m = Substitute.For<IMediator>(); CajaCalidadFase10Datos.Catalogos(m); using var nav = new NavigationStore();
        var movimientos = Enumerable.Range(1, 12).Select(i => new MovimientoCajaDto(i % 2 == 0 ? "Entrada" : "Salida", 10m, i % 2 == 0 ? 10m : -10m, new(2026, 11, 15, 8, i, 0), "Reposición de efectivo para operaciones en ventanilla", "valeria.rios")).ToArray();
        var turno = CajaCalidadFase10Datos.Turno() with { Movimientos = movimientos };
        m.Send(Arg.Any<ObtenerTurnoDelOperador>(), Arg.Any<CancellationToken>()).Returns(Resultado<TurnoCajaDto?>.Exitoso(turno));
        m.Send(Arg.Any<ListarTurnos>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<TurnoCajaDto>>.Exitoso([turno]));
        var tablero = new VentanillaViewModel(m, CajaCalidadFase10Datos.Sesion(), nav); await tablero.CargaActual;
        Assert.Equal(8, tablero.PaginadorMovimientos.Elementos.Count);
        Verificar(new VentanillaView { DataContext = tablero });
        var historial = new CajaHistorialViewModel(m, CajaCalidadFase10Datos.Sesion(), nav); await historial.CargaActual; historial.TurnoSeleccionado = turno;
        Verificar(new CajaHistorialView { DataContext = historial });

        void Verificar(Control view)
        {
            var ventana = new Window { Width = ancho, Height = 1100, RequestedThemeVariant = oscuro ? ThemeVariant.Dark : ThemeVariant.Light, Content = new ScrollViewer { Content = view } };
            try
            {
                ventana.Show(); Dispatcher.UIThread.RunJobs(); ventana.UpdateLayout();
                var tabla = Assert.Single(view.GetVisualDescendants().OfType<MovimientosCajaTable>());
                var estandar = Assert.Single(tabla.GetVisualDescendants().OfType<StandardTable>());
                var encabezado = Assert.IsType<Grid>(estandar.Header);
                var lista = Assert.IsType<ListBox>(estandar.Rows);
                var fila = lista.GetVisualDescendants().OfType<Grid>().First(g => g.ColumnDefinitions.Count == 5);
                for (var i = 0; i < 5; i++) Assert.InRange(Math.Abs(encabezado.ColumnDefinitions[i].ActualWidth - fila.ColumnDefinitions[i].ActualWidth), 0, 1);
                Assert.Contains(fila.GetVisualDescendants().OfType<TextBlock>(), t => Grid.GetColumn(t) == 3 && t.Text!.Contains("10", StringComparison.Ordinal));
                Assert.InRange(view.Bounds.Width, 1, ventana.ClientSize.Width + 1);
            }
            finally { ventana.Close(); }
        }
    });
}
