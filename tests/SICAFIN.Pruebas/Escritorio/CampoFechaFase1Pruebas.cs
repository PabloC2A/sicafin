using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SICAFIN.Escritorio.Controles.Formularios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Escritorio;

[Trait("Categoria", "Escritorio")]
public sealed class CampoFechaFase1Pruebas
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Calendario_MantienePopupTrasNavegarPorAnioYLoCierraAlElegirDia(bool simularCierre) =>
        SesionAvalonia.Ejecutar(() =>
        {
            var campo = new CampoFecha { DisplayDate = new DateTime(2026, 6, 1) };
            campo.Width = 260;
            campo.Height = 40;
            campo.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left;
            campo.VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top;
            var ventana = new Window { Width = 900, Height = 650, Content = campo };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                campo.IsDropDownOpen = true;
                Dispatcher.UIThread.RunJobs();

                var calendario = Assert.Single(ventana.GetVisualDescendants().OfType<Calendar>());
                var encabezado = Assert.Single(calendario.GetVisualDescendants().OfType<Button>(), boton => boton.Name?.Contains("Header", StringComparison.Ordinal) == true);
                var puntoEncabezado = encabezado.TranslatePoint(new Point(encabezado.Bounds.Width / 2, encabezado.Bounds.Height / 2), ventana);
                Assert.NotNull(puntoEncabezado);
                ventana.MouseDown(puntoEncabezado.Value, Avalonia.Input.MouseButton.Left);
                ventana.MouseUp(puntoEncabezado.Value, Avalonia.Input.MouseButton.Left);
                Dispatcher.UIThread.RunJobs();

                Assert.Equal(CalendarMode.Year, calendario.DisplayMode);
                Assert.True(campo.IsDropDownOpen);

                var puntoHeaderDecada = encabezado.TranslatePoint(new Point(encabezado.Bounds.Width / 2, encabezado.Bounds.Height / 2), ventana);
                Assert.NotNull(puntoHeaderDecada);
                ventana.MouseMove(puntoHeaderDecada.Value);
                ventana.MouseDown(puntoHeaderDecada.Value, Avalonia.Input.MouseButton.Left);
                ventana.MouseUp(puntoHeaderDecada.Value, Avalonia.Input.MouseButton.Left);
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(CalendarMode.Decade, calendario.DisplayMode);
                Assert.True(campo.IsDropDownOpen);

                var anioActual = 2026.ToString(System.Globalization.CultureInfo.InvariantCulture);
                var botonAnio = Assert.Single(calendario.GetVisualDescendants().OfType<Button>(), boton => boton.Content?.ToString() == anioActual);
                var puntoAnio = botonAnio.TranslatePoint(new Point(botonAnio.Bounds.Width / 2, botonAnio.Bounds.Height / 2), ventana);
                Assert.NotNull(puntoAnio);
                ventana.MouseMove(puntoAnio.Value);
                ventana.MouseDown(puntoAnio.Value, Avalonia.Input.MouseButton.Left);
                ventana.MouseUp(puntoAnio.Value, Avalonia.Input.MouseButton.Left);
                Dispatcher.UIThread.RunJobs();

                Assert.Equal(CalendarMode.Year, calendario.DisplayMode);
                Assert.True(campo.IsDropDownOpen);

                var botonMes = Assert.Single(calendario.GetVisualDescendants().OfType<CalendarButton>(), boton => boton.DataContext is DateTime fecha && fecha.Month == 4 && fecha.Year == 2026);
                var puntoMes = botonMes.TranslatePoint(new Point(botonMes.Bounds.Width / 2, botonMes.Bounds.Height / 2), ventana);
                Assert.NotNull(puntoMes);
                var objetivoMes = ventana.InputHitTest(puntoMes.Value);
                Assert.True(EsVisualDe(botonMes, objetivoMes), $"El punto calculado para el mes impactó en {objetivoMes?.GetType().Name ?? "nulo"}.");
                ventana.MouseMove(puntoMes.Value);
                ventana.MouseDown(puntoMes.Value, Avalonia.Input.MouseButton.Left);
                var cierres = 0;
                if (simularCierre)
                {
                    calendario.DisplayDate = new DateTime(2026, 4, 1);
                    calendario.DisplayMode = CalendarMode.Month;
                    var popup = Assert.Single(campo.GetVisualDescendants().OfType<Popup>());
                    campo.CalendarClosed += (_, _) => cierres++;
                    using var puntero = new Pointer(1, PointerType.Mouse, true);
                    var propiedades = new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.LeftButtonReleased);
                    calendario.RaiseEvent(new PointerReleasedEventArgs(calendario, puntero, ventana, puntoMes.Value, 0,
                        propiedades, KeyModifiers.None, MouseButton.Left));
                    popup.IsOpen = false;
                }
                else
                {
                    ventana.MouseUp(puntoMes.Value, Avalonia.Input.MouseButton.Left);
                }

                Dispatcher.UIThread.RunJobs();
                Assert.Equal(simularCierre ? 1 : 0, cierres);

                Assert.Equal(CalendarMode.Month, calendario.DisplayMode);
                Assert.Equal(4, calendario.DisplayDate.Month);
                Assert.True(campo.IsDropDownOpen);

                if (simularCierre)
                {
                    ventana.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, string.Empty);
                    Dispatcher.UIThread.RunJobs();
                    Assert.False(campo.IsDropDownOpen);
                    return true;
                }

                var dia = Assert.Single(calendario.GetVisualDescendants().OfType<CalendarDayButton>(), boton => boton.Content?.ToString() == "15");
                var puntoDia = dia.TranslatePoint(new Point(dia.Bounds.Width / 2, dia.Bounds.Height / 2), ventana);
                Assert.NotNull(puntoDia);
                ventana.MouseMove(puntoDia.Value);
                ventana.MouseDown(puntoDia.Value, Avalonia.Input.MouseButton.Left);
                ventana.MouseUp(puntoDia.Value, Avalonia.Input.MouseButton.Left);
                Dispatcher.UIThread.RunJobs();

                Assert.False(campo.IsDropDownOpen);
                Assert.Equal(new DateTime(2026, 4, 15), campo.SelectedDate);
                return true;
            }
            finally
            {
                ventana.Close();
            }
        });

    [Fact]
    public Task Calendario_CierraAlPresionarEscapeYAlHacerClicFueraTrasNavegar() =>
        SesionAvalonia.Ejecutar(() =>
        {
            var campo = new CampoFecha { DisplayDate = new DateTime(2026, 6, 1) };
            campo.Width = 260;
            campo.Height = 40;
            campo.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left;
            campo.VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top;
            var exterior = new Button { Content = "Fuera del calendario", Width = 180, Height = 44 };
            var ventana = new Window
            {
                Width = 900,
                Height = 650,
                Content = new Grid
                {
                    Children =
                    {
                        campo,
                        new Border
                        {
                            Child = exterior,
                            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right,
                            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Bottom,
                            Margin = new Thickness(16),
                        },
                    },
                },
            };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                campo.IsDropDownOpen = true;
                Dispatcher.UIThread.RunJobs();
                ventana.KeyPress(Avalonia.Input.Key.Escape, Avalonia.Input.RawInputModifiers.None, Avalonia.Input.PhysicalKey.Escape, string.Empty);
                Dispatcher.UIThread.RunJobs();
                Assert.False(campo.IsDropDownOpen);

                campo.IsDropDownOpen = true;
                Dispatcher.UIThread.RunJobs();
                var calendario = Assert.Single(ventana.GetVisualDescendants().OfType<Calendar>());
                var encabezado = Assert.Single(calendario.GetVisualDescendants().OfType<Button>(), boton => boton.Name?.Contains("Header", StringComparison.Ordinal) == true);
                var puntoEncabezado = encabezado.TranslatePoint(new Point(encabezado.Bounds.Width / 2, encabezado.Bounds.Height / 2), ventana);
                Assert.NotNull(puntoEncabezado);
                ventana.MouseMove(puntoEncabezado.Value);
                ventana.MouseDown(puntoEncabezado.Value, Avalonia.Input.MouseButton.Left);
                ventana.MouseUp(puntoEncabezado.Value, Avalonia.Input.MouseButton.Left);
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(CalendarMode.Year, calendario.DisplayMode);
                Assert.True(campo.IsDropDownOpen);

                var puntoExterior = exterior.TranslatePoint(new Point(exterior.Bounds.Width / 2, exterior.Bounds.Height / 2), ventana);
                Assert.NotNull(puntoExterior);
                var origenCalendario = calendario.TranslatePoint(default, ventana);
                Assert.NotNull(origenCalendario);
                var rectanguloCalendario = new Rect(origenCalendario.Value, calendario.Bounds.Size);
                Assert.False(rectanguloCalendario.Contains(puntoExterior.Value), "El punto de dismiss debe quedar fuera de la caja visible del calendario.");
                ventana.MouseMove(puntoExterior.Value);
                ventana.MouseDown(puntoExterior.Value, Avalonia.Input.MouseButton.Left);
                ventana.MouseUp(puntoExterior.Value, Avalonia.Input.MouseButton.Left);
                Dispatcher.UIThread.RunJobs();
                Assert.False(campo.IsDropDownOpen);
                return true;
            }
            finally
            {
                ventana.Close();
            }
        });

    [Fact]
    public Task EscapeInmediatoTrasCambiarModoNoReabreElCalendario() =>
        SesionAvalonia.Ejecutar(() =>
        {
            var campo = new CampoFecha { DisplayDate = new DateTime(2026, 6, 1) };
            var ventana = new Window { Content = campo, Width = 740, Height = 480 };
            try
            {
                ventana.Show();
                campo.IsDropDownOpen = true;
                Dispatcher.UIThread.RunJobs();
                var calendario = Assert.Single(ventana.GetVisualDescendants().OfType<Calendar>());
                var encabezado = Assert.Single(calendario.GetVisualDescendants().OfType<Button>(),
                    boton => boton.Name?.Contains("Header", StringComparison.Ordinal) == true);
                var punto = encabezado.TranslatePoint(new Point(encabezado.Bounds.Width / 2, encabezado.Bounds.Height / 2), ventana);
                Assert.NotNull(punto);
                ventana.MouseDown(punto.Value, Avalonia.Input.MouseButton.Left);
                ventana.MouseUp(punto.Value, Avalonia.Input.MouseButton.Left);
                Assert.Equal(CalendarMode.Year, calendario.DisplayMode);
                ventana.KeyPress(Avalonia.Input.Key.Escape, Avalonia.Input.RawInputModifiers.None, Avalonia.Input.PhysicalKey.Escape, string.Empty);
                Dispatcher.UIThread.RunJobs();
                Assert.False(campo.IsDropDownOpen);
                return true;
            }
            finally
            {
                ventana.Close();
            }
        });

    private static bool EsVisualDe(Control objetivo, IInputElement? hit) =>
        hit is Visual visual && (ReferenceEquals(visual, objetivo) || visual.GetVisualAncestors().Contains(objetivo));

}
