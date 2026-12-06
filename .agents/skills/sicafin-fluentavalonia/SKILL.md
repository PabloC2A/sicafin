---
name: sicafin-fluentavalonia
description: "Trigger: FluentAvalonia, FluentAvaloniaUI, FluentAvaloniaTheme, FANavigationView, FAContentDialog, FAInfoBar, FACommandBar, FABreadcrumbBar, FAItemsRepeater, FAFrame. Enseña cuándo, dónde y cómo usar FluentAvaloniaUI 3.1.0 en Avalonia 12 / C# 14."
license: Apache-2.0
metadata:
  author: "PabloC2A"
  version: "1.0"
---

## Activation Contract

Diseña, implementa y revisa interfaces Fluent Design (WinUI 3 style) sobre Avalonia 12.2.0 / .NET 10 con **`FluentAvaloniaUI` 3.1.0** (`net10.0`). Fuentes: XML docs compilados de `FluentAvalonia.xml` 3.1.0 (1697 miembros, 227 tipos, 0 obsoletos).

## Hard Rules

- **En FluentAvaloniaUI 3.1.0 los controles llevan prefijo `FA*`** (`FANavigationView`, `FAContentDialog`, `FAInfoBar`, `FACommandBar`, `FAComboBox`, `FABreadcrumbBar`, `FAFrame`, `FAItemsRepeater`, `FAMenuFlyout`, `FAInfoBadge`, `FADialogHost`, `FAFontIcon`, `FAImageIcon`). No usar nombres sin prefijo de 2.x (`NavigationView`, `ContentDialog`, `InfoBar`) porque rompen la compilación o chocan con controles base.
- **Registrar `FluentAvaloniaTheme` una sola vez en `App.axaml`** (`<sty:FluentAvaloniaTheme />`, `xmlns:sty="using:FluentAvalonia.Styling"`). No mezclar `FluentTheme` base de Avalonia encima del mismo árbol salvo que sea estrictamente necesario y controlado.
- **Usar `FAContentDialog` para confirmaciones modales y flujos cortos** (`ShowAsync(TopLevel?)` retornando `FAContentDialogResult`: `None`, `Primary`, `Secondary`); validar antes de cerrar en `PrimaryButtonClick` usando `args.Cancel = true` o `FADeferral` para validaciones asíncronas.
- **Usar `FAInfoBar` para retroalimentación no bloqueante en el lugar** (`Severity`: `Informational`, `Success`, `Warning`, `Error`, `IsOpen`, `IsClosable`): nunca abusar de modales para avisos informativos o errores de validación de formulario.
- **Usar `FANavigationView` para la carcasa principal** (`PaneDisplayMode`, `MenuItemsSource`, `FooterMenuItemsSource`, `SelectedItem`, `IsSettingsVisible`) enlazada a un catálogo de navegación en ViewModel en lugar de cablear eventos por nombre de control.
- **Cuándo SÍ vs cuándo NO usar FluentAvaloniaUI**: usar cuando querés controles de escritorio estilo WinUI 3 (`FANavigationView`, `FAContentDialog`, `FAInfoBar`, `FACommandBar`, `FABreadcrumbBar`) con soporte nativo de tema claro/oscuro y color de acento del SO; **no usar** si un control estándar de Avalonia (`Button`, `TextBox`, `CheckBox`, `DataGrid`) ya cubre la necesidad sin envoltorios extra.

## Decision Gates

| Necesidad | Leer |
|---|---|
| Catálogo verificado de controles `FA*` en 3.1.0, `FluentAvaloniaTheme`, `FANavigationView`, `FAContentDialog`, `FAInfoBar`, `FACommandBar` y antipatrones | `references/api-y-patrones.md` |
| Base de Avalonia 12.2.0, `DataGrid` y `Avalonia.Headless` | `.agents/skills/sicafin-avalonia/SKILL.md` |

## Execution Steps

1. Confirmar `FluentAvaloniaTheme` en `App.axaml` y usar el namespace `xmlns:ui="using:FluentAvalonia.UI.Controls"`.
2. Elegir el control `FA*` adecuado (`FANavigationView` para navegación, `FAInfoBar` para mensajes en línea, `FAContentDialog` para confirmaciones críticas, `FACommandBar` para barras de acción).
3. Enlazar propiedades con `x:DataType` (bindings compilados) y manejar cierres asíncronos con `FADeferral` cuando haya validación antes de confirmar.

## Output Contract

AXAML y C# 14 usando exclusivamente nombres `FA*` reales de `FluentAvaloniaUI 3.1.0`, con retroalimentación no bloqueante (`FAInfoBar`) y modales solo para decisiones críticas (`FAContentDialog`).

## References

- `references/api-y-patrones.md`
- `.agents/skills/sicafin-avalonia/SKILL.md`
