# API y patrones de FluentAvaloniaUI 3.1.0 en Avalonia 12 / C# 14

Catálogo verificado contra `FluentAvaloniaUI 3.1.0` (`lib/net10.0/FluentAvalonia.xml`, 1697 miembros, 227 tipos, 0 obsoletos).

## 1. Cambio crítico en 3.x: prefijo `FA*`

En `FluentAvaloniaUI 3.1.0` (`namespace FluentAvalonia.UI.Controls`), los controles usan prefijo `FA`:
- **Navegación**: `FANavigationView`, `FANavigationViewItem`, `FANavigationViewItemHeader`, `FANavigationViewItemSeparator`, `FABreadcrumbBar`, `FAFrame`.
- **Diálogos y avisos**: `FAContentDialog`, `FADialogHost`, `FAInfoBar`, `FAInfoBadge`.
- **Comandos y menús**: `FACommandBar`, `FACommandBarButton`, `FACommandBarToggleButton`, `FACommandBarSeparator`, `FACommandBarFlyout`, `FAMenuFlyout`, `FAMenuFlyoutItem`, `FAMenuFlyoutSubItem`.
- **Datos y listas**: `FAComboBox`, `FAComboBoxItem`, `FAItemsRepeater`, `FADataTemplateSelector`.
- **Íconos**: `FAFontIcon`, `FAFontIconSource`, `FABitmapIcon`, `FABitmapIconSource`, `FAImageIcon`, `FAImageIconSource`, `FAIconSourceElement`.
- **Tema**: `FluentAvalonia.Styling.FluentAvaloniaTheme`, `FluentAvalonia.Core.FAUISettings`.

## 2. Dónde SÍ y dónde NO usar controles `FA*`

- **SÍ**: carcasa con menú lateral colapsable (`FANavigationView`), barra de alertas con severidad (`FAInfoBar`), confirmaciones críticas con doble botón (`FAContentDialog`), barra de comandos adaptable con overflow (`FACommandBar`) y rutas jerárquicas (`FABreadcrumbBar`).
- **NO**: envolver controles simples (`TextBox`, `CheckBox`, `NumericUpDown`, `DataGrid`) innecesariamente o mostrar `FAContentDialog` para cada error de validación (para validación en vivo usar `FAInfoBar` o errores de campo).

## 3. Ejemplos verificados en 3.1.0 (AXAML + C# 14)

### Carcasa `FANavigationView` y `FAInfoBar`
```xml
<UserControl xmlns="https://github.com/avaloniaui"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             xmlns:ui="using:FluentAvalonia.UI.Controls"
             xmlns:vm="using:MiApp.ViewModels"
             x:Class="MiApp.Views.PrincipalView"
             x:DataType="vm:PrincipalViewModel">
  <ui:FANavigationView PaneDisplayMode="Left"
                       IsSettingsVisible="False"
                       MenuItemsSource="{Binding Modulos}"
                       SelectedItem="{Binding ModuloActivo, Mode=TwoWay}">
    <DockPanel Margin="16">
      <ui:FAInfoBar DockPanel.Dock="Top"
                    IsOpen="{Binding HayMensaje}"
                    Severity="{Binding SeveridadMensaje}"
                    Title="{Binding TituloMensaje}"
                    Message="{Binding TextoMensaje}"
                    IsClosable="True" />
      <ContentControl Content="{Binding PantallaActiva}" />
    </DockPanel>
  </ui:FANavigationView>
</UserControl>
```

### Confirmación crítica con `FAContentDialog`
```csharp
using Avalonia.Controls;
using FluentAvalonia.UI.Controls;

public static async Task<bool> ConfirmarAccionCriticaAsync(TopLevel topLevel, string titulo, string detalle)
{
    var dialogo = new FAContentDialog
    {
        Title = titulo,
        Content = detalle,
        PrimaryButtonText = "Confirmar",
        CloseButtonText = "Cancelar",
        DefaultButton = FAContentDialogButton.Close,
    };

    var resultado = await dialogo.ShowAsync(topLevel);
    return resultado == FAContentDialogResult.Primary;
}
```

## 4. Antipatrones a evitar

- **Escribir `<ui:NavigationView>` o `<ui:ContentDialog>` (sintaxis 2.x)**: en 3.1.0 los tipos reales son `FANavigationView`, `FAContentDialog`, `FAInfoBar`, etc.
- **Abrir dos `FAContentDialog` simultáneamente sobre el mismo `TopLevel`**: lanza excepción; serializar diálogos o cerrar el anterior antes de abrir otro.
- **Omitir `DefaultButton = FAContentDialogButton.Close` en acciones destructivas**: evita confirmaciones accidentales al presionar Enter.
