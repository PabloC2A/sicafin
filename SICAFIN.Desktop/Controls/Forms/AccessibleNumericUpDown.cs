using System;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Styling;

namespace SICAFIN.Desktop.Controls.Forms;

/// <summary>
/// Avalonia 12.0.4 emite Decimal en eventos UIA, que Win32 no puede serializar.
/// Conserva el patrón de rango y publica sus valores como Double, según UIA.
/// Los importes y sus bindings siguen trabajando con Decimal.
/// </summary>
public sealed class AccessibleNumericUpDown : NumericUpDown
{
    protected override Type StyleKeyOverride => typeof(NumericUpDown);
    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        // El editor vive dentro del contenido del ButtonSpinner. Marcar la parte
        // nativa permite aplicar estilos sin depender de sus ancestros visuales.
        e.NameScope.Find<TextBox>("PART_TextBox")?.Classes.Add("numeric-editor");
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new DecimalRangePeer(this);

    private sealed class DecimalRangePeer : ControlAutomationPeer, IRangeValueProvider
    {
        private readonly AccessibleNumericUpDown _input;
        public DecimalRangePeer(AccessibleNumericUpDown input) : base(input)
        {
            _input = input;
            input.PropertyChanged += PublishRangeChange;
        }

        public bool IsReadOnly => _input.IsReadOnly;
        public double Minimum => (double)_input.Minimum;
        public double Maximum => (double)_input.Maximum;
        public double Value => (double)(_input.Value ?? Math.Clamp(0m, _input.Minimum, _input.Maximum));
        public double SmallChange => (double)_input.Increment;
        public double LargeChange => SmallChange;
        public void SetValue(double value)
        {
            if (!double.IsFinite(value) || value < Minimum || value > Maximum)
                throw new ArgumentOutOfRangeException(nameof(value));
            if (IsReadOnly || !_input.IsEffectivelyEnabled)
                throw new InvalidOperationException("El campo no permite edición.");
            _input.Value = (decimal)value;
        }

        protected override string GetClassNameCore() => nameof(NumericUpDown);
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Spinner;

        private void PublishRangeChange(object? sender, AvaloniaPropertyChangedEventArgs change)
        {
            var property = change.Property == ValueProperty ? RangeValuePatternIdentifiers.ValueProperty
                : change.Property == MinimumProperty ? RangeValuePatternIdentifiers.MinimumProperty
                : change.Property == MaximumProperty ? RangeValuePatternIdentifiers.MaximumProperty : null;
            if (property is not null)
                RaisePropertyChangedEvent(property, ToRangeValue(change.OldValue), ToRangeValue(change.NewValue));
            else if (change.Property == IsReadOnlyProperty)
                RaisePropertyChangedEvent(RangeValuePatternIdentifiers.IsReadOnlyProperty, change.OldValue, change.NewValue);
        }

        private double ToRangeValue(object? value) => value is decimal amount
            ? (double)amount : (double)Math.Clamp(0m, _input.Minimum, _input.Maximum);
    }
}
