using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SICAFIN.Desktop.Controls.Charts;
using SICAFIN.Desktop.Controls.Forms;

namespace SICAFIN.Tests.Desktop.Controles;

public sealed class InicioYMontosTests
{
    private static readonly string[] Errores = ["Monto inválido"];
    [Theory]
    [InlineData(360)]
    [InlineData(780)]
    [InlineData(1400)]
    public void Flujo_NoSuperponeFechasNiOcultaReferenciaCero(double ancho) => HeadlessAvalonia.Ejecutar(() =>
    {
        var canvas = new Canvas();
        var puntos = Enumerable.Range(0, 90).Select(i => new DatoGrafico(
            new DateOnly(2026, 7, 24).AddDays(i).ToString("dd/MM", System.Globalization.CultureInfo.InvariantCulture), i == 5 ? -1000 : 3835, "$10.00", "#1B4965")).ToArray();
        GeometriaLinea.Dibujar(canvas, puntos, -1000, 3835, ancho, 220, "$", esFlujoFinanciero: true);
        var fechas = canvas.Children.OfType<TextBlock>().Where(t => t.Text!.Contains('/')).ToArray();
        Assert.True(fechas.Length >= 2);
        Assert.Equal("21/10", fechas.Last().Text);
        for (var i = 1; i < fechas.Length; i++)
            Assert.True(Canvas.GetLeft(fechas[i]) >= Canvas.GetLeft(fechas[i - 1]) + fechas[i - 1].Width + 8);
        Assert.Contains(canvas.Children.OfType<TextBlock>(), t => t.Text == "$0");
    });

    [Theory]
    [InlineData(360)]
    [InlineData(780)]
    public void Flujo_ReservaEspacioParaImportesGrandesSinOcultarCero(double ancho) => HeadlessAvalonia.Ejecutar(() =>
    {
        var lienzo = new Canvas();
        var puntos = Enumerable.Range(0, 300).Select(i => new DatoGrafico(
            i.ToString(System.Globalization.CultureInfo.InvariantCulture), i == 120 ? -1500000000 : 9876543210, "$9,876,543,210.00", "#1B4965")).ToArray();
        GeometriaLinea.Dibujar(lienzo, puntos, -1500000000, 9876543210, ancho, 220, "$", esFlujoFinanciero: true);
        var etiquetas = lienzo.Children.OfType<TextBlock>().Where(t => t.Text!.StartsWith('$')).ToArray();
        var linea = lienzo.Children.OfType<Avalonia.Controls.Shapes.Line>().First();
        Assert.Contains(etiquetas, t => t.Text == "$0");
        Assert.Contains(etiquetas, t => t.Text == "$9,876,543,210");
        Assert.All(etiquetas, t => Assert.True(t.Width < linea.StartPoint.X));
        Assert.True(linea.StartPoint.X > 54);
        Assert.True(linea.EndPoint.X > linea.StartPoint.X);
    });

    [Fact]
    public void Monto_EnfocadoConservaUnBordeYLosIncrementosDecimales() => HeadlessAvalonia.Ejecutar(() =>
    {
        var monto = new AmountInput { Label = "Monto", Amount = 91.68m, Minimum = 0, Maximum = 100 };
        var window = new Window { Width = 600, Height = 180, Content = monto };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            var numero = monto.FindControl<NumericUpDown>("NumeroInterno")!;
            var texto = numero.GetVisualDescendants().OfType<TextBox>().Single(t => t.Name == "PART_TextBox");
            texto.Focus(); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            Assert.Equal(new Thickness(0), texto.BorderThickness);
            Assert.Equal(new CornerRadius(10), numero.CornerRadius);
            Assert.Equal(91.68m, monto.Amount);
            var aumentar = numero.GetVisualDescendants().OfType<RepeatButton>().Single(b => b.Name == "PART_IncreaseButton");
            aumentar.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal(92.68m, monto.Amount);
            DataValidationErrors.SetErrors(monto, Errores);
            Assert.True(DataValidationErrors.GetHasErrors(numero));
            DataValidationErrors.SetErrors(monto, null);
            Assert.False(DataValidationErrors.GetHasErrors(numero));
        }
        finally { window.Close(); }
    });
}
