using System.ComponentModel;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Escritorio.Navegacion;

namespace SICAFIN.Escritorio.Controles.Dialogos;

/// <summary>
/// Contenedor estándar de diálogos y formularios modales de SICAFIN.
/// Soporta variante estándar o panel lateral (<c>formulario-lateral</c>).
///</summary>
public sealed partial class DialogoFormulario : UserControl
{
    /// <summary>Propiedad del título del diálogo.</summary>
    public static readonly StyledProperty<string> TituloProperty =
        AvaloniaProperty.Register<DialogoFormulario, string>(nameof(Titulo), string.Empty);

    /// <summary>Propiedad del subtítulo del diálogo.</summary>
    public static readonly StyledProperty<string> SubtituloProperty =
        AvaloniaProperty.Register<DialogoFormulario, string>(nameof(Subtitulo), string.Empty);

    /// <summary>Propiedad del contenido visual interno del formulario.</summary>
    public static readonly StyledProperty<object?> ContenidoFormularioProperty =
        AvaloniaProperty.Register<DialogoFormulario, object?>(nameof(ContenidoFormulario));

    /// <summary>Propiedad del mensaje de error publicado mediante notificación flotante.</summary>
    public static readonly StyledProperty<string> MensajeErrorProperty =
        AvaloniaProperty.Register<DialogoFormulario, string>(nameof(MensajeError), string.Empty);

    /// <summary>Propiedad que indica si hay una operación en curso.</summary>
    public static readonly StyledProperty<bool> OcupadoProperty =
        AvaloniaProperty.Register<DialogoFormulario, bool>(nameof(Ocupado), false);

    /// <summary>Propiedad del mensaje mostrado junto al indicador de progreso.</summary>
    public static readonly StyledProperty<string> MensajeOcupadoProperty =
        AvaloniaProperty.Register<DialogoFormulario, string>(nameof(MensajeOcupado), "Procesando...");

    /// <summary>Propiedad del texto del botón aceptar integrado.</summary>
    public static readonly StyledProperty<string> TextoAceptarProperty =
        AvaloniaProperty.Register<DialogoFormulario, string>(nameof(TextoAceptar), "Aceptar");

    /// <summary>Propiedad del parámetro opcional enviado a <see cref="ComandoAceptar"/>.</summary>
    public static readonly StyledProperty<object?> ParametroAceptarProperty =
        AvaloniaProperty.Register<DialogoFormulario, object?>(nameof(ParametroAceptar));

    /// <summary>Propiedad del comando ejecutado por el botón aceptar integrado.</summary>
    public static readonly StyledProperty<ICommand?> ComandoAceptarProperty =
        AvaloniaProperty.Register<DialogoFormulario, ICommand?>(nameof(ComandoAceptar));

    /// <summary>Propiedad de estilo semántico del botón aceptar (<c>primario</c>, <c>peligro</c>, <c>exito</c>).</summary>
    public static readonly StyledProperty<string> TipoAceptarProperty =
        AvaloniaProperty.Register<DialogoFormulario, string>(nameof(TipoAceptar), "primario");

    /// <summary>Propiedad del texto del botón cancelar.</summary>
    public static readonly StyledProperty<string> TextoCancelarProperty =
        AvaloniaProperty.Register<DialogoFormulario, string>(nameof(TextoCancelar), "Cancelar");

    /// <summary>Propiedad del comando ejecutado por el botón cancelar o cerrar.</summary>
    public static readonly StyledProperty<ICommand?> ComandoCancelarProperty =
        AvaloniaProperty.Register<DialogoFormulario, ICommand?>(nameof(ComandoCancelar));

    /// <summary>Propiedad que controla la visibilidad del botón cancelar.</summary>
    public static readonly StyledProperty<bool> MostrarBotonCancelarProperty =
        AvaloniaProperty.Register<DialogoFormulario, bool>(nameof(MostrarBotonCancelar), true);

