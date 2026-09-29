using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using System.Linq;

namespace SICAFIN.Desktop.Controls.Forms;

/// <summary>
/// Blindaje de entradas de texto (Fase 1 UX):
/// - BloquearPortapapeles: impide copiar/cortar/pegar (claves y datos sensibles).
/// - SoloDigitos + MaximoDigitos: cédula/celular/RUC solo aceptan dígitos.
/// Uso: forms:EntradaTexto.SoloDigitos="True" forms:EntradaTexto.MaximoDigitos="10".
/// </summary>
public class EntradaTexto
{
    private EntradaTexto()
    {
    }
    public static readonly AttachedProperty<bool> BloquearPortapapelesProperty =
        AvaloniaProperty.RegisterAttached<EntradaTexto, TextBox, bool>("BloquearPortapapeles");

    public static readonly AttachedProperty<bool> SoloDigitosProperty =
        AvaloniaProperty.RegisterAttached<EntradaTexto, TextBox, bool>("SoloDigitos");

    public static readonly AttachedProperty<int> MaximoDigitosProperty =
        AvaloniaProperty.RegisterAttached<EntradaTexto, TextBox, int>("MaximoDigitos", 10);

    static EntradaTexto()
    {
        BloquearPortapapelesProperty.Changed.AddClassHandler<TextBox>(OnBloquearPortapapeles);
        SoloDigitosProperty.Changed.AddClassHandler<TextBox>(OnSoloDigitos);
        MaximoDigitosProperty.Changed.AddClassHandler<TextBox>(OnMaximoDigitos);
    }

    public static void SetBloquearPortapapeles(TextBox element, bool value) =>
        element.SetValue(BloquearPortapapelesProperty, value);

    public static bool GetBloquearPortapapeles(TextBox element) =>
        element.GetValue(BloquearPortapapelesProperty);

    public static void SetSoloDigitos(TextBox element, bool value) =>
        element.SetValue(SoloDigitosProperty, value);

    public static bool GetSoloDigitos(TextBox element) =>
        element.GetValue(SoloDigitosProperty);

    public static void SetMaximoDigitos(TextBox element, int value) =>
        element.SetValue(MaximoDigitosProperty, value);

    public static int GetMaximoDigitos(TextBox element) =>
        element.GetValue(MaximoDigitosProperty);

    private static void OnBloquearPortapapeles(TextBox caja, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.NewValue is true)
        {
            caja.ContextFlyout = null;
            caja.AddHandler(InputElement.KeyDownEvent, OnTeclaPortapapeles, RoutingStrategies.Tunnel);
        }
        else
        {
            caja.RemoveHandler(InputElement.KeyDownEvent, OnTeclaPortapapeles);
        }
    }

    private static void OnTeclaPortapapeles(object? sender, KeyEventArgs e)
    {
        var modificadores = e.KeyModifiers;
        var control = modificadores.HasFlag(KeyModifiers.Control) || modificadores.HasFlag(KeyModifiers.Meta);
        var shift = modificadores.HasFlag(KeyModifiers.Shift);

        if ((control && (e.Key is Key.C or Key.X or Key.V or Key.Insert))
            || (shift && !control && (e.Key is Key.Insert or Key.Delete)))
        {
            e.Handled = true;
        }
    }

    private static void OnSoloDigitos(TextBox caja, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.NewValue is true)
        {
            AplicarMaximo(caja);
            caja.AddHandler(InputElement.KeyDownEvent, OnTeclaDigito, RoutingStrategies.Tunnel);
            caja.AddHandler(TextBox.TextChangedEvent, OnTextoCambiado);
        }
        else
        {
            caja.RemoveHandler(InputElement.KeyDownEvent, OnTeclaDigito);
            caja.RemoveHandler(TextBox.TextChangedEvent, OnTextoCambiado);
        }
    }

    private static void OnMaximoDigitos(TextBox caja, AvaloniaPropertyChangedEventArgs e)
    {
        if (GetSoloDigitos(caja))
        {
            AplicarMaximo(caja);
        }
    }

    private static void AplicarMaximo(TextBox caja)
    {
        var maximo = GetMaximoDigitos(caja);
        if (maximo > 0)
        {
            caja.MaxLength = maximo;
        }
    }

    private static void OnTeclaDigito(object? sender, KeyEventArgs e)
    {
        // Atajos y pegado se permiten aquí; el pegado se depura en OnTextoCambiado.
        if (e.KeyModifiers.HasFlag(KeyModifiers.Control)
            || e.KeyModifiers.HasFlag(KeyModifiers.Meta)
            || e.KeyModifiers.HasFlag(KeyModifiers.Alt))
        {
            return;
        }

        var esDigito = e.KeyModifiers == KeyModifiers.None
            && ((e.Key >= Key.D0 && e.Key <= Key.D9)
                || (e.Key >= Key.NumPad0 && e.Key <= Key.NumPad9));

        var esEdicion = e.Key is Key.Back or Key.Delete or Key.Tab or Key.Enter or Key.Escape
            or Key.Left or Key.Right or Key.Up or Key.Down
            or Key.Home or Key.End or Key.PageUp or Key.PageDown;

        if (!esDigito && !esEdicion)
        {
            e.Handled = true;
        }
    }

    private static void OnTextoCambiado(object? sender, TextChangedEventArgs e)
    {
        // Solo se depura lo que escribe/pega el usuario; al cargar datos
        // existentes (sin foco) no se toca el valor que viene del servidor.
        if (sender is not TextBox caja || !caja.IsFocused)
        {
            return;
        }

        var actual = caja.Text ?? string.Empty;
        var limpio = new string(actual.Where(char.IsDigit).ToArray());
        var maximo = GetMaximoDigitos(caja);
        if (maximo > 0 && limpio.Length > maximo)
        {
            limpio = limpio[..maximo];
        }

        if (limpio != actual)
        {
            var cursor = caja.CaretIndex;
            caja.Text = limpio;
            caja.CaretIndex = System.Math.Min(cursor, limpio.Length);
        }
    }
}
