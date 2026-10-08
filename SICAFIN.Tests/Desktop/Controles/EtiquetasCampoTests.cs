using Avalonia.Controls;
using SICAFIN.Desktop.Controls.Forms;

namespace SICAFIN.Tests.Desktop.Controles;

public sealed class EtiquetasCampoTests
{
    private static readonly string[] ErroresCampo = ["Dato inválido"];
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Campo_CambiosDeEtiquetaYAyuda_ConservanPresentacion(bool esFecha)
    {
        HeadlessAvalonia.Ejecutar(() =>
        {
            UserControl campo = esFecha ? new DateField() : new AmountInput();
            void Actualizar(string etiqueta, string ayuda, bool requerido)
            {
                if (campo is DateField fecha)
                {
                    fecha.Label = etiqueta; fecha.HelpText = ayuda; fecha.IsRequired = requerido;
                }
                else if (campo is AmountInput monto)
                {
                    monto.Label = etiqueta; monto.HelpText = ayuda; monto.IsRequired = requerido;
                }
            }
            var label = campo.FindControl<TextBlock>("LabelText")!;
            var help = campo.FindControl<TextBlock>("HelpTextBlock")!;
            Actualizar("Dato", "Ayuda", true);
            Assert.Equal("Dato *", label.Text);
            Assert.True(label.IsVisible);
            Assert.True(help.IsVisible);
            Actualizar("Dato *  ", "  ", true);
            Assert.Equal("Dato *  ", label.Text);
            Assert.False(help.IsVisible);
            Actualizar("", "", true);
            Assert.False(label.IsVisible);
            Actualizar("Dato", "", false);
            Assert.Equal("Dato", label.Text);

            var input = esFecha ? (Control)campo.FindControl<CalendarDatePicker>("CalendarioInterno")!
                : campo.FindControl<NumericUpDown>("NumeroInterno")!;
            DataValidationErrors.SetErrors(campo, ErroresCampo);
            Assert.True(DataValidationErrors.GetHasErrors(input));
            DataValidationErrors.SetErrors(campo, null);
            Assert.False(DataValidationErrors.GetHasErrors(input));
        });
    }
}
