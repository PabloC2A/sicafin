using System;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;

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
        var activo = BreadcrumbCommand is not null && !string.IsNullOrWhiteSpace(Breadcrumb);
        panel.IsVisible = activo;
        texto.IsVisible = !activo && !string.IsNullOrWhiteSpace(Breadcrumb);
        panel.Children.Clear();
        if (!activo) return;
        var partes = Breadcrumb.Split('›', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < partes.Length; i++)
        {
            if (i > 0) panel.Children.Add(Etiqueta(" › "));
            if (i == partes.Length - 1) { panel.Children.Add(Etiqueta(partes[i])); continue; }
            var boton = new Button
            {
                Content = partes[i], Command = BreadcrumbCommand, CommandParameter = partes[i],
                Padding = new Thickness(0), MinHeight = 0, MinWidth = 0,
                Background = Brushes.Transparent, BorderThickness = new Thickness(0),
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
            };
            boton.Bind(Button.FontSizeProperty, new DynamicResourceExtension("CaptionTextFontSize"));
            boton.Bind(Button.ForegroundProperty, new DynamicResourceExtension("TextSecondaryColor"));
            Avalonia.Automation.AutomationProperties.SetName(boton, "Ir a " + partes[i]);
            ToolTip.SetTip(boton, "Ir a " + partes[i]);
            panel.Children.Add(boton);
        }
    }
    private static TextBlock Etiqueta(string texto)
    {
        var etiqueta = new TextBlock { Text = texto, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
        etiqueta.Bind(TextBlock.FontSizeProperty, new DynamicResourceExtension("CaptionTextFontSize"));
        etiqueta.Bind(TextBlock.ForegroundProperty, new DynamicResourceExtension("TextSecondaryColor"));
        return etiqueta;
    }
}