    /// <summary>Propiedad que controla la visibilidad del botón aceptar integrado.</summary>
    public static readonly StyledProperty<bool> MostrarBotonAceptarProperty =
        AvaloniaProperty.Register<DialogoFormulario, bool>(nameof(MostrarBotonAceptar), true);

    /// <summary>Propiedad que controla la visibilidad del botón cerrar en la cabecera.</summary>
    public static readonly StyledProperty<bool> MostrarBotonCerrarProperty =
        AvaloniaProperty.Register<DialogoFormulario, bool>(nameof(MostrarBotonCerrar), true);

    /// <summary>Propiedad opcional de acciones personalizadas en la barra inferior.</summary>
    public static readonly StyledProperty<object?> AccionesAdicionalesProperty =
        AvaloniaProperty.Register<DialogoFormulario, object?>(nameof(AccionesAdicionales));

    private IAsyncRelayCommand? _comandoObservado;
    private Button? _botonAceptar;
    private string? _errorAntesDeAceptar;
    private bool _adjunto;
    private TopLevel? _anfitrion;

    /// <summary>Inicializa la carcasa del formulario modal.</summary>
    public DialogoFormulario()
    {
        InitializeComponent();
        ActualizarEstadoVisual();
    }

    /// <summary>Título del diálogo.</summary>
    public string Titulo
    {
        get => GetValue(TituloProperty);
        set => SetValue(TituloProperty, value);
    }

    /// <summary>Subtítulo del diálogo.</summary>
    public string Subtitulo
    {
        get => GetValue(SubtituloProperty);
        set => SetValue(SubtituloProperty, value);
    }

    /// <summary>Contenido del cuerpo del formulario.</summary>
    public object? ContenidoFormulario
    {
        get => GetValue(ContenidoFormularioProperty);
        set => SetValue(ContenidoFormularioProperty, value);
    }

    /// <summary>Mensaje de error funcional o de validación.</summary>
    public string MensajeError
    {
        get => GetValue(MensajeErrorProperty);
        set => SetValue(MensajeErrorProperty, value);
    }

    /// <summary>Indica si el diálogo se encuentra procesando una solicitud.</summary>
    public bool Ocupado
    {
        get => GetValue(OcupadoProperty);
        set => SetValue(OcupadoProperty, value);
    }

    /// <summary>Texto descriptivo durante el estado ocupado.</summary>
    public string MensajeOcupado
    {
        get => GetValue(MensajeOcupadoProperty);
        set => SetValue(MensajeOcupadoProperty, value);
    }

    /// <summary>Etiqueta del botón aceptar integrado.</summary>
    public string TextoAceptar
    {
        get => GetValue(TextoAceptarProperty);
        set => SetValue(TextoAceptarProperty, value);
    }

    /// <summary>Parámetro opcional del comando aceptar.</summary>
    public object? ParametroAceptar
    {
        get => GetValue(ParametroAceptarProperty);
        set => SetValue(ParametroAceptarProperty, value);
    }

    /// <summary>Comando ejecutado al pulsar aceptar.</summary>
    public ICommand? ComandoAceptar
    {
        get => GetValue(ComandoAceptarProperty);
        set => SetValue(ComandoAceptarProperty, value);
    }

    /// <summary>Variante visual del botón aceptar (<c>primario</c>, <c>peligro</c> o <c>exito</c>).</summary>
    public string TipoAceptar
    {
        get => GetValue(TipoAceptarProperty);
        set => SetValue(TipoAceptarProperty, value);
    }

    /// <summary>Etiqueta del botón cancelar.</summary>
    public string TextoCancelar
    {
        get => GetValue(TextoCancelarProperty);
        set => SetValue(TextoCancelarProperty, value);
    }

    /// <summary>Comando ejecutado al cancelar o cerrar el diálogo.</summary>
    public ICommand? ComandoCancelar
    {
        get => GetValue(ComandoCancelarProperty);
        set => SetValue(ComandoCancelarProperty, value);
    }

