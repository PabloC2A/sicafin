using System;
using Avalonia;
using Avalonia.Controls;

namespace SICAFIN.Desktop.Controls.Forms;

/// <summary>
/// Selector de fecha con formato EC (equivale a shared/datetime-picker-stub).
/// </summary>
public sealed partial class DateField : UserControl
{
    public static readonly StyledProperty<string> LabelProperty =
        AvaloniaProperty.Register<DateField, string>(nameof(Label), "Fecha");

    public static readonly StyledProperty<DateTime?> SelectedDateProperty =
        AvaloniaProperty.Register<DateField, DateTime?>(nameof(SelectedDate));

    public static readonly StyledProperty<string> WatermarkProperty =
        AvaloniaProperty.Register<DateField, string>(nameof(Watermark), "dd/mm/aaaa");

    public static readonly StyledProperty<bool> IsEditableProperty =
        AvaloniaProperty.Register<DateField, bool>(nameof(IsEditable), true);

    /// <summary>Límite inferior seleccionable (null = sin límite).</summary>
    public static readonly StyledProperty<DateTime?> MinDateProperty =
        AvaloniaProperty.Register<DateField, DateTime?>(nameof(MinDate));

    /// <summary>Límite superior seleccionable (null = sin límite).</summary>
    public static readonly StyledProperty<DateTime?> MaxDateProperty =
        AvaloniaProperty.Register<DateField, DateTime?>(nameof(MaxDate));

    public string Label
    {
        get => GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    public DateTime? SelectedDate
    {
        get => GetValue(SelectedDateProperty);
        set => SetValue(SelectedDateProperty, value);
    }

    public string Watermark
    {
        get => GetValue(WatermarkProperty);
        set => SetValue(WatermarkProperty, value);
    }

    public bool IsEditable
    {
        get => GetValue(IsEditableProperty);
        set => SetValue(IsEditableProperty, value);
    }

    public DateTime? MinDate
    {
        get => GetValue(MinDateProperty);
        set => SetValue(MinDateProperty, value);
    }

    public DateTime? MaxDate
    {
        get => GetValue(MaxDateProperty);
        set => SetValue(MaxDateProperty, value);
    }

    public DateField()
    {
        InitializeComponent();
        UpdateLabelVisibility();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == LabelProperty)
        {
            UpdateLabelVisibility();
        }
        else if (change.Property == DataValidationErrors.HasErrorsProperty)
        {
            // Los errores caen en este UserControl (dueño del binding a la VM):
            // se reenvían al input interno para que su template nativo pinte
            // borde + mensaje vía DataValidationErrors (igual que :error).
            var input = this.FindControl<CalendarDatePicker>("CalendarioInterno");
            if (input is not null)
            {
                DataValidationErrors.SetErrors(input, DataValidationErrors.GetErrors(this));
            }
        }
    }

    private void UpdateLabelVisibility()
    {
        var label = this.FindControl<TextBlock>("LabelText");
        if (label is not null)
        {
            label.IsVisible = !string.IsNullOrWhiteSpace(Label);
        }
    }
}
