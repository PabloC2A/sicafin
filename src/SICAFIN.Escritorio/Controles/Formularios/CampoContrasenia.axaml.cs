using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Material.Icons;
using Material.Icons.Avalonia;

namespace SICAFIN.Escritorio.Controles.Formularios;

/// <summary>Campo de contraseña con alternancia segura de visibilidad y ocultamiento automático.</summary>
public sealed partial class CampoContrasenia : UserControl
{
    private static readonly TimeSpan TiempoMaximoVisible = TimeSpan.FromSeconds(10);
    private readonly DispatcherTimer _temporizadorOcultamiento;

    /// <summary>Propiedad del texto capturado.</summary>
    public static readonly StyledProperty<string> TextoProperty =
        AvaloniaProperty.Register<CampoContrasenia, string>(
            nameof(Texto),
            string.Empty,
            defaultBindingMode: BindingMode.TwoWay,
            enableDataValidation: true);

    /// <summary>Propiedad de la etiqueta accesible del campo.</summary>
    public static readonly StyledProperty<string> EtiquetaProperty =
        AvaloniaProperty.Register<CampoContrasenia, string>(nameof(Etiqueta), "Contraseña");

    /// <summary>Propiedad del texto indicativo del campo vacío.</summary>
    public static readonly StyledProperty<string> MarcaDeAguaProperty =
        AvaloniaProperty.Register<CampoContrasenia, string>(nameof(MarcaDeAgua), "Ingrese su contraseña");

    /// <summary>Propiedad que indica si la contraseña se muestra en claro temporalmente.</summary>
    public static readonly StyledProperty<bool> ReveladaProperty =
        AvaloniaProperty.Register<CampoContrasenia, bool>(
            nameof(Revelada),
            defaultBindingMode: BindingMode.TwoWay);

    /// <summary>Propiedad de longitud máxima admitida.</summary>
    public static readonly StyledProperty<int> LongitudMaximaProperty =
        AvaloniaProperty.Register<CampoContrasenia, int>(nameof(LongitudMaxima), 128);

    /// <summary>Texto de la contraseña enlazada.</summary>
    public string Texto
    {
        get => GetValue(TextoProperty);
        set => SetValue(TextoProperty, value);
    }

    /// <summary>Nombre accesible asociado al campo.</summary>
    public string Etiqueta
    {
        get => GetValue(EtiquetaProperty);
        set => SetValue(EtiquetaProperty, value);
    }

    /// <summary>Texto indicativo cuando el campo está vacío.</summary>
    public string MarcaDeAgua
    {
        get => GetValue(MarcaDeAguaProperty);
        set => SetValue(MarcaDeAguaProperty, value);
    }

    /// <summary>Indica si el contenido es visible temporalmente.</summary>
    public bool Revelada
    {
        get => GetValue(ReveladaProperty);
        set => SetValue(ReveladaProperty, value);
    }

    /// <summary>Cantidad máxima de caracteres permitidos.</summary>
    public int LongitudMaxima
    {
        get => GetValue(LongitudMaximaProperty);
        set => SetValue(LongitudMaximaProperty, value);
    }

    /// <summary>Inicializa el campo protegido y configura el temporizador de ocultamiento.</summary>
    public CampoContrasenia()
    {
        InitializeComponent();
        _temporizadorOcultamiento = new DispatcherTimer { Interval = TiempoMaximoVisible };
        _temporizadorOcultamiento.Tick += (_, _) => Revelada = false;
        ActualizarVisibilidad();
    }

    private void AlAlternarVisibilidad(object? sender, RoutedEventArgs e) => Revelada = !Revelada;

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == TextoProperty)
        {
            if (string.IsNullOrEmpty(Texto))
            {
                Revelada = false;
            }
            else if (Revelada)
            {
                ActualizarVisibilidad();
            }
        }

        if (change.Property == ReveladaProperty || change.Property == EtiquetaProperty)
        {
            ActualizarVisibilidad();
        }

        if ((change.Property == DataValidationErrors.HasErrorsProperty
             || change.Property == DataValidationErrors.ErrorsProperty)
            && this.FindControl<TextBox>("EntradaContrasenia") is { } entrada)
        {
            DataValidationErrors.SetErrors(entrada, DataValidationErrors.GetErrors(this));
        }
    }

    /// <inheritdoc />
    protected override void UpdateDataValidation(AvaloniaProperty property, BindingValueType state, Exception? error)
    {
        base.UpdateDataValidation(property, state, error);
        if (property == TextoProperty)
        {
            DataValidationErrors.SetError(this, error);
        }
    }

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _temporizadorOcultamiento.Stop();
        Revelada = false;
        base.OnDetachedFromVisualTree(e);
    }

    /// <summary>Mueve el foco al cuadro interno de entrada.</summary>
    public void EnfocarEntrada() => this.FindControl<TextBox>("EntradaContrasenia")?.Focus();

    private void ActualizarVisibilidad()
    {
        _temporizadorOcultamiento.Stop();
        if (Revelada && !string.IsNullOrEmpty(Texto))
        {
            _temporizadorOcultamiento.Start();
        }

        if (this.FindControl<TextBox>("EntradaContrasenia") is { } entrada)
        {
            var posicion = entrada.CaretIndex;
            var inicio = entrada.SelectionStart;
            var fin = entrada.SelectionEnd;
            entrada.PasswordChar = Revelada ? '\0' : '•';
            entrada.CaretIndex = posicion;
            entrada.SelectionStart = inicio;
            entrada.SelectionEnd = fin;
        }

        if (this.FindControl<Button>("BotonRevelar") is { } boton)
        {
            var texto = (Revelada ? "Ocultar " : "Mostrar ") + Etiqueta.ToLowerInvariant();
            AutomationProperties.SetName(boton, texto);
            ToolTip.SetTip(boton, texto);
        }

        if (this.FindControl<MaterialIcon>("IconoRevelar") is { } icono)
        {
            icono.Kind = Revelada ? MaterialIconKind.EyeOffOutline : MaterialIconKind.EyeOutline;
        }
    }
}
