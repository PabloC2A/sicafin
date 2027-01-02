---
name: sicafin-avalonia
description: "Trigger: Avalonia, Avalonia 12, axaml, x:DataType, CompiledBindings, DataGrid, TableView, FlexPanel, ContainerQuery, Charts, CartesianChart, ComboChart, KpiCard, WaterfallSeries, StorageProvider, DataTransfer, Dispatcher.UIThread, Avalonia.Headless, HeadlessUnitTestSession, StyledProperty, GeneratedStyledProperty, ControlTheme, RoutedEvent, AutomationProperties, paquetes Avalonia, namespaces Avalonia, API Avalonia. Guía completa de diseño, API, paquetes, namespaces, gráficos y pruebas con Avalonia 12.2.2, DataGrid 12.1.0 y Avalonia.Headless 12.2.2 en C# 14/.NET 10."
license: Apache-2.0
metadata:
  author: "PabloC2A"
  version: "2.1"
---

## Activation Contract

Diseña, implementa, optimiza y prueba interfaces de escritorio profesionales en C# 14 / .NET 10 con **`Avalonia` 12.2.2**, **`Avalonia.Desktop` 12.2.2**, **`Avalonia.Fonts.Inter` 12.2.2**, **`Avalonia.Controls.DataGrid` 12.1.0** (transitivo de `FluentAvaloniaUI 3.1.0`) y **`Avalonia.Headless` 12.2.2** (más referencia completa de **`Avalonia.Controls.Charts`** para tableros financieros SICAFIN bajo `DEC-88`). Fuentes: [API Reference | Avalonia Docs](https://docs.avaloniaui.net/api) (36 paquetes y namespaces oficiales) y XML docs compilados en `net10.0`.

## Hard Rules

- **Usar siempre `x:DataType` y *Compiled Bindings* de Avalonia 12** (`AvaloniaUseCompiledBindingsByDefault=true`): declarar `x:DataType` en cada vista y en cada `DataTemplate`; usar casts explícitos `$parent[Tipo].((vm:TipoVm)DataContext).Propiedad` y negación inline `{Binding !EstaCargando}`. En código C# nuevo usar `CompiledBinding` (o `ReflectionBinding` solo si es inevitable), nunca `new Binding(...)` legado de Avalonia 11.
- **No usar APIs eliminadas o inactivas de Avalonia 11**:
  - **Portapapeles y Drag & Drop**: `DataFormats` y `DataObject` ya no hacen nada en Avalonia 12; usar siempre `DataFormat<T>`, `DataTransfer` (`IDataTransfer`/`IAsyncDataTransfer`) y `DataTransferItem`.
  - **Diálogos de archivo**: `OpenFileDialog`/`SaveFileDialog` (`Avalonia.Dialogs`) fueron eliminados; usar siempre `TopLevel.GetTopLevel(visual)?.StorageProvider` (`OpenFilePickerAsync`, `SaveFilePickerAsync`, `SaveFilePickerWithResultAsync`), `Clipboard`, `Launcher`, `FocusManager` y `Screens`.
- **Respetar la frontera de licencias de SICAFIN (`Directory.Packages.props` / `DEC-88`)**: `docs.avaloniaui.net/api` mezcla APIs MIT con paquetes comerciales de *Avalonia Accelerate* (`Documents`/FlowDocument y serializadores, `Markdown`, `MediaPlayer`, `PdfViewer`, `RichTextEditor`, `TreeDataGrid`, `VirtualKeyboard`, `WebView`, `OAuth2*`) y backends de otras plataformas (`Android`, `iOS`, `Browser`, `X11`, `Wayland`, `LinuxFramebuffer`, `Gtk`, `Macios`, `Metal`, `Vulkan`, `OpenGL`); **no instalarlos ni sugerirlos**. Para **`Avalonia.Controls.Charts`** (dashboards financieros SICAFIN), confirmar licencia y registro en `docs/LICENCIAS_TERCEROS.md` y `Directory.Packages.props` antes de agregar el paquete.
- **Propiedades, estilos y responsividad en Avalonia 12 + C# 14**: preferir los *source generators* (`[GeneratedStyledProperty]`, `[GeneratedDirectProperty]`, `[GeneratedAttachedProperty]` sobre miembros `partial`) o el registro clásico `StyledProperty<T>`/`DirectProperty<TOwner, TValue>`, usando `SetCurrentValue(...)` al actualizar valores internamente sin destruir bindings externos. Usar `ControlTheme` para plantillas completas, `Style` para variaciones, `ContainerQuery` para layouts responsivos sin `SizeChanged` en C# y `{DynamicResource}` para colores sensibles a `ThemeVariant` (`Light`/`Dark`).
- **Garantizar virtualización y rendimiento**: usar `DataGrid` (`AutoGenerateColumns="False"`), `TableView` (solo lectura ligera en Avalonia 12), `ListBox` o `ItemsControl` con `VirtualizingStackPanel`; nunca encerrarlos en `<ScrollViewer>` ni en una fila `Grid` con altura `Auto`. En `SelectionModel<T>` masivo usar `BatchUpdate()`; en `Render` reutilizar `ImmutableSolidColorBrush`/`ImmutablePen`.
- **Respetar el hilo UI (`Avalonia.Threading`) y el ciclo de vida (`ApplicationLifetimes`)**: despachar desde hilos secundarios con `Dispatcher.UIThread.Post(...)` / `InvokeAsync(...)`, jamás `.Result`/`.Wait()`. **No usar `ConfigureAwait(false)`** en comandos/métodos de UI o ViewModels que actualizan propiedades observables tras `await` (`AvaloniaSynchronizationContext`). Suscribir `Dispatcher.UIThread.UnhandledException`, limpiar recursos en `OnDetachedFromVisualTree` y cerrar ordenadamente en `IClassicDesktopStyleApplicationLifetime.ShutdownRequested` / `Exit`.
- **Operación completa por teclado, tipografía financiera y accesibilidad**: configurar `KeyBindings`, `AccessText` (`_`), `TextSearch`, `KeyboardNavigation`, `AutomationProperties` (`Name`, `LabeledBy`, `AutomationId`, `LiveSetting`, `AccessibilityView`) y `FontFeature` (`tnum`) en columnas numéricas.
- **Probar sin pantalla con `Avalonia.Headless` 12.2.2 en `xunit.v3`**: compartir una sola `HeadlessUnitTestSession` por ensamblado (no usar `Avalonia.Headless.XUnit` de xUnit v2), ejecutar interacciones dentro de `session.Dispatch(...)` y drenar layout/bindings con `Dispatcher.UIThread.RunJobs()`.
- **Cuándo SÍ vs cuándo NO usar Avalonia**: ideal para aplicaciones de escritorio nativas rápidas (finanzas, ventanilla, ERP, tablas densas, teclado completo, *offline/LAN*); **no usar** si el requisito principal es acceso web público sin instalación en navegadores móviles.

