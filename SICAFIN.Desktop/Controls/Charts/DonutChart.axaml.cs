using System.Collections.Generic;
using System.Collections.Specialized;
using System.Linq;
using System;
using Avalonia.Controls.Shapes;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia;

namespace SICAFIN.Desktop.Controls.Charts;

public sealed partial class DonutChart : UserControl
{
    private const double Diametro = 200;
    private const double Grosor = 28;
    private INotifyCollectionChanged? _coleccionObservada;

    public static readonly StyledProperty<IList<DatoGrafico>?> SegmentosProperty =
        AvaloniaProperty.Register<DonutChart, IList<DatoGrafico>?>(nameof(Segmentos));

    public static readonly StyledProperty<string> TextoCentroProperty =
        AvaloniaProperty.Register<DonutChart, string>(nameof(TextoCentro), string.Empty);

    public static readonly StyledProperty<string> SubCentroProperty =
        AvaloniaProperty.Register<DonutChart, string>(nameof(SubCentro), string.Empty);

    public IList<DatoGrafico>? Segmentos
    {
        get => GetValue(SegmentosProperty);
        set => SetValue(SegmentosProperty, value);
    }

    public string TextoCentro
    {
        get => GetValue(TextoCentroProperty);
        set => SetValue(TextoCentroProperty, value);
    }

    public string SubCentro
    {
        get => GetValue(SubCentroProperty);
        set => SetValue(SubCentroProperty, value);
    }

    public DonutChart()
    {
        InitializeComponent();
        ActualThemeVariantChanged += (_, _) =>
        {
            Reconstruir();
            RefreshLegend();
        };
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == BoundsProperty && this.FindControl<Grid>("DistributionGrid") is { } layout)
        {
            var narrow = Bounds.Width < 320;
            layout.ColumnDefinitions = new ColumnDefinitions(narrow ? "*" : "Auto,*");
            layout.RowDefinitions = new RowDefinitions(narrow ? "Auto,Auto" : "Auto");
            if (this.FindControl<Viewbox>("RingView") is { } ring)
                ring.Width = ring.Height = Bounds.Width < 450 ? 140 : 176;
            if (this.FindControl<ItemsControl>("Legend") is { } legend)
            {
                Grid.SetColumn(legend, narrow ? 0 : 1);
                Grid.SetRow(legend, narrow ? 1 : 0);
            }
        }
        if (change.Property == SegmentosProperty)
        {
            ObservarColeccion();
            Reconstruir();
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        ObservarColeccion();
        Reconstruir();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_coleccionObservada is not null) _coleccionObservada.CollectionChanged -= AlCambiarColeccion;
        _coleccionObservada = null;
        base.OnDetachedFromVisualTree(e);
    }

    private void ObservarColeccion()
    {
        if (_coleccionObservada is not null) _coleccionObservada.CollectionChanged -= AlCambiarColeccion;
        _coleccionObservada = Segmentos as INotifyCollectionChanged;
        if (_coleccionObservada is not null) _coleccionObservada.CollectionChanged += AlCambiarColeccion;
    }

    private void AlCambiarColeccion(object? sender, NotifyCollectionChangedEventArgs e) => Reconstruir();

    protected override void OnLoaded(Avalonia.Interactivity.RoutedEventArgs e)
    {
        base.OnLoaded(e);
        Reconstruir();
        RefreshLegend();
    }

    private void RefreshLegend()
    {
        foreach (var ellipse in Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(this).OfType<Ellipse>())
            if (ellipse.DataContext is DatoGrafico point)
                ellipse.SetCurrentValue(Ellipse.FillProperty, SICAFIN.Desktop.Presentation.Converters.PincelTema.ParaGrafico(point.ColorHex));
    }

    private void Reconstruir()
    {
        var lienzo = this.FindControl<Panel>("Anillo");
        if (lienzo is null)
        {
            return;
        }

        lienzo.Children.Clear();
        var segmentos = Segmentos?.Where(s => s.Valor > 0).ToList();
        if (segmentos is null || segmentos.Count == 0)
        {
            return;
        }

        var total = segmentos.Sum(s => s.Valor);
        if (total <= 0)
        {
            return;
        }

        double radio = (Diametro - Grosor) / 2;
        double centro = Diametro / 2;
        double acumulado = 0;
        foreach (var segmento in segmentos)
        {
            double inicio = -90 + (360 * acumulado / total);
            double barrido = 360 * segmento.Valor / total;
            acumulado += segmento.Valor;
            var pincel = SICAFIN.Desktop.Presentation.Converters.PincelTema.ParaGrafico(segmento.ColorHex);
            var ayuda = $"{segmento.Etiqueta}: {segmento.TextoValor}";
            if (barrido >= 359.99)
            {
                var circulo = new Ellipse
                {
                    Width = Diametro,
                    Height = Diametro,
                    Stroke = pincel,
                    StrokeThickness = Grosor,
                };
                circulo.SetValue(ToolTip.TipProperty, ayuda);
                lienzo.Children.Add(circulo);
            }
            else
            {
                double radianesInicio = inicio * Math.PI / 180;
                double radianesFin = (inicio + barrido) * Math.PI / 180;
                var figura = new PathFigure
                {
                    StartPoint = new Point(
                        centro + (radio * Math.Cos(radianesInicio)),
                        centro + (radio * Math.Sin(radianesInicio))),
                    IsClosed = false,
                    Segments =
                    [
                        new ArcSegment
                        {
                            Point = new Point(
                                centro + (radio * Math.Cos(radianesFin)),
                                centro + (radio * Math.Sin(radianesFin))),
                            Size = new Size(radio, radio),
                            SweepDirection = SweepDirection.Clockwise,
                            IsLargeArc = barrido > 180,
                        },
                    ],
                };
                lienzo.Children.Add(new Avalonia.Controls.Shapes.Path
                {
                    Data = new PathGeometry { Figures = [figura] },
                    Stroke = pincel,
                    StrokeThickness = Grosor,
                });
                lienzo.Children[^1].SetValue(ToolTip.TipProperty, ayuda);
            }
        }
    }
}
