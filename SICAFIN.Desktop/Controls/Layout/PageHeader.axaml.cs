using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Material.Icons;

namespace SICAFIN.Desktop.Controls.Layout;

/// <summary>
/// Encabezado de página (equivale a toolbar + breadcrumb de Mifos).
/// Título + subtítulo a la izquierda, acciones a la derecha.
/// </summary>
public sealed partial class PageHeader : UserControl
{
    public static readonly StyledProperty<string> TitleProperty =
        AvaloniaProperty.Register<PageHeader, string>(nameof(Title), string.Empty);

    public static readonly StyledProperty<string> BreadcrumbProperty =
        AvaloniaProperty.Register<PageHeader, string>(nameof(Breadcrumb), string.Empty);

    public static readonly StyledProperty<string> SubtitleProperty =
        AvaloniaProperty.Register<PageHeader, string>(nameof(Subtitle), string.Empty);

    public static readonly StyledProperty<string> PrimaryActionTextProperty =
        AvaloniaProperty.Register<PageHeader, string>(nameof(PrimaryActionText), string.Empty);

    public static readonly StyledProperty<ICommand?> PrimaryActionCommandProperty =
        AvaloniaProperty.Register<PageHeader, ICommand?>(nameof(PrimaryActionCommand));

    public static readonly StyledProperty<object?> PrimaryActionParameterProperty =
        AvaloniaProperty.Register<PageHeader, object?>(nameof(PrimaryActionParameter));

    public static readonly StyledProperty<MaterialIconKind> PrimaryIconKindProperty =
        AvaloniaProperty.Register<PageHeader, MaterialIconKind>(nameof(PrimaryIconKind), MaterialIconKind.Plus);

    public static readonly StyledProperty<bool> ShowPrimaryActionProperty =
        AvaloniaProperty.Register<PageHeader, bool>(nameof(ShowPrimaryAction), true);

    public static readonly StyledProperty<string> SecondaryActionTextProperty =
        AvaloniaProperty.Register<PageHeader, string>(nameof(SecondaryActionText), string.Empty);

    public static readonly StyledProperty<ICommand?> SecondaryActionCommandProperty =
        AvaloniaProperty.Register<PageHeader, ICommand?>(nameof(SecondaryActionCommand));

    public static readonly StyledProperty<object?> SecondaryActionParameterProperty =
        AvaloniaProperty.Register<PageHeader, object?>(nameof(SecondaryActionParameter));

    public static readonly StyledProperty<MaterialIconKind> SecondaryIconKindProperty =
        AvaloniaProperty.Register<PageHeader, MaterialIconKind>(nameof(SecondaryIconKind), MaterialIconKind.Refresh);

    public static readonly StyledProperty<bool> ShowSecondaryActionProperty =
        AvaloniaProperty.Register<PageHeader, bool>(nameof(ShowSecondaryAction), false);

    public static readonly StyledProperty<object?> ExtraActionsProperty =
        AvaloniaProperty.Register<PageHeader, object?>(nameof(ExtraActions));

    public string Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    /// <summary>
    /// Ruta de ubicación (ej. "Inicio › Créditos › Cartera"). Vacío = se oculta.
    /// </summary>
    public string Breadcrumb
    {
        get => GetValue(BreadcrumbProperty);
        set => SetValue(BreadcrumbProperty, value);
    }

    public string Subtitle
    {
        get => GetValue(SubtitleProperty);
        set => SetValue(SubtitleProperty, value);
    }

    public string PrimaryActionText
    {
        get => GetValue(PrimaryActionTextProperty);
        set => SetValue(PrimaryActionTextProperty, value);
    }

    public ICommand? PrimaryActionCommand
    {
        get => GetValue(PrimaryActionCommandProperty);
        set => SetValue(PrimaryActionCommandProperty, value);
    }

    public object? PrimaryActionParameter
    {
        get => GetValue(PrimaryActionParameterProperty);
        set => SetValue(PrimaryActionParameterProperty, value);
    }

