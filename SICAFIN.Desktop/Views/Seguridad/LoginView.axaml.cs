using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace SICAFIN.Desktop.Views.Seguridad;

public sealed partial class LoginView : UserControl
{
    public LoginView()
    {
        InitializeComponent();
        // FindControl en el evento (no el campo generado): Loaded puede dispararse
        // sincrónicamente durante Load, antes de que se asigne el campo.
        Loaded += (_, _) => this.FindControl<TextBox>("UsuarioInput")?.Focus();
    }

    private void InitializeComponent()
    {
        AvaloniaXamlLoader.Load(this);
    }
}