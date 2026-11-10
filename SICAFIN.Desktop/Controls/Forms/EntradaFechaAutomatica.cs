using System;
using System.Linq;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace SICAFIN.Desktop.Controls.Forms;

/// <summary>Inserta separadores al escribir sin reemplazar el calendario ni su validación.</summary>
public static class EntradaFechaAutomatica
{
    public static readonly AttachedProperty<bool> HabilitadaProperty =
        AvaloniaProperty.RegisterAttached<CalendarDatePicker, bool>("Habilitada", typeof(EntradaFechaAutomatica));
    public static readonly AttachedProperty<string?> MensajeErrorProperty =
        AvaloniaProperty.RegisterAttached<CalendarDatePicker, string?>("MensajeError", typeof(EntradaFechaAutomatica));

    public static string? GetMensajeError(CalendarDatePicker control) => control.GetValue(MensajeErrorProperty);
    public static void SetMensajeError(CalendarDatePicker control, string? value) => control.SetValue(MensajeErrorProperty, value);

    static EntradaFechaAutomatica() => HabilitadaProperty.Changed.AddClassHandler<CalendarDatePicker>(AlCambiar);

    public static bool GetHabilitada(CalendarDatePicker control) => control.GetValue(HabilitadaProperty);
    public static void SetHabilitada(CalendarDatePicker control, bool value) => control.SetValue(HabilitadaProperty, value);

    private static void AlCambiar(CalendarDatePicker control, AvaloniaPropertyChangedEventArgs cambio)
    {
        if (cambio.NewValue is true) control.TemplateApplied += AlAplicarPlantilla;
        else control.TemplateApplied -= AlAplicarPlantilla;
    }

    private static void AlAplicarPlantilla(object? sender, TemplateAppliedEventArgs e)
    {
        if (sender is not CalendarDatePicker selector || e.NameScope.Find<TextBox>("PART_TextBox") is not { } entrada) return;
        var actualizando = false;
        var ultimoTexto = entrada.Text ?? string.Empty;
        selector.PropertyChanged += (_, cambio) =>
        {
            if (cambio.Property == CalendarDatePicker.SelectedDateProperty && selector.IsDropDownOpen)
                SetMensajeError(selector, null);
        };
        entrada.TextChanged += (_, _) =>
        {
            if (actualizando || !GetHabilitada(selector) || !entrada.IsFocused || selector.IsDropDownOpen) return;
            var texto = entrada.Text ?? string.Empty;
            if (texto.Count(char.IsAsciiDigit) > 8)
            {
                actualizando = true;
                try
                {
                    entrada.SetCurrentValue(TextBox.TextProperty, ultimoTexto);
                    entrada.CaretIndex = Math.Min(entrada.CaretIndex, ultimoTexto.Length);
                }
                finally { actualizando = false; }
                return;
            }
            ultimoTexto = texto;
            if (texto.Length == 10)
            {
                if (!DateTime.TryParseExact(texto, "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var fecha))
                    SetMensajeError(selector, "Ingrese una fecha válida en formato dd/mm/aaaa.");
                else if (selector.DisplayDateStart is { } minimo && fecha.Date < minimo.Date || selector.DisplayDateEnd is { } maximo && fecha.Date > maximo.Date)
                    SetMensajeError(selector, "La fecha está fuera del rango permitido.");
                else SetMensajeError(selector, null);
            }
            else SetMensajeError(selector, string.IsNullOrWhiteSpace(texto) ? null : "Complete la fecha en formato dd/mm/aaaa.");
            // Otros formatos se dejan al analizador nativo, sin modificar lo que pegó el usuario.
            if (texto.Any(c => !char.IsAsciiDigit(c) && c != '/') ||
                texto.IndexOf('/') is var primera && primera >= 0 && primera != 2 ||
                texto.LastIndexOf('/') is var ultima && ultima >= 0 && ultima != 2 && ultima != 5) return;
            var digitos = new string(texto.Where(char.IsAsciiDigit).ToArray());
            var formateado = digitos.Length switch
            {
                < 2 => digitos,
                < 4 => digitos[..2] + "/" + digitos[2..],
                _ => digitos[..2] + "/" + digitos[2..4] + "/" + digitos[4..],
            };
            if (texto == formateado) return;
            var antes = texto[..Math.Clamp(entrada.CaretIndex, 0, texto.Length)].Count(char.IsAsciiDigit);
            var cursor = Math.Min(formateado.Length, antes + (antes >= 2 ? 1 : 0) + (antes >= 4 ? 1 : 0));
            actualizando = true;
            try { entrada.SetCurrentValue(TextBox.TextProperty, formateado); entrada.CaretIndex = cursor; ultimoTexto = formateado; }
            finally { actualizando = false; }
        };
        entrada.AddHandler(InputElement.TextInputEvent, (_, args) =>
        {
            var texto = entrada.Text ?? string.Empty;
            var cursor = entrada.CaretIndex;
            if (GetHabilitada(selector) && args.Text == "/" && entrada.SelectionStart == entrada.SelectionEnd &&
                cursor > 0 && cursor <= texto.Length && texto[cursor - 1] == '/')
                args.Handled = true;
        }, RoutingStrategies.Tunnel);
        entrada.AddHandler(InputElement.KeyDownEvent, (_, args) =>
        {
            if (!GetHabilitada(selector) || args.Key != Key.Back || entrada.SelectionStart != entrada.SelectionEnd) return;
            var texto = entrada.Text ?? string.Empty;
            var cursor = entrada.CaretIndex;
            if (cursor < 2 || cursor > texto.Length || texto[cursor - 1] != '/') return;
            entrada.SetCurrentValue(TextBox.TextProperty, texto.Remove(cursor - 2, 2));
            entrada.CaretIndex = cursor - 2;
            args.Handled = true;
        }, RoutingStrategies.Tunnel);
    }
}
