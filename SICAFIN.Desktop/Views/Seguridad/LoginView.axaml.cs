using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace SICAFIN.Desktop.Views.Seguridad;

public sealed partial class LoginView : UserControl
{
    public LoginView()
    {
        InitializeComponent();
        Loaded += (_, _) => UsuarioInput.Focus();
    }

    private void InitializeComponent()
    {
        AvaloniaXamlLoader.Load(this);
    }
}