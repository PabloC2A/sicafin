using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;

namespace SICAFIN.Escritorio.Controles.Formularios;

/// <summary>Calendario de fecha civil con entrada numérica y separadores automáticos.</summary>
public sealed class CampoFecha : CalendarDatePicker
{
    private TextBox? _entrada;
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
        if (_entrada is not null)
        {
            _entrada.TextChanged -= AlCambiarTexto;
            _entrada.RemoveHandler(TextInputEvent, AlIngresarTexto);
            _entrada.RemoveHandler(KeyDownEvent, AlPulsarTecla);
        }

        base.OnApplyTemplate(e);
        _entrada = e.NameScope.Find<TextBox>("PART_TextBox");
        if (_entrada is not null)
        {
            _ultimoTexto = _entrada.Text ?? string.Empty;
            _entrada.TextChanged += AlCambiarTexto;
            _entrada.AddHandler(TextInputEvent, AlIngresarTexto, RoutingStrategies.Tunnel);
            _entrada.AddHandler(KeyDownEvent, AlPulsarTecla, RoutingStrategies.Tunnel);
        }
    }

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_entrada is not null)
        {
            _entrada.TextChanged -= AlCambiarTexto;
            _entrada.RemoveHandler(TextInputEvent, AlIngresarTexto);
            _entrada.RemoveHandler(KeyDownEvent, AlPulsarTecla);
            _entrada = null;
        }

        base.OnDetachedFromVisualTree(e);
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
