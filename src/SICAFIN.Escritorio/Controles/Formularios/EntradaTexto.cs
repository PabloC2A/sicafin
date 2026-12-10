using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace SICAFIN.Escritorio.Controles.Formularios;

/// <summary>
/// Propiedades adjuntas para proteger entradas sensibles y restringir campos numéricos a dígitos.
/// </summary>
public static class EntradaTexto
{
    /// <summary>
    /// Propiedad adjunta que bloquea copiar y cortar en campos sensibles, permitiendo pegar
    /// para habilitar gestores de contraseñas.
    /// </summary>
    public static readonly AttachedProperty<bool> BloquearPortapapelesProperty =
        AvaloniaProperty.RegisterAttached<TextBox, bool>("BloquearPortapapeles", typeof(EntradaTexto));

    /// <summary>Propiedad adjunta que restringe el ingreso a dígitos numéricos.</summary>
    public static readonly AttachedProperty<bool> SoloDigitosProperty =
        AvaloniaProperty.RegisterAttached<TextBox, bool>("SoloDigitos", typeof(EntradaTexto));

    /// <summary>Propiedad adjunta con la cantidad máxima de dígitos permitidos.</summary>
    public static readonly AttachedProperty<int> MaximoDigitosProperty =
        AvaloniaProperty.RegisterAttached<TextBox, int>("MaximoDigitos", typeof(EntradaTexto), 10);

    static EntradaTexto()
    {
        BloquearPortapapelesProperty.Changed.AddClassHandler<TextBox>(AlCambiarBloqueoPortapapeles);
        SoloDigitosProperty.Changed.AddClassHandler<TextBox>(AlCambiarSoloDigitos);
        MaximoDigitosProperty.Changed.AddClassHandler<TextBox>(AlCambiarMaximoDigitos);
    }

    /// <summary>Establece si el control bloquea operaciones de portapapeles.</summary>
    public static void SetBloquearPortapapeles(TextBox elemento, bool valor) =>
        elemento.SetValue(BloquearPortapapelesProperty, valor);

    /// <summary>Obtiene si el control bloquea operaciones de portapapeles.</summary>
    public static bool GetBloquearPortapapeles(TextBox elemento) =>
        elemento.GetValue(BloquearPortapapelesProperty);

    /// <summary>Establece si el control acepta únicamente dígitos.</summary>
    public static void SetSoloDigitos(TextBox elemento, bool valor) =>
        elemento.SetValue(SoloDigitosProperty, valor);

    /// <summary>Obtiene si el control acepta únicamente dígitos.</summary>
    public static bool GetSoloDigitos(TextBox elemento) =>
        elemento.GetValue(SoloDigitosProperty);

    /// <summary>Establece la cantidad máxima de dígitos permitidos.</summary>
    public static void SetMaximoDigitos(TextBox elemento, int valor) =>
        elemento.SetValue(MaximoDigitosProperty, valor);

    /// <summary>Obtiene la cantidad máxima de dígitos permitidos.</summary>
    public static int GetMaximoDigitos(TextBox elemento) =>
        elemento.GetValue(MaximoDigitosProperty);

    private static void AlCambiarBloqueoPortapapeles(TextBox caja, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.NewValue is true)
        {
            caja.ContextFlyout = null;
            caja.AddHandler(InputElement.KeyDownEvent, AlPresionarTeclaPortapapeles, RoutingStrategies.Tunnel);
        }
        else
        {
            caja.ClearValue(TextBox.ContextFlyoutProperty);
            caja.RemoveHandler(InputElement.KeyDownEvent, AlPresionarTeclaPortapapeles);
        }
    }

    private static void AlPresionarTeclaPortapapeles(object? sender, KeyEventArgs e)
    {
        var modificadores = e.KeyModifiers;
        var control = modificadores.HasFlag(KeyModifiers.Control) || modificadores.HasFlag(KeyModifiers.Meta);
        var shift = modificadores.HasFlag(KeyModifiers.Shift);

        // Permite pegar (Ctrl+V / Shift+Insert) para gestores de contraseñas; bloquea solo copiar y cortar.
        if ((control && (e.Key is Key.C or Key.X or Key.Insert))
            || (shift && !control && e.Key == Key.Delete))
        {
            e.Handled = true;
        }
    }

    private static void AlCambiarSoloDigitos(TextBox caja, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.NewValue is true)
        {
            AplicarMaximo(caja);
            caja.AddHandler(InputElement.KeyDownEvent, AlPresionarTeclaDigito, RoutingStrategies.Tunnel);
            caja.AddHandler(TextBox.TextChangedEvent, AlCambiarTextoDigitos);
        }
        else
        {
            caja.RemoveHandler(InputElement.KeyDownEvent, AlPresionarTeclaDigito);
            caja.RemoveHandler(TextBox.TextChangedEvent, AlCambiarTextoDigitos);
        }
    }

    private static void AlCambiarMaximoDigitos(TextBox caja, AvaloniaPropertyChangedEventArgs e)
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

    private static void AlPresionarTeclaDigito(object? sender, KeyEventArgs e)
    {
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

    private static void AlCambiarTextoDigitos(object? sender, TextChangedEventArgs e)
    {
        if (sender is not TextBox caja || !caja.IsFocused)
        {
            return;
        }

        var actual = caja.Text ?? string.Empty;
        var limpio = new string([.. actual.Where(char.IsDigit)]);
        var maximo = GetMaximoDigitos(caja);
        if (maximo > 0 && limpio.Length > maximo)
        {
            limpio = limpio[..maximo];
        }

        if (limpio != actual)
        {
            var cursor = caja.CaretIndex;
            caja.Text = limpio;
            caja.CaretIndex = Math.Min(cursor, limpio.Length);
        }
    }
}
