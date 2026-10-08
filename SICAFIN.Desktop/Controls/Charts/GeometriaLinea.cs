using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System;
using Avalonia.Controls.Shapes;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia;
using SICAFIN.Desktop.Presentation.Converters;

namespace SICAFIN.Desktop.Controls.Charts;

/// <summary>
/// Geometría del LineChart: mapeo valor→punto (puro, testeable) + dibujo de
/// rejilla, área, línea, puntos y etiquetas sobre el Canvas.
/// </summary>
public static class GeometriaLinea
{
    private const double MargenIzquierdo = 44;
    private const double MargenDerecho = 12;
    private const double MargenSuperior = 12;
    private const double MargenInferior = 26;

    public static List<Point> Mapear(
        IList<double> valores, double minimo, double maximo, double ancho, double alto)
    {
        var resultado = new List<Point>(valores.Count);
        if (valores.Count == 0)
        {
            return resultado;
        }

        var rango = Math.Max(maximo - minimo, 1e-9);
        var utilAncho = Math.Max(ancho - MargenIzquierdo - MargenDerecho, 1);
        var utilAlto = Math.Max(alto - MargenSuperior - MargenInferior, 1);
        for (var i = 0; i < valores.Count; i++)
        {
            var x = valores.Count == 1
                ? MargenIzquierdo + (utilAncho / 2)
                : MargenIzquierdo + (utilAncho * i / (valores.Count - 1));
            var y = MargenSuperior + (utilAlto * (1 - ((valores[i] - minimo) / rango)));
            resultado.Add(new Point(x, y));
        }

        return resultado;
    }

    public static void Dibujar(
        Canvas? lienzo,
        IList<DatoGrafico>? puntos,
        double minimo,
        double maximo,
        double ancho,
        double alto,
        string prefijoY = "",
        string textoVacio = "Sin datos en el período")
    {
        if (lienzo is null)
        {
            return;
        }

        lienzo.Children.Clear();
        if (puntos is null || puntos.Count == 0)
        {
            var vacio = new TextBlock
            {
                Text = textoVacio,
                FontSize = 13,
                Foreground = PincelTema.Resolver("TextSecondaryColor", "#5E7480"),
                TextAlignment = TextAlignment.Center,
            };
            Canvas.SetLeft(vacio, 0);
            Canvas.SetTop(vacio, (alto / 2) - 10);
            vacio.Width = ancho;
            lienzo.Children.Add(vacio);
            return;
        }

        var bajo = Math.Min(minimo, 0);
        var techo = Math.Max(maximo, bajo + 1e-9);
        var valores = puntos.Select(p => p.Valor).ToList();
        var coordenadas = Mapear(valores, bajo, techo, ancho, alto);
        var lineaBase = MargenSuperior + ((alto - MargenSuperior - MargenInferior) * (1 - ((0 - bajo) / (techo - bajo))));
        var pincelRejilla = PincelTema.Resolver("BorderColor", "#D7E1E8");
        var pincelLinea = PincelTema.Resolver("PrimaryColor", "#1B4965");
        var pincelArea = PincelTema.Resolver("ChartAreaColor", "#2E5DC1B9");

        foreach (var fraccion in new[] { 0.0, 0.5, 1.0 })
        {
            var y = MargenSuperior + ((alto - MargenSuperior - MargenInferior) * (1 - fraccion));
            lienzo.Children.Add(new Line
            {
                StartPoint = new Point(MargenIzquierdo, y),
                EndPoint = new Point(ancho - MargenDerecho, y),
                Stroke = pincelRejilla,
                StrokeThickness = 1,
            });
            var etiqueta = new TextBlock
            {
                Text = $"{prefijoY}{(bajo + ((techo - bajo) * fraccion)).ToString("N0", CultureInfo.InvariantCulture)}",
                FontSize = 11,
                Foreground = PincelTema.Resolver("TextSecondaryColor", "#5E7480"),
            };
            Canvas.SetLeft(etiqueta, 0);
            Canvas.SetTop(etiqueta, y - 8);
            lienzo.Children.Add(etiqueta);
        }

        if (coordenadas.Count > 1)
        {
            var figura = new PathFigure
            {
                StartPoint = new Point(coordenadas[0].X, lineaBase),
                IsClosed = true,
                Segments = new PathSegments(),
            };
            foreach (var p in coordenadas)
            {
                figura.Segments.Add(new LineSegment { Point = p });
            }

            figura.Segments.Add(new LineSegment { Point = new Point(coordenadas[^1].X, lineaBase) });
            lienzo.Children.Add(new Avalonia.Controls.Shapes.Path
            {
                Data = new PathGeometry { Figures = [figura] },
                Fill = pincelArea,
            });
            lienzo.Children.Add(new Polyline
            {
                Points = coordenadas,
                Stroke = pincelLinea,
                StrokeThickness = 2.5,
            });
        }

        foreach (var (punto, coordenada) in puntos.Zip(coordenadas))
        {
            var marca = new Ellipse
            {
                Width = 8,
                Height = 8,
                Fill = PincelTema.Resolver("SurfaceColor", "#FFFFFF"),
                Stroke = pincelLinea,
                StrokeThickness = 2,
            };
            marca.SetValue(ToolTip.TipProperty, $"{punto.Etiqueta}: {punto.TextoValor}");
            Canvas.SetLeft(marca, coordenada.X - 4);
            Canvas.SetTop(marca, coordenada.Y - 4);
            lienzo.Children.Add(marca);

            var texto = new TextBlock
            {
                Text = punto.Etiqueta,
                FontSize = 11,
                Foreground = PincelTema.Resolver("TextSecondaryColor", "#5E7480"),
            };
            Canvas.SetLeft(texto, coordenada.X - 14);
            Canvas.SetTop(texto, alto - 20);
            lienzo.Children.Add(texto);
        }
    }
}
