using Avalonia;
using Avalonia.Controls;

namespace SICAFIN.Desktop.Controls.Tables;

public sealed partial class EntityListRow : UserControl
{
    public static readonly StyledProperty<bool> IsSelectedProperty =
        AvaloniaProperty.Register<EntityListRow, bool>(nameof(IsSelected));

    public bool IsSelected
    {
        get => GetValue(IsSelectedProperty);
        set => SetValue(IsSelectedProperty, value);
    }

    public static readonly StyledProperty<string?> InicialesProperty =
        AvaloniaProperty.Register<EntityListRow, string?>(nameof(Iniciales));

    public static readonly StyledProperty<string?> NombreProperty =
        AvaloniaProperty.Register<EntityListRow, string?>(nameof(Nombre));

    public static readonly StyledProperty<string?> MetaProperty =
        AvaloniaProperty.Register<EntityListRow, string?>(nameof(Meta));

    public static readonly StyledProperty<object?> ColumnasProperty =
        AvaloniaProperty.Register<EntityListRow, object?>(nameof(Columnas));

    public static readonly StyledProperty<string?> EstadoTextoProperty =
        AvaloniaProperty.Register<EntityListRow, string?>(nameof(EstadoTexto));

    public static readonly StyledProperty<string?> EstadoKindProperty =
        AvaloniaProperty.Register<EntityListRow, string?>(nameof(EstadoKind));

    public string? Iniciales
    {
        get => GetValue(InicialesProperty);
        set => SetValue(InicialesProperty, value);
    }

    public string? Nombre
    {
        get => GetValue(NombreProperty);
        set => SetValue(NombreProperty, value);
    }

    public string? Meta
    {
        get => GetValue(MetaProperty);
        set => SetValue(MetaProperty, value);
    }

    public object? Columnas
    {
        get => GetValue(ColumnasProperty);
        set => SetValue(ColumnasProperty, value);
    }

    public string? EstadoTexto
    {
        get => GetValue(EstadoTextoProperty);
        set => SetValue(EstadoTextoProperty, value);
    }

    public string? EstadoKind
    {
        get => GetValue(EstadoKindProperty);
        set => SetValue(EstadoKindProperty, value);
    }

    public EntityListRow()
    {
        InitializeComponent();
    }
}
