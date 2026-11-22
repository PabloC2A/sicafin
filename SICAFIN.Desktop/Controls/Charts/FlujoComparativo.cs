using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
using SICAFIN.Desktop.Presentation.Converters;

namespace SICAFIN.Desktop.Controls.Charts;

/// <summary>Valores agregados solo para la presentación, conservando precisión monetaria.</summary>
public sealed record PuntoFlujoComparativo(string Periodo, decimal Entradas, decimal Salidas)
{
    public decimal Neto => Entradas - Salidas;
    public string TextoDetalle => FormattableString.Invariant(
        $"{Periodo} · Entradas: ${Entradas:N2} · Salidas: ${Salidas:N2} · Neto: ${Neto:N2}");
}

/// <summary>Entradas y salidas en columnas, con el flujo neto en la misma escala.</summary>
public sealed class FlujoComparativo : UserControl
{
    public static readonly StyledProperty<IReadOnlyList<PuntoFlujoComparativo>?> PuntosProperty =
        AvaloniaProperty.Register<FlujoComparativo, IReadOnlyList<PuntoFlujoComparativo>?>(nameof(Puntos));

    public IReadOnlyList<PuntoFlujoComparativo>? Puntos
    {
        get => GetValue(PuntosProperty);
        set => SetValue(PuntosProperty, value);
    }

    private readonly Canvas _lienzo = new() { Height = 220, ClipToBounds = true };

