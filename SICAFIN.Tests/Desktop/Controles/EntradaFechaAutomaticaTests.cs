using System.Globalization;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SICAFIN.Desktop.Controls.Forms;

namespace SICAFIN.Tests.Desktop.Controles;

public sealed class EntradaFechaAutomaticaTests
{
    private static readonly string[] FechasInvalidas = ["31022026", "32132026"];
    [Theory]
    [InlineData(false, "es-EC")]
    [InlineData(true, "es-EC")]
    [InlineData(false, "en-US")]
    public void Fecha_AdmiteEscrituraYCalendarioEnAmbosControles(bool usarCampo, string idioma)
        => HeadlessAvalonia.Ejecutar(() =>
    {
        var cultura = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(idioma);
        var campo = usarCampo ? new DateField() : null;
        var selector = campo?.FindControl<CalendarDatePicker>("CalendarioInterno") ?? new CalendarDatePicker();
        var window = new Window { Width = 500, Height = 250, Content = (Control?)campo ?? selector };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            var entrada = Assert.Single(selector.GetVisualDescendants().OfType<TextBox>());
            entrada.Focus(); Dispatcher.UIThread.RunJobs();
            foreach (var caracter in "12052000") { window.KeyTextInput(caracter.ToString()); Dispatcher.UIThread.RunJobs(); }
            Assert.Equal("12/05/2000", entrada.Text);
            window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(new DateTime(2000, 5, 12), selector.SelectedDate?.Date);
            if (campo is not null) Assert.Equal(new DateTime(2000, 5, 12), campo.SelectedDate?.Date);
            selector.IsDropDownOpen = true; Dispatcher.UIThread.RunJobs();
            Assert.True(selector.IsDropDownOpen);
            selector.SelectedDate = new DateTime(2001, 6, 15);
            selector.IsDropDownOpen = false; Dispatcher.UIThread.RunJobs();
            Assert.Equal(new DateTime(2001, 6, 15), selector.SelectedDate?.Date);
        }
        finally { window.Close(); CultureInfo.CurrentCulture = cultura; }
    });

    [Fact]
    public void Fecha_PermiteBorrarSeparadoresYPegarDigitos()
        => HeadlessAvalonia.Ejecutar(() =>
    {
        var selector = new CalendarDatePicker();
        var window = new Window { Width = 500, Height = 250, Content = selector };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            var entrada = Assert.Single(selector.GetVisualDescendants().OfType<TextBox>());
            entrada.Focus(); Dispatcher.UIThread.RunJobs();
            window.KeyTextInput("12"); Dispatcher.UIThread.RunJobs();
            Assert.Equal("12/", entrada.Text);
            window.KeyPress(Key.Back, RawInputModifiers.None, PhysicalKey.Backspace, null);
            window.KeyRelease(Key.Back, RawInputModifiers.None, PhysicalKey.Backspace, null);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("1", entrada.Text);
            entrada.SelectAll(); window.KeyTextInput("12052000"); Dispatcher.UIThread.RunJobs();
            Assert.Equal("12/05/2000", entrada.Text);
            entrada.SelectAll();
            foreach (var caracter in "12/05/2000") { window.KeyTextInput(caracter.ToString()); Dispatcher.UIThread.RunJobs(); }
            Assert.Equal("12/05/2000", entrada.Text);
            window.KeyTextInput("22222"); Dispatcher.UIThread.RunJobs();
            Assert.Equal("12/05/2000", entrada.Text);
            entrada.SelectAll(); window.KeyTextInput("112222222222222"); Dispatcher.UIThread.RunJobs();
            Assert.Equal("12/05/2000", entrada.Text);
        }
        finally { window.Close(); }
    });

    [Fact]
    public void FechaInvalida_SeMantieneAlCambiarElFocoYSeLimpiaAlCorregir()
        => HeadlessAvalonia.Ejecutar(() =>
    {
        var campo = new DateField();
        var boton = new Button { Content = "Continuar" };
        var panel = new StackPanel(); panel.Children.Add(campo); panel.Children.Add(boton);
        var window = new Window { Width = 500, Height = 250, Content = panel };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            var entrada = Assert.Single(campo.GetVisualDescendants().OfType<TextBox>());
            entrada.Focus(); window.KeyTextInput("11222222"); Dispatcher.UIThread.RunJobs();
            Assert.True(campo.FechaInvalida);
            boton.Focus(); Dispatcher.UIThread.RunJobs();
            Assert.True(campo.FechaInvalida);
            entrada.Focus(); entrada.SelectAll(); window.KeyTextInput("12052000"); Dispatcher.UIThread.RunJobs();
            Assert.False(campo.FechaInvalida);
        }
        finally { window.Close(); }
    });

    [Fact]
    public void Reinicio_LimpiaFechaYError()
        => HeadlessAvalonia.Ejecutar(() =>
    {
        var campo = new DateField();
        var ventana = new Window { Width = 500, Height = 250, Content = campo };
        try
        {
            ventana.Show(); Dispatcher.UIThread.RunJobs(); ventana.UpdateLayout();
            var entrada = Assert.Single(campo.GetVisualDescendants().OfType<TextBox>());
            entrada.Focus(); ventana.KeyTextInput("11222222"); Dispatcher.UIThread.RunJobs();
            Assert.True(campo.FechaInvalida);
            campo.ReinicioVersion++; Dispatcher.UIThread.RunJobs();
            Assert.False(campo.FechaInvalida);
            Assert.True(string.IsNullOrEmpty(entrada.Text));
            Assert.Null(campo.SelectedDate);
        }
        finally { ventana.Close(); }
    });

    [Fact]
    public void Limites_DistinguenFechasFueraDelRangoYSusExtremos()
        => HeadlessAvalonia.Ejecutar(() =>
    {
        var campo = new DateField { MinDate = new DateTime(2020, 1, 1), MaxDate = new DateTime(2026, 12, 31) };
        var ventana = new Window { Width = 500, Height = 250, Content = campo };
        try
        {
            ventana.Show(); Dispatcher.UIThread.RunJobs(); ventana.UpdateLayout();
            var entrada = Assert.Single(campo.GetVisualDescendants().OfType<TextBox>());
            entrada.Focus();
            ventana.KeyTextInput("31122019"); Dispatcher.UIThread.RunJobs();
            Assert.True(campo.FechaInvalida);
            entrada.SelectAll(); ventana.KeyTextInput("01012027"); Dispatcher.UIThread.RunJobs();
            Assert.True(campo.FechaInvalida);
            entrada.SelectAll(); ventana.KeyTextInput("01012020"); Dispatcher.UIThread.RunJobs();
            Assert.False(campo.FechaInvalida);
            entrada.SelectAll(); ventana.KeyTextInput("31122026"); Dispatcher.UIThread.RunJobs();
            Assert.False(campo.FechaInvalida);
        }
        finally { ventana.Close(); }
    });

    [Fact]
    public void Fecha_ConservaValidacionDeFechas()
        => HeadlessAvalonia.Ejecutar(() =>
    {
        var selector = new CalendarDatePicker { DisplayDateStart = new DateTime(2020, 1, 1) };
        var window = new Window { Width = 500, Height = 250, Content = selector };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            var entrada = Assert.Single(selector.GetVisualDescendants().OfType<TextBox>());
            entrada.Focus(); Dispatcher.UIThread.RunJobs();
            foreach (var fecha in FechasInvalidas)
            {
                entrada.SelectAll(); window.KeyTextInput(fecha); Dispatcher.UIThread.RunJobs();
                Assert.Equal("Ingrese una fecha válida en formato dd/mm/aaaa.", EntradaFechaAutomatica.GetMensajeError(selector));
                window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
                window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
                Dispatcher.UIThread.RunJobs();
                Assert.Null(selector.SelectedDate);
            }
            entrada.SelectAll(); window.KeyTextInput("29022024"); Dispatcher.UIThread.RunJobs();
            window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(new DateTime(2024, 2, 29), selector.SelectedDate?.Date);
        }
        finally { window.Close(); }
    });
}
