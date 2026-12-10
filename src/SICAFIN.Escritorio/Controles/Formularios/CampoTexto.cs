using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Media;

namespace SICAFIN.Escritorio.Controles.Formularios;

/// <summary>Campo de texto con etiqueta, ayuda opcional, validación y enlace bidireccional.</summary>
public sealed class CampoTexto : StackPanel
{
    /// <summary>Etiqueta visible sobre el campo.</summary>
    public static readonly StyledProperty<string?> EtiquetaProperty =
        AvaloniaProperty.Register<CampoTexto, string?>(nameof(Etiqueta));

    /// <summary>Texto capturado.</summary>
    public static readonly StyledProperty<string?> TextoProperty =
        AvaloniaProperty.Register<CampoTexto, string?>(
            nameof(Texto),
            defaultBindingMode: BindingMode.TwoWay,
            enableDataValidation: true);

    /// <summary>Ayuda breve bajo el campo.</summary>
    public static readonly StyledProperty<string?> AyudaProperty =
        AvaloniaProperty.Register<CampoTexto, string?>(nameof(Ayuda));

    /// <summary>Texto de ejemplo cuando el campo está vacío.</summary>
    public static readonly StyledProperty<string?> MarcadorProperty =
        AvaloniaProperty.Register<CampoTexto, string?>(nameof(Marcador));

    /// <summary>Permite varias líneas.</summary>
    public static readonly StyledProperty<bool> MultilineaProperty =
        AvaloniaProperty.Register<CampoTexto, bool>(nameof(Multilinea));

    /// <summary>Longitud máxima permitida.</summary>
    public static readonly StyledProperty<int> LongitudMaximaProperty =
        AvaloniaProperty.Register<CampoTexto, int>(nameof(LongitudMaxima), 0);

    private readonly TextBlock _etiqueta = new();
    private readonly TextBox _entrada = new();
    private readonly TextBlock _ayuda = new();

    /// <summary>Inicializa el campo.</summary>
    public CampoTexto()
    {
        Spacing = 4;
        _etiqueta.Classes.Add("etiqueta-campo");
        _etiqueta.TextWrapping = TextWrapping.Wrap;
        _ayuda.Classes.Add("ayuda-campo");
        _ayuda.TextWrapping = TextWrapping.Wrap;
        _ayuda.IsVisible = false;
        AutomationProperties.SetLabeledBy(_entrada, _etiqueta);
        Children.Add(_etiqueta);
        Children.Add(_entrada);
        Children.Add(_ayuda);
        _entrada.TextChanged += (_, _) =>
        {
            if (Texto != _entrada.Text)
            {
                SetCurrentValue(TextoProperty, _entrada.Text);
            }
        };
    }

    /// <inheritdoc cref="EtiquetaProperty"/>
    public string? Etiqueta
    {
        get => GetValue(EtiquetaProperty);
        set => SetValue(EtiquetaProperty, value);
    }

    /// <inheritdoc cref="TextoProperty"/>
    public string? Texto
    {
        get => GetValue(TextoProperty);
        set => SetValue(TextoProperty, value);
    }

    /// <inheritdoc cref="AyudaProperty"/>
    public string? Ayuda
    {
        get => GetValue(AyudaProperty);
        set => SetValue(AyudaProperty, value);
    }

    /// <inheritdoc cref="MarcadorProperty"/>
    public string? Marcador
    {
        get => GetValue(MarcadorProperty);
        set => SetValue(MarcadorProperty, value);
    }

    /// <inheritdoc cref="MultilineaProperty"/>
    public bool Multilinea
    {
        get => GetValue(MultilineaProperty);
        set => SetValue(MultilineaProperty, value);
    }

    /// <inheritdoc cref="LongitudMaximaProperty"/>
    public int LongitudMaxima
    {
        get => GetValue(LongitudMaximaProperty);
        set => SetValue(LongitudMaximaProperty, value);
    }

    /// <inheritdoc />
    protected override void UpdateDataValidation(AvaloniaProperty property, BindingValueType state, Exception? error)
    {
        base.UpdateDataValidation(property, state, error);
        if (property == TextoProperty)
        {
            DataValidationErrors.SetError(_entrada, error);
        }
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == EtiquetaProperty)
        {
            _etiqueta.Text = Etiqueta;
            _etiqueta.IsVisible = !string.IsNullOrEmpty(Etiqueta);
            AutomationProperties.SetName(_entrada, Etiqueta?.TrimEnd('*', ' ') ?? string.Empty);
        }
        else if (change.Property == TextoProperty)
        {
            if (_entrada.Text != Texto)
            {
                _entrada.Text = Texto;
            }
        }
        else if (change.Property == AyudaProperty)
        {
            _ayuda.Text = Ayuda;
            _ayuda.IsVisible = !string.IsNullOrEmpty(Ayuda);
            AutomationProperties.SetHelpText(_entrada, Ayuda ?? string.Empty);
        }
        else if (change.Property == MarcadorProperty)
        {
            _entrada.PlaceholderText = Marcador;
        }
        else if (change.Property == MultilineaProperty)
        {
            _entrada.AcceptsReturn = Multilinea;
            _entrada.TextWrapping = Multilinea ? TextWrapping.Wrap : TextWrapping.NoWrap;
            if (Multilinea)
            {
                _entrada.MinHeight = 84;
            }
            else
            {
                _entrada.ClearValue(MinHeightProperty);
            }
        }
        else if (change.Property == LongitudMaximaProperty)
        {
            _entrada.MaxLength = LongitudMaxima;
        }
    }
}
