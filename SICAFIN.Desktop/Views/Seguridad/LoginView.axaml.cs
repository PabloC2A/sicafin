using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using SICAFIN.Desktop.ViewModels.Seguridad;

namespace SICAFIN.Desktop.Views.Seguridad;

public sealed partial class LoginView : UserControl
{
    public LoginView()
    {
        InitializeComponent();
        Loaded += (_, _) => this.FindControl<TextBox>("UsuarioInput")?.Focus();
        SizeChanged += (_, _) => AdaptarAncho();
        AddHandler(KeyDownEvent, AlPresionarTecla, RoutingStrategies.Bubble);
    }

    private void AdaptarAncho()
    {
        var compacto = Bounds.Width < 900;
        var layout = this.FindControl<Grid>("LoginLayout")!;
        layout.ColumnDefinitions = new ColumnDefinitions(compacto ? "*" : "*,*");
        this.FindControl<Border>("BrandPanel")!.IsVisible = !compacto;
        this.FindControl<StackPanel>("CompactBrand")!.IsVisible = compacto;
        Grid.SetColumn(this.FindControl<ScrollViewer>("FormPanel")!, compacto ? 0 : 1);
        var formulario = this.FindControl<Border>("LoginForm")!;
        formulario.Padding = new Thickness(Bounds.Width < 480 ? 20 : 32);
        formulario.Margin = new Thickness(Bounds.Width < 480 ? 16 : 24);
    }

    private void AlPresionarTecla(object? sender, KeyEventArgs e)
    {
        if (e.Handled || e.Key != Key.Enter || DataContext is not LoginViewModel vm) return;
        var focused = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
        var usuario = this.FindControl<TextBox>("UsuarioInput");
        if (ReferenceEquals(focused, usuario))
        {
            this.FindControl<Controls.Forms.PasswordField>("LoginPassword")?.FocusInput();
            e.Handled = true;
            return;
        }

        if (focused is not TextBox) return;
        if (vm.LoginCommand.CanExecute(null)) vm.LoginCommand.Execute(null);
        e.Handled = true;
    }
}
