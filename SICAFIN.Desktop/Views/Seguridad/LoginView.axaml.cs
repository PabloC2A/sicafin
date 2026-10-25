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
        layout.ColumnDefinitions = new ColumnDefinitions(compacto ? "*" : "*,*");
        layout.RowDefinitions = new RowDefinitions(compacto ? "Auto,Auto" : "*");
        var marcaPanel = this.FindControl<Border>("BrandPanel")!;
        marcaPanel.IsVisible = true;
        marcaPanel.Padding = compacto ? new Thickness(24, 24, 24, 0) : new Thickness(40, 48, 24, 32);
        this.FindControl<StackPanel>("BrandSlogan")!.IsVisible = !compacto;
        var marca = this.FindControl<Viewbox>("BrandPresentation")!;
        marca.Width = compacto ? Math.Max(200, Bounds.Width - 48) : Math.Clamp((Bounds.Width / 2) - 80, 360, 640);
        marca.Height = compacto ? Math.Clamp(Bounds.Width * 0.65, 280, 420) : Math.Clamp(Bounds.Height - 200, 320, 660);
        var panelFormulario = this.FindControl<ScrollViewer>("FormPanel")!;
        Grid.SetColumn(panelFormulario, compacto ? 0 : 1);
        Grid.SetRow(panelFormulario, compacto ? 1 : 0);
        var formulario = this.FindControl<Border>("LoginForm")!;
        formulario.Padding = new Thickness(Bounds.Width < 480 ? 20 : Bounds.Width < 1100 ? 28 : 36);
        formulario.Margin = new Thickness(Bounds.Width < 480 ? 16 : 24);
        panelFormulario.Margin = new Thickness(0, 0,
            compacto ? 0 : Math.Clamp(Bounds.Width * 0.07, 20, 140), 0);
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
