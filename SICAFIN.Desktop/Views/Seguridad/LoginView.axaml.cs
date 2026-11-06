using System;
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
        Loaded += (_, _) =>
        {
            AdaptarAncho();
            if (Bounds.Width >= 900) this.FindControl<TextBox>("UsuarioInput")?.Focus();
        };
        SizeChanged += (_, _) => AdaptarAncho();
        AddHandler(KeyDownEvent, AlPresionarTecla, RoutingStrategies.Bubble);
    }

    private void AdaptarAncho()
    {
        var compacto = Bounds.Width < 900;
        var layout = this.FindControl<Grid>("LoginLayout")!;
        layout.ColumnDefinitions = new ColumnDefinitions(compacto ? "*" : "1.17*,1*");
        layout.RowDefinitions = new RowDefinitions(compacto ? "Auto,Auto" : "*");
        var marca = this.FindControl<Viewbox>("BrandPresentation")!;
        marca.Margin = new Thickness(0, 0, compacto ? 0 : Math.Min(72, Bounds.Width * 0.055), compacto ? 0 : Math.Min(110, Bounds.Height * 0.12));
        marca.Width = compacto ? Math.Clamp(Bounds.Width - 48, 200, 440) : Math.Clamp(Bounds.Width * 0.31, 250, 440);
        marca.Height = compacto ? Math.Clamp(Bounds.Width * 0.76, 210, 380) : Math.Max(0, Math.Min(Bounds.Height - 145, 540));
        var panelFormulario = this.FindControl<ScrollViewer>("FormPanel")!;
        Grid.SetColumn(panelFormulario, compacto ? 0 : 1);
        Grid.SetRow(panelFormulario, compacto ? 1 : 0);
        panelFormulario.Margin = new Thickness(0, 0, compacto ? 0 : 14, 0);
        this.FindControl<Border>("LoginForm")!.Padding = new Thickness(Bounds.Width < 480 ? 22 : 36);
        panelFormulario.VerticalScrollBarVisibility = compacto
            ? Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled
            : Avalonia.Controls.Primitives.ScrollBarVisibility.Auto;
        this.FindControl<ScrollViewer>("LoginPageScroll")!.VerticalScrollBarVisibility = compacto
            ? Avalonia.Controls.Primitives.ScrollBarVisibility.Auto
            : Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled;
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
