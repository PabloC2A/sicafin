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
    private const double MargenIzquierdo = 54;
    private const double MargenDerecho = 24;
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
        string textoVacio = "Sin datos en el período",
        bool esFlujoFinanciero = false)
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
        var techo = Math.Max(maximo, bajo == 0 ? 1 : 0);
        var valores = puntos.Select(p => p.Valor).ToList();
        var coordenadas = Mapear(valores, bajo, techo, ancho, alto);
        var lineaBase = MargenSuperior + ((alto - MargenSuperior - MargenInferior) * (1 - ((0 - bajo) / (techo - bajo))));
        var pincelRejilla = PincelTema.Resolver("BorderColor", "#D7E1E8");
        var pincelLinea = PincelTema.Resolver("PrimaryColor", "#1B4965");
        var pincelArea = PincelTema.Resolver("ChartAreaColor", "#2E5DC1B9");

        var niveles = new[] { bajo, (bajo + techo) / 2, techo, 0 }.Distinct().Order().ToArray();
        // En un flujo con entradas y salidas, cero es la referencia de las barras.
        // Si queda demasiado cerca del punto medio, conservar cero y los extremos.
        if (esFlujoFinanciero && bajo < 0 && techo > 0) niveles = [bajo, 0, techo];
        foreach (var nivel in niveles)
        {
            var y = MargenSuperior + ((alto - MargenSuperior - MargenInferior) * (1 - (nivel - bajo) / (techo - bajo)));
            var esCero = Math.Abs(nivel) < 1e-9;
            lienzo.Children.Add(new Line
            {
                StartPoint = new Point(MargenIzquierdo, y),
                EndPoint = new Point(ancho - MargenDerecho, y),
                Stroke = esCero ? PincelTema.Resolver("TextSecondaryColor", "#5E7480") : pincelRejilla,
                StrokeThickness = esCero ? 1.5 : 1,
            });
            var etiqueta = new TextBlock
            {
                Text = $"{prefijoY}{nivel.ToString(Math.Abs(nivel % 1) > 1e-9 ? "N1" : "N0", CultureInfo.InvariantCulture)}",
                FontSize = 11,
                Foreground = PincelTema.Resolver("TextSecondaryColor", "#5E7480"),
            };
            Canvas.SetLeft(etiqueta, 0);
            Canvas.SetTop(etiqueta, y - 8);
            lienzo.Children.Add(etiqueta);
        }

        if (esFlujoFinanciero)
        {
            var grosor = Math.Clamp((ancho - MargenIzquierdo - MargenDerecho) / Math.Max(puntos.Count, 1) * 0.58, 3, 10);
            foreach (var (punto, coordenada) in puntos.Zip(coordenadas))
            {
                if (Math.Abs(punto.Valor) < 1e-9)
                {
                    continue;
                }

                var color = punto.Valor > 0
                    ? PincelTema.Resolver("SuccessColor", "#2E8B57")
                    : PincelTema.Resolver("ErrorColor", "#B42318");
                var barra = new Line
                {
                    StartPoint = new Point(coordenada.X, lineaBase),
                    EndPoint = coordenada,
                    Stroke = color,
                    StrokeThickness = grosor,
                    StrokeLineCap = PenLineCap.Round,
                };
                barra.SetValue(ToolTip.TipProperty, $"{punto.Etiqueta}: {punto.TextoValor}");
                lienzo.Children.Add(barra);
            }
        }
        else if (coordenadas.Count > 1)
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

        var ultimaEtiquetaX = double.NegativeInfinity;
        for (var i = 0; i < puntos.Count; i++)
        {
            var punto = puntos[i];
            var coordenada = coordenadas[i];
            if (!esFlujoFinanciero)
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
            }

            var esUltima = i == puntos.Count - 1;
            if (string.IsNullOrWhiteSpace(punto.Etiqueta)
                || coordenada.X - ultimaEtiquetaX < 72
                || (!esUltima && coordenadas[^1].X - coordenada.X < 72))
            {
                continue;
            }

            var texto = new TextBlock
            {
                Text = punto.Etiqueta,
                FontSize = 11,
                Foreground = PincelTema.Resolver("TextSecondaryColor", "#5E7480"),
            };
            texto.Width = 56;
            texto.TextAlignment = TextAlignment.Center;
            Canvas.SetLeft(texto, Math.Clamp(coordenada.X - 28, MargenIzquierdo - 28, Math.Max(MargenIzquierdo - 28, ancho - MargenDerecho - 28)));
            Canvas.SetTop(texto, alto - 20);
            lienzo.Children.Add(texto);
            ultimaEtiquetaX = coordenada.X;
        }
    }
}
