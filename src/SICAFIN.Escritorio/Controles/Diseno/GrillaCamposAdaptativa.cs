using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;

namespace SICAFIN.Escritorio.Controles.Diseno;

/// <summary>
/// Campos en dos columnas que se apilan automáticamente cuando el espacio disponible es reducido.
///</summary>
public sealed class GrillaCamposAdaptativa : Grid
{
    private readonly HashSet<Control> _observados = [];
    private bool _reorganizacionPendiente;
    private bool? _dosColumnas;

    /// <summary>Propiedad de ancho límite por debajo del cual la grilla colapsa a una columna.</summary>
    public static readonly StyledProperty<double> AnchoColapsoProperty =
        AvaloniaProperty.Register<GrillaCamposAdaptativa, double>(nameof(AnchoColapso), 600);

    /// <summary>Propiedad de cantidad máxima de columnas visibles.</summary>
    public static readonly StyledProperty<int> ColumnasMaximasProperty =
        AvaloniaProperty.Register<GrillaCamposAdaptativa, int>(nameof(ColumnasMaximas), 2);

    /// <summary>Propiedad de ancho mínimo estimado por columna cuando hay más de dos columnas.</summary>
    public static readonly StyledProperty<double> AnchoMinimoColumnaProperty =
        AvaloniaProperty.Register<GrillaCamposAdaptativa, double>(nameof(AnchoMinimoColumna), 260);

    /// <summary>Ancho debajo del cual dos columnas se apilan verticalmente.</summary>
    public double AnchoColapso
    {
        get => GetValue(AnchoColapsoProperty);
        set => SetValue(AnchoColapsoProperty, value);
    }

    /// <summary>Cantidad máxima de columnas que distribuye la grilla.</summary>
    public int ColumnasMaximas
    {
        get => GetValue(ColumnasMaximasProperty);
        set => SetValue(ColumnasMaximasProperty, value);
    }

    /// <summary>Ancho mínimo deseado por cada columna al calcular columnas dinámicas.</summary>
    public double AnchoMinimoColumna
    {
        get => GetValue(AnchoMinimoColumnaProperty);
        set => SetValue(AnchoMinimoColumnaProperty, value);
    }

    /// <summary>Inicializa la grilla adaptativa y observa la visibilidad de sus controles hijos.</summary>
    public GrillaCamposAdaptativa()
    {
        ColumnSpacing = 24;
        RowSpacing = 20;
        Children.CollectionChanged += (_, _) =>
        {
            foreach (var anterior in _observados.Where(c => !Children.Contains(c)).ToArray())
            {
                anterior.PropertyChanged -= AlCambiarVisibilidad;
                _observados.Remove(anterior);
            }

            foreach (var control in Children)
            {
                if (_observados.Add(control))
                {
                    control.PropertyChanged += AlCambiarVisibilidad;
                }
            }

            Reorganizar();
        };
        Reorganizar();
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == BoundsProperty)
        {
            ProgramarReorganizacion();
        }
        else if (change.Property == ColumnasMaximasProperty
                 || change.Property == AnchoColapsoProperty
                 || change.Property == AnchoMinimoColumnaProperty)
        {
            _dosColumnas = null;
            Reorganizar();
        }
    }

    private void AlCambiarVisibilidad(object? sender, AvaloniaPropertyChangedEventArgs change)
    {
        if (change.Property == IsVisibleProperty)
        {
            ProgramarReorganizacion();
        }
    }

    /// <inheritdoc />
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        foreach (var control in Children)
        {
            if (_observados.Add(control))
            {
                control.PropertyChanged += AlCambiarVisibilidad;
            }
        }

        Reorganizar();
    }

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        foreach (var control in _observados)
        {
            control.PropertyChanged -= AlCambiarVisibilidad;
        }

        _observados.Clear();
        base.OnDetachedFromVisualTree(e);
    }

    private void ProgramarReorganizacion()
    {
        if (_reorganizacionPendiente || VisualRoot is null)
        {
            return;
        }

        _reorganizacionPendiente = true;
        Dispatcher.UIThread.Post(() =>
        {
            _reorganizacionPendiente = false;
            if (VisualRoot is not null)
            {
                Reorganizar();
            }
        }, DispatcherPriority.Loaded);
    }

    private void Reorganizar()
    {
        var max = Math.Clamp(ColumnasMaximas, 1, 6);
        const double tolerancia = 12;
        var ancho = Bounds.Width;
        int columnas;
        if (ancho <= 0)
        {
            columnas = max;
        }
        else if (max == 2)
        {
            // Conserva la disposición alrededor del punto de quiebre al redimensionar.
            var limite = AnchoColapso + (_dosColumnas switch
            {
                true => -tolerancia,
                false => tolerancia,
                null => 0,
            });
            _dosColumnas = ancho >= limite;
            columnas = _dosColumnas.Value ? 2 : 1;
        }
        else
        {
            columnas = ancho < AnchoColapso
                ? 1
                : Math.Clamp((int)((ancho + ColumnSpacing) / (Math.Max(1, AnchoMinimoColumna) + ColumnSpacing)), 1, max);
        }

        var visibles = Children.Where(c => c.IsVisible).ToArray();
        foreach (var oculto in Children.Where(c => !c.IsVisible))
        {
            SetRow(oculto, 0);
            SetColumn(oculto, 0);
        }

        columnas = Math.Min(columnas, Math.Max(1, visibles.Length));
        var filas = (int)Math.Ceiling(visibles.Length / (double)columnas);
        if (ColumnDefinitions.Count != columnas)
        {
            ColumnDefinitions = new ColumnDefinitions(string.Join(",", Enumerable.Repeat("*", columnas)));
        }

        if (RowDefinitions.Count != filas)
        {
            var nuevasFilas = new RowDefinitions();
            for (var i = 0; i < filas; i++)
            {
                nuevasFilas.Add(new RowDefinition(GridLength.Auto));
            }

            RowDefinitions = nuevasFilas;
        }

        for (var i = 0; i < visibles.Length; i++)
        {
            SetRow(visibles[i], i / columnas);
            SetColumn(visibles[i], i % columnas);
            SetColumnSpan(visibles[i], 1);
        }
    }
}
