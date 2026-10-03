using Avalonia;
using Avalonia.Controls;

namespace SICAFIN.Desktop.Controls.Primitives;

/// <summary>
/// Badge semántico reutilizable. Mapea <see cref="Kind"/> a las clases
/// definidas en Themes/Badges.axaml (paleta SICAFIN).
/// Kinds: active, inactive, pending, expired, cancelled, approved,
/// rejected, paid, success, warning, error, info.
/// </summary>
public sealed partial class StatusBadge : UserControl
{
    public static readonly StyledProperty<string> TextProperty =
        AvaloniaProperty.Register<StatusBadge, string>(nameof(Text), string.Empty);

    public static readonly StyledProperty<string> KindProperty =
        AvaloniaProperty.Register<StatusBadge, string>(nameof(Kind), "active");

    public string Text
    {
        get => GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public string Kind
    {
        get => GetValue(KindProperty);
        set => SetValue(KindProperty, value);
    }

    public StatusBadge()
    {
        InitializeComponent();
        UpdateBadgeClass();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == KindProperty)
        {
            UpdateBadgeClass();
        }
    }

    private void UpdateBadgeClass()
    {
        var border = this.FindControl<Border>("BadgeBorder");
        if (border is null)
        {
            return;
        }

        var mapped = Kind.Trim().ToLowerInvariant() switch
        {
            "active" or "approved" or "info" or "activa" or "activo" or "aprobado" => "badge badge-active",
            "paid" or "success" or "pagado" => "badge badge-paid",
            "pending" or "warning" or "solicitado" or "pendiente" => "badge badge-pending",
            "expired" or "rejected" or "error" or "rechazado" => "badge badge-rejected",
            "cancelled" or "inactive" or "cancelado" or "inactivo" or "cerrada" or "cerrado" or "retirado" => "badge badge-cancelled",
            "suspendido" => "badge badge-pending",
            _ => "badge badge-active",
        };

        border.Classes.Clear();
        foreach (var c in mapped.Split(' ', System.StringSplitOptions.RemoveEmptyEntries))
        {
            border.Classes.Add(c);
        }
    }
}