    public MaterialIconKind PrimaryIconKind
    {
        get => GetValue(PrimaryIconKindProperty);
        set => SetValue(PrimaryIconKindProperty, value);
    }

    public bool ShowPrimaryAction
    {
        get => GetValue(ShowPrimaryActionProperty);
        set => SetValue(ShowPrimaryActionProperty, value);
    }

    public string SecondaryActionText
    {
        get => GetValue(SecondaryActionTextProperty);
        set => SetValue(SecondaryActionTextProperty, value);
    }

    public ICommand? SecondaryActionCommand
    {
        get => GetValue(SecondaryActionCommandProperty);
        set => SetValue(SecondaryActionCommandProperty, value);
    }

    public object? SecondaryActionParameter
    {
        get => GetValue(SecondaryActionParameterProperty);
        set => SetValue(SecondaryActionParameterProperty, value);
    }

    public MaterialIconKind SecondaryIconKind
    {
        get => GetValue(SecondaryIconKindProperty);
        set => SetValue(SecondaryIconKindProperty, value);
    }

    public bool ShowSecondaryAction
    {
        get => GetValue(ShowSecondaryActionProperty);
        set => SetValue(ShowSecondaryActionProperty, value);
    }

    public object? ExtraActions
    {
        get => GetValue(ExtraActionsProperty);
        set => SetValue(ExtraActionsProperty, value);
    }

    public PageHeader()
    {
        InitializeComponent();
        UpdateVisibility();
    }

    private void UpdateHeaderLayout()
    {
        var layout = this.FindControl<Grid>("HeaderLayout");
        var actions = this.FindControl<WrapPanel>("HeaderActions");
        if (layout is null || actions is null) return;
        var compact = Bounds.Width > 0 && Bounds.Width < 720;
        if (layout.ColumnDefinitions.Count != (compact ? 1 : 2))
        {
            layout.ColumnDefinitions = new ColumnDefinitions(compact ? "*" : "*,Auto");
            layout.RowDefinitions = new RowDefinitions(compact ? "Auto,Auto" : "Auto");
            layout.RowSpacing = compact ? 12 : 0;
        }
        Grid.SetColumn(actions, compact ? 0 : 1);
        Grid.SetRow(actions, compact ? 1 : 0);
        actions.HorizontalAlignment = compact
            ? Avalonia.Layout.HorizontalAlignment.Left
            : Avalonia.Layout.HorizontalAlignment.Right;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == BreadcrumbCommandProperty) ActualizarEnlaces();
        if (change.Property == BoundsProperty) UpdateHeaderLayout();
        if (change.Property == ShowPrimaryActionProperty
            || change.Property == PrimaryActionTextProperty
            || change.Property == ShowSecondaryActionProperty
            || change.Property == SecondaryActionTextProperty
            || change.Property == SubtitleProperty
            || change.Property == BreadcrumbProperty)
        {
            UpdateVisibility();
        }
    }

    private void UpdateVisibility()
    {
        var primary = this.FindControl<Button>("PrimaryButton");
        if (primary is not null)
        {
            primary.IsVisible = ShowPrimaryAction && !string.IsNullOrWhiteSpace(PrimaryActionText);
        }

        var secondary = this.FindControl<Button>("SecondaryButton");
        if (secondary is not null)
        {
            secondary.IsVisible = ShowSecondaryAction && !string.IsNullOrWhiteSpace(SecondaryActionText);
        }

        var subtitle = this.FindControl<TextBlock>("SubtitleText");
        if (subtitle is not null)
        {
            subtitle.IsVisible = !string.IsNullOrWhiteSpace(Subtitle);
        }

        ActualizarEnlaces();
        var breadcrumb = this.FindControl<TextBlock>("BreadcrumbText");
        if (breadcrumb is not null)
        {
            breadcrumb.IsVisible = BreadcrumbCommand is null && !string.IsNullOrWhiteSpace(Breadcrumb);
        }
    }
}
