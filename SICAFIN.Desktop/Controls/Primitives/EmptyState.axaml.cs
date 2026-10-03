using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Material.Icons;

namespace SICAFIN.Desktop.Controls.Primitives;

public sealed partial class EmptyState : UserControl
{
    public static readonly StyledProperty<MaterialIconKind> IconKindProperty =
        AvaloniaProperty.Register<EmptyState, MaterialIconKind>(nameof(IconKind), MaterialIconKind.InboxOutline);

    public static readonly StyledProperty<string> TitleProperty =
        AvaloniaProperty.Register<EmptyState, string>(nameof(Title), "Sin registros");

    public static readonly StyledProperty<string> MessageProperty =
        AvaloniaProperty.Register<EmptyState, string>(nameof(Message), "No hay datos para mostrar con los filtros actuales.");

    public static readonly StyledProperty<string> ActionTextProperty =
        AvaloniaProperty.Register<EmptyState, string>(nameof(ActionText), string.Empty);

    public static readonly StyledProperty<ICommand?> ActionCommandProperty =
        AvaloniaProperty.Register<EmptyState, ICommand?>(nameof(ActionCommand));

    public static readonly StyledProperty<object?> ActionCommandParameterProperty =
        AvaloniaProperty.Register<EmptyState, object?>(nameof(ActionCommandParameter));

    public static readonly StyledProperty<bool> ShowActionProperty =
        AvaloniaProperty.Register<EmptyState, bool>(nameof(ShowAction), true);

    public MaterialIconKind IconKind
    {
        get => GetValue(IconKindProperty);
        set => SetValue(IconKindProperty, value);
    }

    public string Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public string Message
    {
        get => GetValue(MessageProperty);
        set => SetValue(MessageProperty, value);
    }

    public string ActionText
    {
        get => GetValue(ActionTextProperty);
        set => SetValue(ActionTextProperty, value);
    }

    public ICommand? ActionCommand
    {
        get => GetValue(ActionCommandProperty);
        set => SetValue(ActionCommandProperty, value);
    }

    public object? ActionCommandParameter
    {
        get => GetValue(ActionCommandParameterProperty);
        set => SetValue(ActionCommandParameterProperty, value);
    }

    public bool ShowAction
    {
        get => GetValue(ShowActionProperty);
        set => SetValue(ShowActionProperty, value);
    }

    public EmptyState()
    {
        InitializeComponent();
        UpdateActionVisibility();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ShowActionProperty || change.Property == ActionTextProperty || change.Property == ActionCommandProperty)
        {
            UpdateActionVisibility();
        }
    }

    private void UpdateActionVisibility()
    {
        var button = this.FindControl<Button>("ActionButton");
        if (button is not null)
        {
            button.IsVisible = ShowAction && ActionCommand is not null && !string.IsNullOrWhiteSpace(ActionText);
        }
    }
}