    /// <summary>Indica si se muestra el botón cancelar.</summary>
    public bool MostrarBotonCancelar
    {
        get => GetValue(MostrarBotonCancelarProperty);
        set => SetValue(MostrarBotonCancelarProperty, value);
    }

    /// <summary>Indica si se muestra el botón aceptar integrado.</summary>
    public bool MostrarBotonAceptar
    {
        get => GetValue(MostrarBotonAceptarProperty);
        set => SetValue(MostrarBotonAceptarProperty, value);
    }

    /// <summary>Indica si se muestra el botón de cierre superior.</summary>
    public bool MostrarBotonCerrar
    {
        get => GetValue(MostrarBotonCerrarProperty);
        set => SetValue(MostrarBotonCerrarProperty, value);
    }

    /// <summary>Contenido opcional para botones primarios personalizados.</summary>
    public object? AccionesAdicionales
    {
        get => GetValue(AccionesAdicionalesProperty);
        set => SetValue(AccionesAdicionalesProperty, value);
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ComandoAceptarProperty && _adjunto)
        {
            ObservarComando();
        }

        if (change.Property == MensajeErrorProperty)
        {
            PublicarErrorActual();
        }

        if (change.Property == SubtituloProperty
            || change.Property == MensajeErrorProperty
            || change.Property == OcupadoProperty
            || change.Property == MostrarBotonCancelarProperty
            || change.Property == MostrarBotonAceptarProperty
            || change.Property == TipoAceptarProperty)
        {
            ActualizarEstadoVisual();
        }
    }

    /// <inheritdoc />
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _adjunto = true;
        ObservarComando();
        _botonAceptar = this.FindControl<Button>("BotonAceptar");
        if (_botonAceptar is not null)
        {
            _botonAceptar.Click += AlPulsarAceptar;
        }

        _anfitrion = TopLevel.GetTopLevel(this);
        if (_anfitrion is not null)
        {
            _anfitrion.PropertyChanged += AnfitrionCambio;
            PublicarErrorActual();
        }

        ActualizarAlturaScroll();
    }

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_comandoObservado is not null)
        {
            _comandoObservado.PropertyChanged -= ComandoCambio;
        }

        if (_botonAceptar is not null)
        {
            _botonAceptar.Click -= AlPulsarAceptar;
            _botonAceptar = null;
        }

        _comandoObservado = null;
        _errorAntesDeAceptar = null;
        _adjunto = false;
        if (_anfitrion is not null)
        {
            _anfitrion.PropertyChanged -= AnfitrionCambio;
        }

        _anfitrion = null;
        base.OnDetachedFromVisualTree(e);
    }

    /// <inheritdoc />
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || e.Key != Key.Enter || e.KeyModifiers != KeyModifiers.Control
            || _botonAceptar is not { IsEffectivelyVisible: true, IsEffectivelyEnabled: true, Command: { } comando } boton
            || !comando.CanExecute(boton.CommandParameter))
        {
            return;
        }

        e.Handled = true;
        AlPulsarAceptar(boton, e);
        comando.Execute(boton.CommandParameter);
    }

    private void AlPulsarAceptar(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { Command: { } comando } boton || !comando.CanExecute(boton.CommandParameter)
            || string.IsNullOrWhiteSpace(MensajeError))
        {
            return;
        }

        _errorAntesDeAceptar = MensajeError;
        // Button ejecuta el comando después de emitir Click; compruebe el estado al terminar el evento.
        Dispatcher.UIThread.Post(RepublicarErrorSiNoCambio);
    }

    private void RepublicarErrorSiNoCambio()
    {
        if (_comandoObservado?.IsRunning == true)
        {
            return;
        }

        var anterior = _errorAntesDeAceptar;
        _errorAntesDeAceptar = null;
        if (_adjunto && anterior is not null && string.Equals(MensajeError, anterior, StringComparison.Ordinal))
        {
            PublicarErrorActual();
        }
    }

    private void PublicarErrorActual()
    {
        if (MensajeError is not { } mensaje || string.IsNullOrWhiteSpace(mensaje) || _anfitrion is not { } anfitrion)
        {
            return;
        }

        // El aviso de pantalla tiene prioridad porque puede incluir el código del servicio.
        Dispatcher.UIThread.Post(() =>
        {
            if (!ReferenceEquals(_anfitrion, anfitrion)
                || !IsEffectivelyVisible
                || !string.Equals(MensajeError, mensaje, StringComparison.Ordinal)
                || anfitrion.DataContext is not MainWindowViewModel principal)
            {
                return;
            }

            string detalle = mensaje.Trim();
            if (principal.HayNotificacionAbierta
                && principal.EsNotificacionError
                && (string.Equals(principal.MensajeNotificacion, detalle, StringComparison.Ordinal)
                    || principal.MensajeNotificacion.StartsWith(detalle + " (", StringComparison.Ordinal)))
            {
                return;
            }

            principal.MostrarNotificacion(TipoNotificacion.Error, detalle);
        });
    }

    private void AnfitrionCambio(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == BoundsProperty || e.Property == TopLevel.ClientSizeProperty)
        {
            ActualizarAlturaScroll();
        }
    }

    private void ActualizarAlturaScroll()
    {
        if (_anfitrion is not null && this.FindControl<ScrollViewer>("DesplazamientoFormulario") is { } scroll)
        {
            scroll.MaxHeight = Math.Clamp(_anfitrion.ClientSize.Height - 280, 80, Classes.Contains("formulario-lateral") ? double.MaxValue : 520);
        }
    }

    private void ObservarComando()
    {
        if (_comandoObservado is not null)
        {
            _comandoObservado.PropertyChanged -= ComandoCambio;
        }

        _comandoObservado = ComandoAceptar as IAsyncRelayCommand;
        if (_comandoObservado is not null)
        {
            _comandoObservado.PropertyChanged += ComandoCambio;
        }

        ActualizarEstadoVisual();
    }

    private void ComandoCambio(object? sender, PropertyChangedEventArgs e)
    {
        if (string.IsNullOrEmpty(e.PropertyName) || e.PropertyName == nameof(IAsyncRelayCommand.IsRunning))
        {
            ActualizarEstadoVisual();
            RepublicarErrorSiNoCambio();
        }
    }

    private void ActualizarEstadoVisual()
    {
        var procesando = Ocupado || (ComandoAceptar as IAsyncRelayCommand)?.IsRunning == true;
        if (this.FindControl<EncabezadoDialogo>("EncabezadoPrincipal") is { } encabezado)
        {
            encabezado.IsEnabled = !procesando;
        }

        if (this.FindControl<StackPanel>("FilaOcupado") is { } ocupado)
        {
            ocupado.IsVisible = procesando;
        }

        if (this.FindControl<Button>("BotonCancelar") is { } cancelar)
        {
            cancelar.IsVisible = MostrarBotonCancelar;
            cancelar.IsEnabled = !procesando;
        }

        if (this.FindControl<ContentControl>("CuerpoFormulario") is { } cuerpo)
        {
            cuerpo.IsEnabled = !procesando;
        }

        if (this.FindControl<ContentControl>("ContenedorAccionesAdicionales") is { } extra)
        {
            extra.IsEnabled = !procesando;
        }

        if (this.FindControl<Button>("BotonAceptar") is { } aceptar)
        {
            aceptar.IsVisible = MostrarBotonAceptar;
            aceptar.IsEnabled = !procesando;
            var clase = TipoAceptar.Trim().ToUpperInvariant() switch
            {
                "PELIGRO" or "DANGER" => "boton-peligro",
                "EXITO" or "SUCCESS" => "boton-exito",
                _ => "boton-primario",
            };
            aceptar.Classes.Clear();
            aceptar.Classes.Add(clase);
        }
    }
}
