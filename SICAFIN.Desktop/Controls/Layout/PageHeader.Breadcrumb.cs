using System;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.VisualTree;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Shell;

namespace SICAFIN.Desktop.Controls.Layout;
public sealed partial class PageHeader
{
    public static readonly StyledProperty<ICommand?> BreadcrumbCommandProperty =
        AvaloniaProperty.Register<PageHeader, ICommand?>(nameof(BreadcrumbCommand));
    public ICommand? BreadcrumbCommand { get => GetValue(BreadcrumbCommandProperty); set => SetValue(BreadcrumbCommandProperty, value); }
    private void ActualizarEnlaces()
    {
        var panel = this.FindControl<WrapPanel>("BreadcrumbLinks");
        var texto = this.FindControl<TextBlock>("BreadcrumbText");
        if (panel is null || texto is null) return;
        var activo = !string.IsNullOrWhiteSpace(Breadcrumb);
        panel.IsVisible = activo;
        texto.IsVisible = !activo;
        panel.Children.Clear();
        if (!activo) return;
        var partes = Breadcrumb.Split('›', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < partes.Length; i++)
        {
            if (i > 0) panel.Children.Add(Etiqueta(" › "));
            var rutaAutomatica = ResolverRutaPredeterminada(partes[i]);
            if (i == partes.Length - 1 || (BreadcrumbCommand is null && rutaAutomatica is null))
            {
                panel.Children.Add(Etiqueta(partes[i]));
                continue;
            }
            var boton = new Button
            {
                Content = partes[i],
                Padding = new Thickness(0), MinHeight = 0, MinWidth = 0,
                Background = Brushes.Transparent, BorderThickness = new Thickness(0),
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
            };
            boton.Classes.Add("breadcrumb-link");
            if (BreadcrumbCommand is not null)
            {
                boton.Command = BreadcrumbCommand;
                boton.CommandParameter = partes[i];
            }
            else
            {
                var destino = rutaAutomatica!;
                boton.Click += (_, _) => NavegarAutomaticamente(destino);
            }
            boton.Bind(Button.FontSizeProperty, new DynamicResourceExtension("CaptionTextFontSize"));
            boton.Bind(Button.ForegroundProperty, new DynamicResourceExtension("TextSecondaryColor"));
            Avalonia.Automation.AutomationProperties.SetName(boton, "Ir a " + partes[i]);
            ToolTip.SetTip(boton, "Ir a " + partes[i]);
            panel.Children.Add(boton);
        }
    }

    private void NavegarAutomaticamente(string ruta)
    {
        var shell = this.FindAncestorOfType<MainShellView>();
        if (shell?.DataContext is MainShellViewModel viewModel
            && viewModel.NavigateToCommand.CanExecute(ruta))
        {
            viewModel.NavigateToCommand.Execute(ruta);
        }
    }

    internal static string? ResolverRutaPredeterminada(string nivel) => nivel.Trim() switch
    {
        "Inicio" => Rutas.Inicio,
        "Socios" => Rutas.MenuSocios,
        "Créditos" => Rutas.MenuPrestamos,
        "Captaciones" => Rutas.MenuAhorros,
        "Caja" => Rutas.Caja,
        "Contabilidad" => Rutas.Contabilidad,
        "Administración" => Rutas.Administracion,
        "Mi cuenta" => Rutas.Inicio,
        _ => null,
    };
    private static TextBlock Etiqueta(string texto)
    {
        var etiqueta = new TextBlock { Text = texto, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
        etiqueta.Bind(TextBlock.FontSizeProperty, new DynamicResourceExtension("CaptionTextFontSize"));
        etiqueta.Bind(TextBlock.ForegroundProperty, new DynamicResourceExtension("TextSecondaryColor"));
        return etiqueta;
    }
}
