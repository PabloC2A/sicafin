using Avalonia.Controls;

namespace SICAFIN.Desktop.Controls.Forms;

/// <summary>Presentación común de etiqueta requerida y ayuda de los campos.</summary>
internal static class PresentacionEtiquetaCampo
{
    public static void Actualizar(UserControl campo, string texto, string ayuda, bool requerido)
    {
        var help = campo.FindControl<TextBlock>("HelpTextBlock");
        if (help is not null) help.IsVisible = !string.IsNullOrWhiteSpace(ayuda);
        var label = campo.FindControl<TextBlock>("LabelText");
        if (label is not null)
        {
            label.IsVisible = !string.IsNullOrWhiteSpace(texto);
            label.Text = requerido && !texto.TrimEnd().EndsWith('*') ? texto + " *" : texto;
        }
    }
}
