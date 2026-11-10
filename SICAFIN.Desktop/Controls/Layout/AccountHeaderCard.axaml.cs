using Avalonia;
using Avalonia.Controls;

namespace SICAFIN.Desktop.Controls.Layout;

/// <summary>
/// Cabecera de ficha (equivale a shared/account-header + external-identifier
/// + entity-name de Mifos). Avatar con iniciales, nombre, código, documento,
/// badge de estado y slot de acciones.
/// </summary>
public sealed partial class AccountHeaderCard : UserControl
{
    /// <summary>Distribución compacta para operaciones: estado a la derecha y datos en columnas.</summary>
    public static readonly StyledProperty<bool> CompactProperty =
        AvaloniaProperty.Register<AccountHeaderCard, bool>(nameof(Compact));

    public bool Compact
    {
        get => GetValue(CompactProperty);
        set => SetValue(CompactProperty, value);
    }

    public static readonly StyledProperty<string> DisplayNameProperty =
        AvaloniaProperty.Register<AccountHeaderCard, string>(nameof(DisplayName), string.Empty);

    public static readonly StyledProperty<string> AccountCodeProperty =
        AvaloniaProperty.Register<AccountHeaderCard, string>(nameof(AccountCode), string.Empty);

    public static readonly StyledProperty<string> AccountCodeLabelProperty =
        AvaloniaProperty.Register<AccountHeaderCard, string>(nameof(AccountCodeLabel), "N°");

    public static readonly StyledProperty<string> DocumentInfoProperty =
        AvaloniaProperty.Register<AccountHeaderCard, string>(nameof(DocumentInfo), string.Empty);

    public static readonly StyledProperty<string> InitialsProperty =
        AvaloniaProperty.Register<AccountHeaderCard, string>(nameof(Initials), "--");

    public static readonly StyledProperty<string> BadgeTextProperty =
        AvaloniaProperty.Register<AccountHeaderCard, string>(nameof(BadgeText), string.Empty);

    public static readonly StyledProperty<string> BadgeKindProperty =
        AvaloniaProperty.Register<AccountHeaderCard, string>(nameof(BadgeKind), "active");

    public static readonly StyledProperty<object?> ExtraInfoProperty =
        AvaloniaProperty.Register<AccountHeaderCard, object?>(nameof(ExtraInfo));

    public static readonly StyledProperty<object?> MenuProperty =
        AvaloniaProperty.Register<AccountHeaderCard, object?>(nameof(Menu));

    public static readonly StyledProperty<object?> ActionsProperty =
        AvaloniaProperty.Register<AccountHeaderCard, object?>(nameof(Actions));

    public string DisplayName
    {
        get => GetValue(DisplayNameProperty);
        set => SetValue(DisplayNameProperty, value);
    }

    public string AccountCode
    {
        get => GetValue(AccountCodeProperty);
        set => SetValue(AccountCodeProperty, value);
    }

    public string AccountCodeLabel
    {
        get => GetValue(AccountCodeLabelProperty);
        set => SetValue(AccountCodeLabelProperty, value);
    }

    public string DocumentInfo
    {
        get => GetValue(DocumentInfoProperty);
        set => SetValue(DocumentInfoProperty, value);
    }

    public string Initials
    {
        get => GetValue(InitialsProperty);
        set => SetValue(InitialsProperty, value);
    }

    public string BadgeText
    {
        get => GetValue(BadgeTextProperty);
        set => SetValue(BadgeTextProperty, value);
    }

    public string BadgeKind
    {
        get => GetValue(BadgeKindProperty);
        set => SetValue(BadgeKindProperty, value);
    }

    public object? ExtraInfo
    {
        get => GetValue(ExtraInfoProperty);
        set => SetValue(ExtraInfoProperty, value);
    }

    public object? Menu
    {
        get => GetValue(MenuProperty);
        set => SetValue(MenuProperty, value);
    }

    public object? Actions
    {
        get => GetValue(ActionsProperty);
        set => SetValue(ActionsProperty, value);
    }

    public AccountHeaderCard()
    {
        InitializeComponent();
    }
}
