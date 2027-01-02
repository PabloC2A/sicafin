using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Threading;

namespace SICAFIN.Escritorio.Controles.Formularios;

/// <summary>Calendario de fecha civil con entrada numérica y separadores automáticos.</summary>
public sealed class CampoFecha : CalendarDatePicker
{
    private TextBox? _entrada;
    private Calendar? _calendario;
    private TopLevel? _anfitrion;
    private CalendarMode _modoNavegacion = CalendarMode.Month;
    private bool _navegacionPendiente;
    private bool _punteroCalendarioPresionado;
    private bool _interaccionCalendarioPendiente;
    private bool _partesConectadas;
    private bool _adjunto;
    private int _generacionPlantilla;
    private int _tokenNavegacion;
    private string _ultimoTexto = string.Empty;

    /// <summary>Inicializa el formato del escritorio institucional ecuatoriano.</summary>
    public CampoFecha()
    {
        SelectedDateFormat = CalendarDatePickerFormat.Custom;
        CustomDateFormatString = "dd/MM/yyyy";
        PlaceholderText = "dd/mm/aaaa";
        HorizontalAlignment = HorizontalAlignment.Stretch;
    }

    /// <inheritdoc />
    protected override Type StyleKeyOverride => typeof(CalendarDatePicker);

    /// <inheritdoc />
    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        DesconectarPartes();
        _generacionPlantilla++;
        base.OnApplyTemplate(e);
        _calendario = e.NameScope.Find<Calendar>("PART_Calendar");
        var popup = e.NameScope.Find<Popup>("PART_Popup");
        if (popup is not null)
        {
            popup.ShouldUseOverlayLayer = true;
            popup.IsLightDismissEnabled = true;
        }
        _entrada = e.NameScope.Find<TextBox>("PART_TextBox");
        ConectarPartes();
    }

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _adjunto = false;
        _generacionPlantilla++;
        _navegacionPendiente = false;
        _punteroCalendarioPresionado = false;
        _interaccionCalendarioPendiente = false;
        _tokenNavegacion++;
        DesconectarPartes();
        _anfitrion?.RemoveHandler(KeyDownEvent, AlCerrarConEscape);
        _anfitrion = null;
        base.OnDetachedFromVisualTree(e);
    }

    /// <inheritdoc />
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _adjunto = true;
        _anfitrion = TopLevel.GetTopLevel(this);
        _anfitrion?.AddHandler(KeyDownEvent, AlCerrarConEscape, RoutingStrategies.Tunnel);
        ConectarPartes();
    }

    private void AlCerrarConEscape(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape || e.KeyModifiers != KeyModifiers.None)
        {
            return;
        }

        _navegacionPendiente = false;
        _punteroCalendarioPresionado = false;
        _interaccionCalendarioPendiente = false;
        _tokenNavegacion++;
        if (IsDropDownOpen)
        {
            SetCurrentValue(IsDropDownOpenProperty, false);
            e.Handled = true;
        }
    }

    private void ConectarPartes()
    {
        if (!_adjunto || _partesConectadas)
        {
            return;
        }

        CalendarClosed += AlCerrarCalendario;
        if (_calendario is not null)
        {
            _calendario.AddHandler(PointerPressedEvent, AlPulsarCalendario, RoutingStrategies.Tunnel, handledEventsToo: true);
            _calendario.AddHandler(PointerReleasedEvent, AlPulsarCalendario, RoutingStrategies.Tunnel, handledEventsToo: true);
            _calendario.AddHandler(KeyDownEvent, AlPulsarTeclaCalendario, RoutingStrategies.Tunnel, handledEventsToo: true);
            _calendario.AddHandler(PointerCaptureLostEvent, AlPerderCapturaCalendario, handledEventsToo: true);
            _calendario.DisplayModeChanged += AlCambiarModoCalendario;
        }
        if (_entrada is not null)
        {
            _ultimoTexto = _entrada.Text ?? string.Empty;
            _entrada.TextChanged += AlCambiarTexto;
            _entrada.AddHandler(TextInputEvent, AlIngresarTexto, RoutingStrategies.Tunnel);
            _entrada.AddHandler(KeyDownEvent, AlPulsarTecla, RoutingStrategies.Tunnel);
        }

        _partesConectadas = true;
    }

    private void DesconectarPartes()
    {
        if (!_partesConectadas)
        {
            return;
        }

        CalendarClosed -= AlCerrarCalendario;
        if (_calendario is not null)
        {
            _calendario.RemoveHandler(PointerPressedEvent, AlPulsarCalendario);
            _calendario.RemoveHandler(PointerReleasedEvent, AlPulsarCalendario);
            _calendario.RemoveHandler(KeyDownEvent, AlPulsarTeclaCalendario);
            _calendario.RemoveHandler(PointerCaptureLostEvent, AlPerderCapturaCalendario);
            _calendario.DisplayModeChanged -= AlCambiarModoCalendario;
        }
        if (_entrada is not null)
        {
            _entrada.TextChanged -= AlCambiarTexto;
            _entrada.RemoveHandler(TextInputEvent, AlIngresarTexto);
            _entrada.RemoveHandler(KeyDownEvent, AlPulsarTecla);
        }

        _partesConectadas = false;
    }

    private void AlPulsarCalendario(object? sender, PointerEventArgs e)
    {
        _punteroCalendarioPresionado = e.RoutedEvent == PointerPressedEvent;
        if (_punteroCalendarioPresionado)
        {
            _navegacionPendiente = false;
            _tokenNavegacion++;
        }
        else if (_navegacionPendiente)
        {
            LimpiarNavegacionAlFinalizarEvento();
        }

        _interaccionCalendarioPendiente = true;
        LimpiarInteraccionPendienteAlFinalizarEvento();
    }

    private void AlPulsarTeclaCalendario(object? sender, KeyEventArgs e)
    {
        if (e.Handled)
        {
            return;
        }

        if (e.Key == Key.Escape)
        {
            _navegacionPendiente = false;
            _punteroCalendarioPresionado = false;
            _interaccionCalendarioPendiente = false;
            _tokenNavegacion++;
            return;
        }
        _interaccionCalendarioPendiente = true;
        LimpiarInteraccionPendienteAlFinalizarEvento();
    }

    private void LimpiarInteraccionPendienteAlFinalizarEvento()
    {
        var generation = _generacionPlantilla;
        var calendarioActual = _calendario;
        Dispatcher.UIThread.Post(() =>
        {
            if (_generacionPlantilla == generation && ReferenceEquals(_calendario, calendarioActual))
            {
                _interaccionCalendarioPendiente = false;
            }
        });
    }

    private void AlCambiarModoCalendario(object? sender, CalendarModeChangedEventArgs e)
    {
        if (sender is Calendar calendario && IsDropDownOpen && (_interaccionCalendarioPendiente || _punteroCalendarioPresionado))
        {
            _modoNavegacion = calendario.DisplayMode;
            _navegacionPendiente = true;
            _interaccionCalendarioPendiente = false;
            _tokenNavegacion++;
            LimpiarNavegacionAlFinalizarEvento();
        }
    }

    private void LimpiarNavegacionAlFinalizarEvento()
    {
        var tokenNavegacion = _tokenNavegacion;
        var generation = _generacionPlantilla;
        var calendarioActual = _calendario;
        Dispatcher.UIThread.Post(() =>
        {
            if (_generacionPlantilla == generation && _tokenNavegacion == tokenNavegacion
                && ReferenceEquals(_calendario, calendarioActual) && IsDropDownOpen && !_punteroCalendarioPresionado)
            {
                _navegacionPendiente = false;
            }
        });
    }

    private void AlPerderCapturaCalendario(object? sender, PointerCaptureLostEventArgs e) =>
        _punteroCalendarioPresionado = false;

    private void AlCerrarCalendario(object? sender, EventArgs e)
    {
        _punteroCalendarioPresionado = false;
        if (!_navegacionPendiente || _calendario is null)
        {
            return;
        }

        _navegacionPendiente = false;
        var tokenNavegacion = ++_tokenNavegacion;
        var generation = _generacionPlantilla;
        var calendarioActual = _calendario;
        Dispatcher.UIThread.Post(() =>
        {
            if (_adjunto && _generacionPlantilla == generation && _tokenNavegacion == tokenNavegacion && ReferenceEquals(_calendario, calendarioActual))
            {
                SetCurrentValue(IsDropDownOpenProperty, true);
                calendarioActual.DisplayMode = _modoNavegacion;
            }
        });
    }

    private static void AlIngresarTexto(object? sender, TextInputEventArgs e)
    {
        if (e.Text is { } texto && texto.Any(c => !char.IsAsciiDigit(c)))
        {
            e.Handled = true;
        }
    }

    private void AlCambiarTexto(object? sender, TextChangedEventArgs e)
    {
        if (sender is not TextBox entrada)
        {
            return;
        }

        var texto = entrada.Text ?? string.Empty;
        if (!entrada.IsFocused || IsDropDownOpen)
        {
            _ultimoTexto = texto;
            return;
        }

        var digitos = string.Concat(texto.Where(char.IsAsciiDigit));
        var cursor = Math.Clamp(entrada.CaretIndex, 0, texto.Length);
        if (digitos.Length > 8 || texto.Any(c => !char.IsAsciiDigit(c) && c != '/'))
        {
            CambiarTexto(entrada, _ultimoTexto, Math.Min(cursor, _ultimoTexto.Length));
            return;
        }

        var formateado = digitos.Length switch
        {
            < 2 => digitos,
            < 4 => digitos[..2] + "/" + digitos[2..],
            _ => digitos[..2] + "/" + digitos[2..4] + "/" + digitos[4..],
        };
        _ultimoTexto = formateado;
        if (formateado != texto)
        {
            var antes = texto[..cursor].Count(char.IsAsciiDigit);
            CambiarTexto(entrada, formateado, Math.Min(formateado.Length, antes + (antes >= 2 ? 1 : 0) + (antes >= 4 ? 1 : 0)));
        }
    }

    private static void AlPulsarTecla(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Back || sender is not TextBox { Text: { } texto } entrada
            || entrada.SelectionStart != entrada.SelectionEnd)
        {
            return;
        }

        var cursor = entrada.CaretIndex;
        if (cursor >= 2 && cursor <= texto.Length && texto[cursor - 1] == '/')
        {
            CambiarTexto(entrada, texto.Remove(cursor - 2, 2), cursor - 2);
            e.Handled = true;
        }
    }

    private static void CambiarTexto(TextBox entrada, string texto, int cursor)
    {
        entrada.SetCurrentValue(TextBox.TextProperty, texto);
        entrada.CaretIndex = cursor;
    }
}