## Decision Gates

| Necesidad | Leer |
|---|---|
| Catálogo completo de los 36 paquetes y todos los namespaces de `docs.avaloniaui.net/api` (MIT activo, opcional, otra plataforma, comercial prohibido) | `references/paquetes-y-namespaces.md` |
| `[GeneratedStyledProperty]`/`Direct`/`Attached`, `SetCurrentValue`, `CompiledBinding` vs `ReflectionBinding`, gramática de bindings, conversores (`Data`/`Controls`/`Primitives`), `Style`, `ControlTheme`, `ContainerQuery`, `ThemeVariant` y `AssetLoader` | `references/propiedades-estilos-y-xaml.md` |
| Layouts (`Grid`/`DockPanel`/`FlexPanel`/`UniformGrid`), `TableView`, `DataGrid 12.1.0`, virtualización, `SelectionModel<T>` (`BatchUpdate`), `Templates`/`ViewLocator`, `Primitives`/`PopupPositioning`, `Notifications` y `TopLevel`/`StorageProvider` (`SaveFilePickerWithResultAsync`) | `references/controles-layout-y-datagrid.md` |
| `KeyBindings`, foco/`XYFocus`, `DataFormat<T>`/`DataTransfer`, `RoutedEvent`/`CancelRoutedEventArgs`, `Automation`/`Peers`/`Provider`, `Dispatcher.UIThread` (`AvaloniaSynchronizationContext`, `UnhandledException`), `Animation`/`SpringEasing`, `Media` (`tnum`, `TextOptions`, `TextPathSegmentTrimming`, `BitmapEncoderOptions`) y `Composition` | `references/entrada-eventos-animacion-y-composicion.md` |
| `AppBuilder`, `ApplicationLifetimes` (`IClassicDesktopStyleApplicationLifetime`, `IActivatableLifetime`, `ShutdownRequested`/`Exit`), `Avalonia.Headless 12.2.2` (`HeadlessWindowExtensions`), `Avalonia.Logging`, `ToolTipDiagnostics` y antipatrones de Avalonia 12 | `references/headless-diagnostico-y-ciclo-de-vida.md` |
| Gráficos financieros, KPIs, dashboards, series cartesianas, waterfall, Pareto, varianza, anotaciones y exportación (`Avalonia.Controls.Charts`) | `references/charts-y-visualizacion.md` |
| Controles Fluent WinUI 3 (`FANavigationView`, `FAContentDialog`, `FAInfoBar`, `FACommandBar`) | `.agents/skills/sicafin-fluentavalonia/SKILL.md` |
| Reglas arquitectónicas y gRPC de `SICAFIN.Escritorio` | `.agents/skills/sicafin-frontend-avalonia/SKILL.md` |
| ViewModels con `CommunityToolkit.Mvvm 8.4.2` | `.agents/skills/sicafin-mvvm/SKILL.md` |

## Execution Steps

1. Si hay duda de paquete o namespace, validar primero en `references/paquetes-y-namespaces.md` (y regla `DEC-88` para `Avalonia.Controls.Charts`).
2. Cargar únicamente las referencias de *Decision Gates* necesarias para la tarea en curso.
3. Implementar la vista `.axaml` con `x:DataType` en raíz y `DataTemplate`, layout con virtualización preservada, `KeyBindings` y `AutomationProperties`, manteniendo el *code-behind* mínimo (`InitializeComponent()` y adaptadores `TopLevel`).
4. Validar con `dotnet build -warnaserror` (cero advertencias `AVLN*`) y pruebas deterministas en `Avalonia.Headless` 12.2.2 (`HeadlessUnitTestSession` + `Dispatcher.UIThread.RunJobs()`).

## Output Contract

Código `.axaml` y C# 14 usando APIs actuales de Avalonia 12.2.2 (bindings compilados `x:DataType`, sin APIs legadas de v11 ni paquetes fuera de licencia), accesibilidad y teclado verificados, limpieza de ciclo de vida y pruebas `Avalonia.Headless` deterministas en verde.

## References

- `references/paquetes-y-namespaces.md`
- `references/propiedades-estilos-y-xaml.md`
- `references/controles-layout-y-datagrid.md`
- `references/entrada-eventos-animacion-y-composicion.md`
- `references/headless-diagnostico-y-ciclo-de-vida.md`
- `references/charts-y-visualizacion.md`
- `.agents/skills/sicafin-fluentavalonia/SKILL.md`
- `.agents/skills/sicafin-frontend-avalonia/SKILL.md`
- `.agents/skills/sicafin-mvvm/SKILL.md`