    public FlujoComparativo()
    {
        Content = _lienzo;
        Height = 220;
        ActualThemeVariantChanged += (_, _) => Dibujar();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == BoundsProperty || change.Property == PuntosProperty) Dibujar();
    }

    protected override void OnLoaded(Avalonia.Interactivity.RoutedEventArgs e)
    {
        base.OnLoaded(e);
        Dibujar();
    }

    private void Dibujar()
    {
        if (_lienzo is null) return;
        _lienzo.Children.Clear();
        var ancho = Bounds.Width;
        if (ancho < 100) return;
        var puntos = Puntos;
        if (puntos is null || puntos.Count == 0 || puntos.All(p => p.Entradas == 0 && p.Salidas == 0))
        {
            _lienzo.Children.Add(new TextBlock { Text = "Sin movimientos en el período", Width = ancho,
                TextAlignment = TextAlignment.Center, Foreground = PincelTema.Resolver("TextSecondaryColor", "#5E7480") });
            return;
        }

        const double alto = 220, arriba = 12, abajo = 30, derecha = 16;
        var maximo = Math.Max(.01d, puntos.Max(p => Math.Max((double)p.Entradas, (double)p.Salidas)));
        var minimo = Math.Min(0d, puntos.Min(p => (double)p.Neto));
        var niveles = new[] { minimo, 0d, maximo / 2, maximo }.Distinct().Order().ToArray();
        var precision = Math.Max(Math.Abs(minimo), maximo) < 10 ? "N2" : "N0";
        string Formato(double valor) => "$" + valor.ToString(precision, CultureInfo.InvariantCulture);
        var anchoEtiqueta = niveles.Select(n =>
        {
            var texto = new TextBlock { Text = Formato(n), FontSize = 11 };
            texto.Measure(Size.Infinity);
            return texto.DesiredSize.Width;
        }).Max();
        var izquierda = Math.Clamp(anchoEtiqueta + 12, 52, Math.Max(52, ancho * .42));
        var util = Math.Max(1, ancho - izquierda - derecha);
        var altoUtil = alto - arriba - abajo;
        double Y(double valor) => arriba + (maximo - valor) / (maximo - minimo) * altoUtil;
        var textoSecundario = PincelTema.Resolver("TextSecondaryColor", "#5E7480");
        var linea = PincelTema.Resolver("PrimaryColor", "#1B4965");
        var posicionesEtiquetas = new List<double>();
        foreach (var nivel in niveles.OrderBy(n => n != 0d))
        {
            var y = Y(nivel);
            _lienzo.Children.Add(new Line { StartPoint = new Point(izquierda, y), EndPoint = new Point(ancho - derecha, y),
                Stroke = PincelTema.Resolver("BorderColor", "#D7E1E8"), StrokeThickness = nivel == 0 ? 1.5 : 1 });
            if (posicionesEtiquetas.Any(posicion => Math.Abs(posicion - y) < 18)) continue;
            var etiqueta = new TextBlock { Text = Formato(nivel), FontSize = 11, Foreground = textoSecundario,
                Width = izquierda - 8, TextTrimming = TextTrimming.CharacterEllipsis };
            ToolTip.SetTip(etiqueta, etiqueta.Text);
            Canvas.SetTop(etiqueta, y - 8);
            _lienzo.Children.Add(etiqueta);
            posicionesEtiquetas.Add(y);
        }

        var paso = util / puntos.Count;
        // Ambas columnas y su separación deben caber en el espacio de cada período.
        var anchoBarra = Math.Min(16, paso * .32);
        var separacion = paso * .08;
        var coordenadas = new Points();
        for (var i = 0; i < puntos.Count; i++)
        {
            var punto = puntos[i];
            var x = izquierda + paso * (i + .5);
            void Barra(decimal importe, double posicion, IBrush color, string titulo)
            {
                var altura = Math.Max(0, Y(0) - Y((double)importe));
                if (altura <= 0) return;
                var rectangulo = new Rectangle { Width = anchoBarra, Height = altura, Fill = color };
                Canvas.SetLeft(rectangulo, posicion);
                Canvas.SetTop(rectangulo, Y((double)importe));
                ToolTip.SetTip(rectangulo, $"{punto.Periodo} · {titulo}: ${importe.ToString("N2", CultureInfo.InvariantCulture)}");
                _lienzo.Children.Add(rectangulo);
            }
            Barra(punto.Entradas, x - anchoBarra - separacion / 2, PincelTema.Resolver("SuccessColor", "#2E8B57"), "Entradas");
            Barra(punto.Salidas, x + separacion / 2, PincelTema.Resolver("SecondaryColor", "#5DC1B9"), "Salidas");
            coordenadas.Add(new Point(x, Y((double)punto.Neto)));
        }
        if (coordenadas.Count > 1) _lienzo.Children.Add(new Polyline { Points = coordenadas, Stroke = linea, StrokeThickness = 2 });
        var diametro = Math.Min(7, paso * .8);
        var ultimaEtiqueta = double.NegativeInfinity;
        for (var i = 0; i < puntos.Count; i++)
        {
            var punto = puntos[i];
            var posicion = coordenadas[i];
            var marca = new Ellipse { Width = diametro, Height = diametro, Fill = PincelTema.Resolver("SurfaceColor", "#FFFFFF"),
                Stroke = linea, StrokeThickness = Math.Min(2, diametro * .25) };
            ToolTip.SetTip(marca, $"{punto.Periodo} · Flujo neto: ${punto.Neto.ToString("N2", CultureInfo.InvariantCulture)}");
            Canvas.SetLeft(marca, posicion.X - diametro / 2);
            Canvas.SetTop(marca, posicion.Y - diametro / 2);
            _lienzo.Children.Add(marca);
            var izquierdaEtiqueta = Math.Clamp(posicion.X - 38, izquierda - 10, Math.Max(izquierda - 10, ancho - 76));
            if (izquierdaEtiqueta - ultimaEtiqueta < 80) continue;
            var etiqueta = new TextBlock { Text = punto.Periodo, Width = 76, FontSize = 10, TextAlignment = TextAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis, Foreground = textoSecundario };
            ToolTip.SetTip(etiqueta, punto.Periodo);
            Canvas.SetLeft(etiqueta, izquierdaEtiqueta);
            Canvas.SetTop(etiqueta, alto - 21);
            _lienzo.Children.Add(etiqueta);
            ultimaEtiqueta = izquierdaEtiqueta;
        }
    }
}
