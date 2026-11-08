using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using System.Linq;

namespace SICAFIN.Desktop.Controls.Forms;

/// <summary>
/// Selector de fecha con formato EC (equivale a shared/datetime-picker-stub).
/// </summary>
public sealed partial class DateField : UserControl
{
    public static readonly StyledProperty<string> HelpTextProperty =
        AvaloniaProperty.Register<DateField, string>(nameof(HelpText), string.Empty);
    public static readonly StyledProperty<bool> IsRequiredProperty =
        AvaloniaProperty.Register<DateField, bool>(nameof(IsRequired), false);
    public static readonly StyledProperty<bool> FechaInvalidaProperty =
        AvaloniaProperty.Register<DateField, bool>(nameof(FechaInvalida), defaultBindingMode: Avalonia.Data.BindingMode.TwoWay);
    public bool FechaInvalida { get => GetValue(FechaInvalidaProperty); set => SetValue(FechaInvalidaProperty, value); }
    public static readonly StyledProperty<bool> MostrarErrorFechaProperty = AvaloniaProperty.Register<DateField, bool>(nameof(MostrarErrorFecha));
    public bool MostrarErrorFecha { get => GetValue(MostrarErrorFechaProperty); private set => SetValue(MostrarErrorFechaProperty, value); }
    private bool _editandoFecha;
    public static readonly StyledProperty<int> ReinicioVersionProperty =
        AvaloniaProperty.Register<DateField, int>(nameof(ReinicioVersion));
    public int ReinicioVersion { get => GetValue(ReinicioVersionProperty); set => SetValue(ReinicioVersionProperty, value); }
    public string HelpText { get => GetValue(HelpTextProperty); set => SetValue(HelpTextProperty, value); }
    public bool IsRequired { get => GetValue(IsRequiredProperty); set => SetValue(IsRequiredProperty, value); }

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
        AddHandler(Avalonia.Input.InputElement.GotFocusEvent, (_, _) => { _editandoFecha = true; MostrarErrorFecha = false; });
        AddHandler(Avalonia.Input.InputElement.LostFocusEvent, (_, _) => { _editandoFecha = false; MostrarErrorFecha = FechaInvalida; });
        if (this.FindControl<CalendarDatePicker>("CalendarioInterno") is { } selector)
            selector.PropertyChanged += (_, cambio) =>
            {
                if (cambio.Property == EntradaFechaAutomatica.MensajeErrorProperty)
                {
                    SetCurrentValue(FechaInvalidaProperty, !string.IsNullOrEmpty(EntradaFechaAutomatica.GetMensajeError(selector)));
                    MostrarErrorFecha = FechaInvalida && !_editandoFecha;
                }
            };
        UpdateLabelVisibility();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ReinicioVersionProperty && this.FindControl<CalendarDatePicker>("CalendarioInterno") is { } calendario)
        {
            calendario.SetCurrentValue(CalendarDatePicker.SelectedDateProperty, null);
            calendario.SetCurrentValue(CalendarDatePicker.TextProperty, string.Empty);
            var entrada = calendario.GetVisualDescendants().OfType<TextBox>().FirstOrDefault();
            entrada?.SetCurrentValue(TextBox.TextProperty, string.Empty);
            EntradaFechaAutomatica.SetMensajeError(calendario, null);
        }
        if (change.Property == LabelProperty || change.Property == HelpTextProperty || change.Property == IsRequiredProperty)
        {
            UpdateLabelVisibility();
        }
        else if (change.Property == DataValidationErrors.HasErrorsProperty || change.Property == DataValidationErrors.ErrorsProperty)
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
        => PresentacionEtiquetaCampo.Actualizar(this, Label, HelpText, IsRequired);
}
