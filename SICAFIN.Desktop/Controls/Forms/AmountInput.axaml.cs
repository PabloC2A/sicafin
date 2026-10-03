using Avalonia;
using Avalonia.Controls;

namespace SICAFIN.Desktop.Controls.Forms;

/// <summary>
/// Entrada monetaria (equivale a shared/input-amount de Mifos).
/// Usa decimal puro, formato uniforme y paleta SICAFIN.
/// </summary>
public sealed partial class AmountInput : UserControl
{
    public static readonly StyledProperty<string> HelpTextProperty =
        AvaloniaProperty.Register<AmountInput, string>(nameof(HelpText), string.Empty);
    public static readonly StyledProperty<bool> IsRequiredProperty =
        AvaloniaProperty.Register<AmountInput, bool>(nameof(IsRequired), false);
    public string HelpText { get => GetValue(HelpTextProperty); set => SetValue(HelpTextProperty, value); }
    public bool IsRequired { get => GetValue(IsRequiredProperty); set => SetValue(IsRequiredProperty, value); }

    public static readonly StyledProperty<string> LabelProperty =
        AvaloniaProperty.Register<AmountInput, string>(nameof(Label), "Monto");

    public static readonly StyledProperty<decimal?> AmountProperty =
        AvaloniaProperty.Register<AmountInput, decimal?>(nameof(Amount));

    public static readonly StyledProperty<decimal> MinimumProperty =
        AvaloniaProperty.Register<AmountInput, decimal>(nameof(Minimum), 0m);

    public static readonly StyledProperty<decimal> MaximumProperty =
        AvaloniaProperty.Register<AmountInput, decimal>(nameof(Maximum), 999999999.99m);

    public static readonly StyledProperty<string> FormatStringProperty =
        AvaloniaProperty.Register<AmountInput, string>(nameof(FormatString), "N2");

    public static readonly StyledProperty<string> SymbolProperty =
        AvaloniaProperty.Register<AmountInput, string>(nameof(Symbol), "$");

    public static readonly StyledProperty<string> WatermarkProperty =
        AvaloniaProperty.Register<AmountInput, string>(nameof(Watermark), "0.00");

    public static readonly StyledProperty<bool> IsReadOnlyProperty =
        AvaloniaProperty.Register<AmountInput, bool>(nameof(IsReadOnly), false);

    public string Label
    {
        get => GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    public decimal? Amount
    {
        get => GetValue(AmountProperty);
        set => SetValue(AmountProperty, value);
    }

    public decimal Minimum
    {
        get => GetValue(MinimumProperty);
        set => SetValue(MinimumProperty, value);
    }

    public decimal Maximum
    {
        get => GetValue(MaximumProperty);
        set => SetValue(MaximumProperty, value);
    }

    public string FormatString
    {
        get => GetValue(FormatStringProperty);
        set => SetValue(FormatStringProperty, value);
    }

    public string Symbol
    {
        get => GetValue(SymbolProperty);
        set => SetValue(SymbolProperty, value);
    }

    public string Watermark
    {
        get => GetValue(WatermarkProperty);
        set => SetValue(WatermarkProperty, value);
    }

    public bool IsReadOnly
    {
        get => GetValue(IsReadOnlyProperty);
        set => SetValue(IsReadOnlyProperty, value);
    }

    public AmountInput()
    {
        InitializeComponent();
        UpdateLabelVisibility();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == LabelProperty || change.Property == HelpTextProperty || change.Property == IsRequiredProperty)
        {
            UpdateLabelVisibility();
        }
        else if (change.Property == DataValidationErrors.HasErrorsProperty || change.Property == DataValidationErrors.ErrorsProperty)
        {
            // Los errores caen en este UserControl (dueño del binding a la VM):
            // se reenvían al input interno para que su template nativo pinte
            // borde + mensaje vía DataValidationErrors (igual que :error).
            var input = this.FindControl<NumericUpDown>("NumeroInterno");
            if (input is not null)
            {
                DataValidationErrors.SetErrors(input, DataValidationErrors.GetErrors(this));
            }
        }
    }

    private void UpdateLabelVisibility()
    {
        var help = this.FindControl<TextBlock>("HelpTextBlock");
        if (help is not null) help.IsVisible = !string.IsNullOrWhiteSpace(HelpText);
        var label = this.FindControl<TextBlock>("LabelText");
        if (label is not null)
        {
            label.IsVisible = !string.IsNullOrWhiteSpace(Label);
            label.Text = IsRequired && !Label.TrimEnd().EndsWith('*') ? Label + " *" : Label;
        }
    }
}
