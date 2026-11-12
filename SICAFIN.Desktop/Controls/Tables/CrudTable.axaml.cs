using Avalonia;
using Avalonia.Controls;
using System.Windows.Input;

namespace SICAFIN.Desktop.Controls.Tables;

/// <summary>
/// Sección CRUD de catálogos en un solo lugar: botón Nuevo (Plus 16,
/// secondary, izquierda) + StandardTable con slots de encabezado y filas.
/// El botón se oculta cuando no hay <see cref="NuevoCommand"/>.
/// Cambiar aquí aplica a las 9 tablas de Productos y Catálogos.
/// </summary>
public sealed partial class CrudTable : UserControl
{
    public static readonly StyledProperty<double> ContentMinWidthProperty =
        AvaloniaProperty.Register<CrudTable, double>(nameof(ContentMinWidth));
    public double ContentMinWidth
    {
        get => GetValue(ContentMinWidthProperty);
        set => SetValue(ContentMinWidthProperty, value);
    }
    public static readonly StyledProperty<string> NuevoTextoProperty =
        AvaloniaProperty.Register<CrudTable, string>(nameof(NuevoTexto), string.Empty);

    public static readonly StyledProperty<ICommand?> NuevoCommandProperty =
        AvaloniaProperty.Register<CrudTable, ICommand?>(nameof(NuevoCommand));

    public static readonly StyledProperty<object?> TableHeaderProperty =
        AvaloniaProperty.Register<CrudTable, object?>(nameof(TableHeader));

    public static readonly StyledProperty<object?> TableRowsProperty =
        AvaloniaProperty.Register<CrudTable, object?>(nameof(TableRows));

    public static readonly StyledProperty<Control?> TableFooterProperty =
        AvaloniaProperty.Register<CrudTable, Control?>(nameof(TableFooter));

    public string NuevoTexto
    {
        get => GetValue(NuevoTextoProperty);
        set => SetValue(NuevoTextoProperty, value);
    }

    public ICommand? NuevoCommand
    {
        get => GetValue(NuevoCommandProperty);
        set => SetValue(NuevoCommandProperty, value);
    }

    public object? TableHeader
    {
        get => GetValue(TableHeaderProperty);
        set => SetValue(TableHeaderProperty, value);
    }

    public object? TableRows
    {
        get => GetValue(TableRowsProperty);
        set => SetValue(TableRowsProperty, value);
    }

    public Control? TableFooter
    {
        get => GetValue(TableFooterProperty);
        set => SetValue(TableFooterProperty, value);
    }

    public CrudTable()
    {
        InitializeComponent();
        UpdateNuevoVisibility();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == NuevoCommandProperty)
        {
            UpdateNuevoVisibility();
        }
    }

    private void UpdateNuevoVisibility()
    {
        var boton = this.FindControl<Button>("NuevoButton");
        if (boton is not null)
        {
            boton.IsVisible = NuevoCommand is not null;
        }
    }
}
