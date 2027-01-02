# Paquetes y Namespaces de Avalonia 12 (`docs.avaloniaui.net/api`)

Catálogo completo de los **36 paquetes oficiales** y **namespaces** publicados en [API Reference | Avalonia Docs](https://docs.avaloniaui.net/api), con su clasificación operativa para **SICAFIN** (Windows escritorio, `.NET 10`, **solo marco MIT gratuito** según `Directory.Packages.props`).

---

## 1. Catálogo de Paquetes Oficiales (`docs.avaloniaui.net/api`)

### 1.1. Paquetes instalados y activos en SICAFIN (`Directory.Packages.props`)

| Paquete | Versión SICAFIN | URL oficial | Rol en SICAFIN |
|---|---|---|---|
| `Avalonia` | `12.2.2` | [packages/avalonia](https://docs.avaloniaui.net/api/packages/avalonia) | Núcleo multiplataforma: propiedades, layout, controles base, bindings, estilos, entrada, media y composición. |
| `Avalonia.Desktop` | `12.2.2` | [packages/avalonia-desktop](https://docs.avaloniaui.net/api/packages/avalonia-desktop) | Metapaquete de escritorio (Win32, macOS Native, X11/FreeDesktop y Skia) necesario para ejecutar en Windows. |
| `Avalonia.Fonts.Inter` | `12.2.2` | [packages/avalonia-fonts-inter](https://docs.avaloniaui.net/api/packages/avalonia-fonts-inter) | Fuente tipográfica Inter embebida (`.WithInterFont()` en `AppBuilder`) para consistencia visual sin depender de fuentes del SO. |
| `Avalonia.Controls.DataGrid` | `12.1.0` *(transitivo de `FluentAvaloniaUI 3.1.0`)* | — *(repo oficial MIT)* | Grilla tabular virtualizada con ordenamiento, redimensionado y columnas explícitas. |
| `Avalonia.Headless` | `12.2.2` | — *(núcleo headless)* | Motor de pruebas UI sin pantalla (`HeadlessUnitTestSession`) usado en SICAFIN junto con `xunit.v3` (no se distribuye en producción). |

### 1.2. Paquetes MIT oficiales opcionales o transitivos (evaluar antes de agregar por `DEC-88`)

| Paquete | URL oficial | Propósito y nota en SICAFIN |
|---|---|---|
| `Avalonia.Skia` | [packages/avalonia-skia](https://docs.avaloniaui.net/api/packages/avalonia-skia) | Backend de renderizado 2D basado en Skia (ya incluido transitivamente por `Avalonia.Desktop`). |
| `Avalonia.Themes.Fluent` | [packages/avalonia-themes-fluent](https://docs.avaloniaui.net/api/packages/avalonia-themes-fluent) | Tema Fluent oficial. En SICAFIN se usa `FluentAvaloniaUI 3.1.0` (`FluentAvaloniaTheme`); no duplicar encima salvo necesidad controlada. |
| `Avalonia.Controls.ColorPicker` | [packages/avalonia-controls-colorpicker](https://docs.avaloniaui.net/api/packages/avalonia-controls-colorpicker) | Selector de color MIT opcional (no requerido en SICAFIN). |
| `Avalonia.Markup.Xaml.Loader` | [packages/avalonia-markup-xaml-loader](https://docs.avaloniaui.net/api/packages/avalonia-markup-xaml-loader) | Carga dinámica de XAML en tiempo de ejecución (`AvaloniaRuntimeXamlLoader`). Evitar en producción; preferir XAML compilado. |
| `Avalonia.Win32.Interoperability` | [packages/avalonia-win32-interoperability](https://docs.avaloniaui.net/api/packages/avalonia-win32-interoperability) | Interop nativa Win32 (HWND/mensajes Windows). Solo si existe integración nativa inevitable. |
| `Avalonia.Headless.XUnit` | [packages/avalonia-headless-xunit](https://docs.avaloniaui.net/api/packages/avalonia-headless-xunit) | Runner headless para xUnit v2 (`[AvaloniaFact]`). En SICAFIN usamos `xunit.v3` 4.x con `HeadlessUnitTestSession` directamente. |
| `Avalonia.Headless.NUnit` | [packages/avalonia-headless-nunit](https://docs.avaloniaui.net/api/packages/avalonia-headless-nunit) | Runner headless para NUnit (SICAFIN usa xUnit v3). |
| `Avalonia.Headless.Vnc` | [packages/avalonia-headless-vnc](https://docs.avaloniaui.net/api/packages/avalonia-headless-vnc) | Exposición de sesiones headless vía VNC para depuración remota. |
| `AvaloniaUI.DiagnosticsSupport` | [packages/avaloniaui-diagnosticssupport](https://docs.avaloniaui.net/api/packages/avaloniaui-diagnosticssupport) | Puente entre la app y *AvaloniaUI Developer Tools* (solo desarrollo). |
| `AvaloniaUI.DiagnosticsSupport.HotReload` | [packages/avaloniaui-diagnosticssupport-hotreload](https://docs.avaloniaui.net/api/packages/avaloniaui-diagnosticssupport-hotreload) | Soporte de Hot Reload XAML/C# en desarrollo. |

### 1.3. Paquetes de otras plataformas (NO aplican en SICAFIN Windows)

| Paquete | URL oficial | Plataforma |
|---|---|---|
| `Avalonia.Android` | [packages/avalonia-android](https://docs.avaloniaui.net/api/packages/avalonia-android) | Android |
| `Avalonia.iOS` | [packages/avalonia-ios](https://docs.avaloniaui.net/api/packages/avalonia-ios) | iOS |
| `Avalonia.Browser` | [packages/avalonia-browser](https://docs.avaloniaui.net/api/packages/avalonia-browser) | WebAssembly / Navegador |
| `Avalonia.Native` | [packages/avalonia-native](https://docs.avaloniaui.net/api/packages/avalonia-native) | macOS (incluido en `Avalonia.Desktop`) |
| `Avalonia.X11` | [packages/avalonia-x11](https://docs.avaloniaui.net/api/packages/avalonia-x11) | Linux X11 (incluido en `Avalonia.Desktop`) |
| `Avalonia.FreeDesktop` | [packages/avalonia-freedesktop](https://docs.avaloniaui.net/api/packages/avalonia-freedesktop) | Linux FreeDesktop / DBus |
| `Avalonia.Wayland` | [packages/avalonia-wayland](https://docs.avaloniaui.net/api/packages/avalonia-wayland) | Linux Wayland |
| `Avalonia.LinuxFramebuffer` | [packages/avalonia-linuxframebuffer](https://docs.avaloniaui.net/api/packages/avalonia-linuxframebuffer) | Linux embebido / Framebuffer |

### 1.4. Paquetes comerciales / Avalonia Accelerate (**PROHIBIDOS en SICAFIN**)

> **Regla estricta (`Directory.Packages.props` — «solo marco MIT gratuito»):** Estos paquetes aparecen en `docs.avaloniaui.net/api`, pero pertenecen a **Avalonia Accelerate** (licencia comercial) o controles propietarios. **Nunca instalarlos ni sugerir sus APIs en SICAFIN.**

| Paquete comercial | URL oficial | Qué hace / Alternativa en SICAFIN |
|---|---|---|
| `Avalonia.Controls.Charts` | [packages/avalonia-controls-charts](https://docs.avaloniaui.net/api/packages/avalonia-controls-charts) | Gráficos financieros, KPIs, series cartesianas, waterfall, Pareto y mapas. **Vital para dashboards SICAFIN** (ver `references/charts-y-visualizacion.md`); requiere licencia/registro previo en `docs/LICENCIAS_TERCEROS.md` y `Directory.Packages.props` (`DEC-88`) antes de instalar. |
| `Avalonia.Controls.Documents` | [packages/avalonia-controls-documents](https://docs.avaloniaui.net/api/packages/avalonia-controls-documents) | Modelo `FlowDocument` / texto enriquecido avanzado. Para texto simple usar `TextBlock` + `Inlines` (`Run`, `Bold`) del core MIT. |
| `Avalonia.Controls.Documents.Serialization.{Docx,Html,Pdf,Rtf,Xaml}` | [docx](https://docs.avaloniaui.net/api/packages/avalonia-controls-documents-serialization-docx) · [html](https://docs.avaloniaui.net/api/packages/avalonia-controls-documents-serialization-html) · [pdf](https://docs.avaloniaui.net/api/packages/avalonia-controls-documents-serialization-pdf) · [rtf](https://docs.avaloniaui.net/api/packages/avalonia-controls-documents-serialization-rtf) · [xaml](https://docs.avaloniaui.net/api/packages/avalonia-controls-documents-serialization-xaml) | Serializadores de `FlowDocument`. En SICAFIN los reportes PDF/Excel se generan en servidor con `QuestPDF` y `ClosedXML`. |
| `Avalonia.Controls.Markdown` | [packages/avalonia-controls-markdown](https://docs.avaloniaui.net/api/packages/avalonia-controls-markdown) | Renderizado Markdown comercial. |
| `Avalonia.Controls.MediaPlayer` / `.Abstractions` | [mediaplayer](https://docs.avaloniaui.net/api/packages/avalonia-controls-mediaplayer) · [abstractions](https://docs.avaloniaui.net/api/packages/avalonia-controls-mediaplayer-abstractions) | Reproducción nativa de audio/video comercial. |
| `Avalonia.Controls.PdfViewer` | [packages/avalonia-controls-pdfviewer](https://docs.avaloniaui.net/api/packages/avalonia-controls-pdfviewer) | Visor PDF comercial. En SICAFIN guardar con `StorageProvider` o abrir con `TopLevel.Launcher.LaunchFileAsync(...)`. |
| `Avalonia.Controls.RichTextEditor` | [packages/avalonia-controls-richtexteditor](https://docs.avaloniaui.net/api/packages/avalonia-controls-richtexteditor) | Editor WYSIWYG enriquecido comercial. |
| `Avalonia.Controls.TreeDataGrid` | [packages/avalonia-controls-treedatagrid](https://docs.avaloniaui.net/api/packages/avalonia-controls-treedatagrid) | Grilla jerárquica/tabular comercial en v12. En SICAFIN usar `Avalonia.Controls.DataGrid` 12.1.0 (MIT). |
| `Avalonia.Controls.VirtualKeyboard` | [packages/avalonia-controls-virtualkeyboard](https://docs.avaloniaui.net/api/packages/avalonia-controls-virtualkeyboard) | Teclado táctil en pantalla comercial. |
| `Avalonia.Controls.WebView` | [packages/avalonia-controls-webview](https://docs.avaloniaui.net/api/packages/avalonia-controls-webview) | Navegador embebido comercial. |

---

## 2. Mapa de Namespaces Core MIT (`docs.avaloniaui.net/api`)

### 2.1. Núcleo, Colecciones, Hilos y Utilidades
- [`Avalonia`](https://docs.avaloniaui.net/api/avalonia): `Application`, `AvaloniaObject`, `AvaloniaProperty`, `StyledProperty<T>`, `DirectProperty<TOwner, TValue>`, `AttachedProperty<T>`, `Visual`, `Point`, `Size`, `Rect`, `Thickness`, `CornerRadius`, `AppBuilder`.
- [`Avalonia.Collections`](https://docs.avaloniaui.net/api/avalonia/collections) / [`Avalonia.Collections.Pooled`](https://docs.avaloniaui.net/api/avalonia/collections/pooled): `AvaloniaList<T>`, `AvaloniaDictionary<TKey, TValue>`, `PooledList<T>`.
- [`Avalonia.Threading`](https://docs.avaloniaui.net/api/avalonia/threading): `Dispatcher.UIThread`, `DispatcherPriority`, `DispatcherTimer`.
- [`Avalonia.Logging`](https://docs.avaloniaui.net/api/avalonia/logging): `Logger`, `LogEventLevel`, `LogArea`.
- [`Avalonia.Metadata`](https://docs.avaloniaui.net/api/avalonia/metadata): `[Content]`, `[TemplateContent]`, `[DependsOn]`, `[XmlnsDefinition]`.
- [`Avalonia.Reactive`](https://docs.avaloniaui.net/api/avalonia/reactive) / [`Avalonia.Utilities`](https://docs.avaloniaui.net/api/avalonia/utilities): `AnonymousObserver<T>`, `WeakEventHandlerManager`, `MathUtilities`.

### 2.2. Controles, Layouts, Plantillas y Árboles
- [`Avalonia.Controls`](https://docs.avaloniaui.net/api/avalonia/controls): `Window`, `UserControl`, `TopLevel`, `Grid`, `DockPanel`, `StackPanel`, `WrapPanel`, `Border`, `TextBox`, `TextBlock`, `Button`, `ComboBox`, `ListBox`, `ItemsControl`, `VirtualizingStackPanel`, `ScrollViewer`, `Flyout`, `ToolTip`, `DataGrid`.
- [`Avalonia.Controls.ApplicationLifetimes`](https://docs.avaloniaui.net/api/avalonia/controls/applicationlifetimes): `IClassicDesktopStyleApplicationLifetime`, `ShutdownMode`, `ShutdownRequestedEventArgs`.
- [`Avalonia.Controls.Primitives`](https://docs.avaloniaui.net/api/avalonia/controls/primitives), [`PopupPositioning`](https://docs.avaloniaui.net/api/avalonia/controls/primitives/popuppositioning), [`Converters`](https://docs.avaloniaui.net/api/avalonia/controls/primitives/converters): `TemplatedControl`, `Popup`, `ScrollBar`, `TabStrip`, `ToggleButton`, `FlyoutBase`, `AdornerLayer`, `OverlayLayer`.
- [`Avalonia.Controls.Presenters`](https://docs.avaloniaui.net/api/avalonia/controls/presenters) / [`Templates`](https://docs.avaloniaui.net/api/avalonia/controls/templates) / [`Generators`](https://docs.avaloniaui.net/api/avalonia/controls/generators): `ContentPresenter`, `ItemsPresenter`, `ScrollContentPresenter`, `TextPresenter`, `TableViewCellsPresenter`, `TableViewColumnHeadersPresenter`, `IDataTemplate`, `FuncDataTemplate<T>`, `ItemContainerGenerator`.
- [`Avalonia.Controls.Selection`](https://docs.avaloniaui.net/api/avalonia/controls/selection): `SelectionModel<T>`, `ISelectionModel`.
- [`Avalonia.Controls.Notifications`](https://docs.avaloniaui.net/api/avalonia/controls/notifications): `WindowNotificationManager`, `Notification`, `NotificationType`.
- [`Avalonia.Controls.Documents`](https://docs.avaloniaui.net/api/avalonia/controls/documents):
  - **Núcleo MIT** (inlines de `TextBlock` / `SelectableTextBlock`, disponibles en `Avalonia 12.2.2`): `TextElement`, `Inline`, `InlineCollection`, `Run`, `Span`, `Bold`, `Italic`, `Underline`, `LineBreak`, `InlineUIContainer`.
  - **Paquete comercial `Avalonia.Controls.Documents`** *(no instalado en SICAFIN)*: `FlowDocument`, `FlowDocumentBuilder`, `Block`/`Paragraph`/`Section`/`List`/`Table`, `PageBand`/`PageSizes`, `Footnote`, `Rich*` (`RichRun`, `RichHyperlink`, `RichImage`, `RichPageNumberField`) y bloques `Markdown*`.
- [`Avalonia.Controls.Shapes`](https://docs.avaloniaui.net/api/avalonia/controls/shapes): `Path`, `Rectangle`, `Ellipse`, `Line`, `Polygon`, `Polyline`.
- [`Avalonia.Controls.Chrome`](https://docs.avaloniaui.net/api/avalonia/controls/chrome), [`Converters`](https://docs.avaloniaui.net/api/avalonia/controls/converters), [`Metadata`](https://docs.avaloniaui.net/api/avalonia/controls/metadata) (`[PseudoClasses]`, `[TemplatePart]`), [`Mixins`](https://docs.avaloniaui.net/api/avalonia/controls/mixins), [`Models`](https://docs.avaloniaui.net/api/avalonia/controls/models), [`Platform`](https://docs.avaloniaui.net/api/avalonia/controls/platform), [`Rendering`](https://docs.avaloniaui.net/api/avalonia/controls/rendering), [`Utils`](https://docs.avaloniaui.net/api/avalonia/controls/utils) (`AncestorFinder`, `ISelectionAdapter` para `AutoCompleteBox`).
- [`Avalonia.Layout`](https://docs.avaloniaui.net/api/avalonia/layout), [`Avalonia.LogicalTree`](https://docs.avaloniaui.net/api/avalonia/logicaltree) (`ILogical`, `ILogicalRoot`, `LogicalExtensions`, `IChildIndexProvider`, `ControlLocator`, `LogicalTreeAttachmentEventArgs`), [`Avalonia.VisualTree`](https://docs.avaloniaui.net/api/avalonia/visualtree) (`VisualExtensions`: `FindAncestorOfType<T>`, `FindDescendantOfType<T>`, `GetVisualDescendants`; `TransformedBounds`, `VisualLocator`).

### 2.3. Datos, XAML, Estilos y Temas
- [`Avalonia.Data`](https://docs.avaloniaui.net/api/avalonia/data), [`Converters`](https://docs.avaloniaui.net/api/avalonia/data/converters), [`Core`](https://docs.avaloniaui.net/api/avalonia/data/core), [`Core.Parsers`](https://docs.avaloniaui.net/api/avalonia/data/core/parsers), [`Core.Plugins`](https://docs.avaloniaui.net/api/avalonia/data/core/plugins): `Binding`, `BindingMode`, `BindingPriority`, `DataValidationException`, `FuncValueConverter<TIn, TOut>`, `BoolConverters`, `ObjectConverters`, `StringConverters`.
- [`Avalonia.Markup.Xaml`](https://docs.avaloniaui.net/api/avalonia/markup/xaml), [`Converters`](https://docs.avaloniaui.net/api/avalonia/markup/xaml/converters), [`Diagnostics`](https://docs.avaloniaui.net/api/avalonia/markup/xaml/diagnostics), [`MarkupExtensions`](https://docs.avaloniaui.net/api/avalonia/markup/xaml/markupextensions), [`CompiledBindings`](https://docs.avaloniaui.net/api/avalonia/markup/xaml/markupextensions/compiledbindings), [`Styling`](https://docs.avaloniaui.net/api/avalonia/markup/xaml/styling), [`Templates`](https://docs.avaloniaui.net/api/avalonia/markup/xaml/templates), [`Avalonia.Markup.Parsers`](https://docs.avaloniaui.net/api/avalonia/markup/parsers).
- [`Avalonia.Styling`](https://docs.avaloniaui.net/api/avalonia/styling), [`Avalonia.Themes.Fluent`](https://docs.avaloniaui.net/api/avalonia/themes/fluent), [`Avalonia.Media.Themes.Simple`](https://docs.avaloniaui.net/api/avalonia/media/themes/simple), [`Avalonia.Fonts.Inter`](https://docs.avaloniaui.net/api/avalonia/fonts/inter): `Style`, `ControlTheme`, `ThemeVariant`, `Setter`.

### 2.4. Entrada, Interactividad, Accesibilidad y Animación
- [`Avalonia.Input`](https://docs.avaloniaui.net/api/avalonia/input), [`GestureRecognizers`](https://docs.avaloniaui.net/api/avalonia/input/gesturerecognizers), [`Platform`](https://docs.avaloniaui.net/api/avalonia/input/platform), [`Raw`](https://docs.avaloniaui.net/api/avalonia/input/raw), [`TextInput`](https://docs.avaloniaui.net/api/avalonia/input/textinput): `KeyGesture`, `KeyBinding`, `IClipboard`, `IFocusManager`, `DragDrop`, `KeyboardNavigation`.
- [`Avalonia.Interactivity`](https://docs.avaloniaui.net/api/avalonia/interactivity): `RoutedEvent`, `RoutedEventArgs`, `RoutingStrategies` (`Direct`, `Tunnel`, `Bubble`).
- [`Avalonia.Automation`](https://docs.avaloniaui.net/api/avalonia/automation), [`Peers`](https://docs.avaloniaui.net/api/avalonia/automation/peers), [`Provider`](https://docs.avaloniaui.net/api/avalonia/automation/provider), [`Avalonia.Controls.Automation.Peers`](https://docs.avaloniaui.net/api/avalonia/controls/automation/peers): `AutomationProperties`, `AutomationPeer`.
- [`Avalonia.Animation`](https://docs.avaloniaui.net/api/avalonia/animation), [`Easings`](https://docs.avaloniaui.net/api/avalonia/animation/easings): `Animation`, `KeyFrame`, `Transitions`, `DoubleTransition`, `CubicEaseOut`.

### 2.5. Medios, Almacenamiento, Composición y Diagnóstico
- [`Avalonia.Media`](https://docs.avaloniaui.net/api/avalonia/media), [`Fonts`](https://docs.avaloniaui.net/api/avalonia/media/fonts), [`Fonts.Tables.Cmap`](https://docs.avaloniaui.net/api/avalonia/media/fonts/tables/cmap), [`Imaging`](https://docs.avaloniaui.net/api/avalonia/media/imaging), [`Immutable`](https://docs.avaloniaui.net/api/avalonia/media/immutable), [`TextFormatting`](https://docs.avaloniaui.net/api/avalonia/media/textformatting), [`TextFormatting.Unicode`](https://docs.avaloniaui.net/api/avalonia/media/textformatting/unicode), [`Transformation`](https://docs.avaloniaui.net/api/avalonia/media/transformation).
- [`Avalonia.Platform`](https://docs.avaloniaui.net/api/avalonia/platform), [`Storage`](https://docs.avaloniaui.net/api/avalonia/platform/storage), [`Storage.FileIO`](https://docs.avaloniaui.net/api/avalonia/platform/storage/fileio), [`Surfaces`](https://docs.avaloniaui.net/api/avalonia/platform/surfaces): `AssetLoader`, `IStorageProvider`, `ILauncher`, `IStorageFile`.
- [`Avalonia.Rendering`](https://docs.avaloniaui.net/api/avalonia/rendering), [`Composition`](https://docs.avaloniaui.net/api/avalonia/rendering/composition) (`Animations`, `Drawing`, `Expressions`, `Server`, `Transport`), [`SceneGraph`](https://docs.avaloniaui.net/api/avalonia/rendering/scenegraph), [`Avalonia.Skia`](https://docs.avaloniaui.net/api/avalonia/skia) (`Helpers`), [`Avalonia.Visuals.Platform`](https://docs.avaloniaui.net/api/avalonia/visuals/platform).
- [`Avalonia.Diagnostics`](https://docs.avaloniaui.net/api/avalonia/diagnostics), [`Avalonia.Controls.Diagnostics`](https://docs.avaloniaui.net/api/avalonia/controls/diagnostics), [`Avalonia.Controls.Embedding`](https://docs.avaloniaui.net/api/avalonia/controls/embedding) (`Offscreen`), [`Avalonia.Controls.Remote`](https://docs.avaloniaui.net/api/avalonia/controls/remote), [`Avalonia.DesignerSupport*`](https://docs.avaloniaui.net/api/avalonia/designersupport), [`AvaloniaUI.DiagnosticsProtocol*`](https://docs.avaloniaui.net/api/avaloniaui/diagnosticsprotocol), [`AvaloniaUI.DiagnosticsSupport*`](https://docs.avaloniaui.net/api/avaloniaui/diagnosticssupport).

### 2.6. Namespaces excluidos en SICAFIN (resumen rápido)
- **Comerciales Accelerate (no usados en SICAFIN)**: `Avalonia.Controls.Documents.{Imaging,Primitives*,Serialization*,TextModel*,Undo}`, `Avalonia.Controls.MediaPlayer.Abstractions`, `Avalonia.Controls.OAuth2*`, `Avalonia.Controls.Pdf.*`, `Avalonia.Controls.Models.TreeDataGrid`. *(Nota: `Avalonia.Controls.Charts` sí está cubierto en `references/charts-y-visualizacion.md` por su relevancia para dashboards SICAFIN, sujeto a licencia/registro `DEC-88`.)*
- **Otras plataformas / GPU bajo nivel**: `Avalonia.Android*`, `Avalonia.iOS`, `Avalonia.Browser`, `Avalonia.Controls.Gtk`, `Avalonia.Controls.Macios.*`, `Avalonia.FreeDesktop.DBus`, `Tmds.DBus.Protocol`, `Avalonia.LinuxFramebuffer*`, `Avalonia.Wayland*`, `Avalonia.X11*`, `Avalonia.Metal`, `Avalonia.Skia.Metal`, `Avalonia.OpenGL*`, `Avalonia.Vulkan*`.
- **Obsoletos / internos compilador**: `Avalonia.Dialogs*`, `Avalonia.Markup.Xaml.XamlIl.*`, `Avalonia.MicroCom`, `CompiledAvaloniaXaml`, `CoreRPC.Utility`, `XamlX.*`, `global`.
