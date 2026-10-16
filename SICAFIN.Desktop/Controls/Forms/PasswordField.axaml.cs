using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Material.Icons;
using Material.Icons.Avalonia;

namespace SICAFIN.Desktop.Controls.Forms;

/// <summary>Un solo campo de contraseña: alterna el enmascarado sin sustituir el input.</summary>
public sealed partial class PasswordField : UserControl
{
    private static readonly TimeSpan TiempoMaximoVisible = TimeSpan.FromSeconds(10);
    private readonly DispatcherTimer temporizadorOcultamiento;

    public static readonly StyledProperty<string> TextProperty = AvaloniaProperty.Register<PasswordField, string>(nameof(Text), string.Empty, defaultBindingMode: BindingMode.TwoWay, enableDataValidation: true);
    public static readonly StyledProperty<string> LabelProperty = AvaloniaProperty.Register<PasswordField, string>(nameof(Label), "Contraseña");
    public static readonly StyledProperty<string> WatermarkProperty = AvaloniaProperty.Register<PasswordField, string>(nameof(Watermark), "Escribe tu contraseña");
    public static readonly StyledProperty<bool> IsRevealedProperty = AvaloniaProperty.Register<PasswordField, bool>(nameof(IsRevealed), defaultBindingMode: BindingMode.TwoWay);
    public static readonly StyledProperty<int> MaxLengthProperty = AvaloniaProperty.Register<PasswordField, int>(nameof(MaxLength), 128);
    public string Text { get => GetValue(TextProperty); set => SetValue(TextProperty, value); }
    public string Label { get => GetValue(LabelProperty); set => SetValue(LabelProperty, value); }
    public string Watermark { get => GetValue(WatermarkProperty); set => SetValue(WatermarkProperty, value); }
    public bool IsRevealed { get => GetValue(IsRevealedProperty); set => SetValue(IsRevealedProperty, value); }
    public int MaxLength { get => GetValue(MaxLengthProperty); set => SetValue(MaxLengthProperty, value); }

    public PasswordField()
    {
        InitializeComponent();
        temporizadorOcultamiento = new DispatcherTimer { Interval = TiempoMaximoVisible };
        temporizadorOcultamiento.Tick += (_, _) => IsRevealed = false;
        ActualizarVisibilidad();
    }

    private void AlAlternarVisibilidad(object? sender, RoutedEventArgs e) => IsRevealed = !IsRevealed;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == TextProperty)
        {
            if (string.IsNullOrEmpty(Text)) IsRevealed = false;
            else if (IsRevealed) ActualizarVisibilidad();
        }
        if (change.Property == IsRevealedProperty || change.Property == LabelProperty) ActualizarVisibilidad();
        if (change.Property == DataValidationErrors.HasErrorsProperty || change.Property == DataValidationErrors.ErrorsProperty)
            if (this.FindControl<TextBox>("PasswordInput") is { } input)
                DataValidationErrors.SetErrors(input, DataValidationErrors.GetErrors(this));
    }

    protected override void UpdateDataValidation(AvaloniaProperty property, BindingValueType state, Exception? error)
    {
        base.UpdateDataValidation(property, state, error);
        if (property == TextProperty) DataValidationErrors.SetError(this, error);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        temporizadorOcultamiento.Stop();
        IsRevealed = false;
        base.OnDetachedFromVisualTree(e);
    }

    public void FocusInput() => this.FindControl<TextBox>("PasswordInput")?.Focus();

    private void ActualizarVisibilidad()
    {
        temporizadorOcultamiento.Stop();
        if (IsRevealed && !string.IsNullOrEmpty(Text))
        {
            temporizadorOcultamiento.Start();
        }

        if (this.FindControl<TextBox>("PasswordInput") is { } input)
        {
            var posicion = input.CaretIndex;
            var inicio = input.SelectionStart;
            var fin = input.SelectionEnd;
            input.PasswordChar = IsRevealed ? '\0' : '•';
            input.CaretIndex = posicion;
            input.SelectionStart = inicio;
            input.SelectionEnd = fin;
        }
        if (this.FindControl<Button>("RevealButton") is { } boton)
        {
            var texto = (IsRevealed ? "Ocultar " : "Mostrar ") + Label.ToLowerInvariant();
            Avalonia.Automation.AutomationProperties.SetName(boton, texto);
            ToolTip.SetTip(boton, texto);
        }
        if (this.FindControl<MaterialIcon>("RevealIcon") is { } icono)
            icono.Kind = IsRevealed ? MaterialIconKind.EyeOffOutline : MaterialIconKind.EyeOutline;
    }
}
