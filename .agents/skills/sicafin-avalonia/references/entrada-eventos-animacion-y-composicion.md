# Entrada, Eventos Enrutados, Accesibilidad, Animación, Medios y Hilo UI (Avalonia 12)

Namespaces principales: `Avalonia.Input`, `Avalonia.Interactivity`, `Avalonia.Automation`, `Avalonia.Animation`, `Avalonia.Animation.Easings`, `Avalonia.Media`, `Avalonia.Rendering.Composition`, `Avalonia.Threading`.

---

## 1. Teclado, Foco y `KeyBindings` (`Avalonia.Input`)

En aplicaciones de ventanilla y escritorio profesional, el flujo completo debe poder operarse sin ratón:

```xml
<UserControl.KeyBindings>
  <KeyBinding Gesture="F5" Command="{Binding ActualizarCommand}" />
  <KeyBinding Gesture="Ctrl+S" Command="{Binding GuardarCommand}" />
  <KeyBinding Gesture="Escape" Command="{Binding CancelarCommand}" />
</UserControl.KeyBindings>
```

- **Navegación por teclado y foco (`Avalonia.Input`)**:
  - `KeyboardNavigation.TabNavigation` (`KeyboardNavigationMode`: `Continue`, `Cycle`, `Local`, `Once`, `Contained`, `None`) en contenedores y diálogos.
  - `TabIndex` explícito solo cuando el orden visual difiere del orden en XAML; por defecto el orden lógico de XAML ya es predecible.
  - `IsTabStop="False"` en elementos decorativos o de solo lectura que no deben atrapar el foco.
  - Foco programático y direccional: `control.Focus(NavigationMethod.Directional)`, `TopLevel.GetTopLevel(control)?.FocusManager` (`IFocusManager`, `FindNextElementOptions`, `FocusChangingEventArgs`, `FocusChangedEventArgs`), `XYFocus` (`XYFocusNavigationModes`, `XYFocusNavigationStrategy`), `ICustomKeyboardNavigation` e `INavigableContainer`.
- **Botones por defecto/escape en formularios y diálogos**: usar `IsDefault="True"` (Enter) e `IsCancel="True"` (Escape) en `Button`.
- **Portapapeles y Drag & Drop en Avalonia 12 (cambio importante)**:
  - **`DataFormats` y `DataObject` ya NO funcionan en Avalonia 12** (son *no-op* legados).
  - Usar siempre **`DataFormat` / `DataFormat<T>`**, **`DataTransfer`** (`IDataTransfer` / `IAsyncDataTransfer`) y **`DataTransferItem`** (`IDataTransferItem` / `IAsyncDataTransferItem`) con sus extensiones (`DataTransferExtensions`, `AsyncDataTransferExtensions`) para `IClipboard` (`Avalonia.Input.Platform.ClipboardExtensions`, `ClipboardType`) y `DragDrop` (`DragEventArgs`, `DragDropEffects`).
- **Atajos de plataforma, entrada de texto y gestos**: `PlatformHotkeyConfiguration` y `KeyGestureFormatInfo` (`Avalonia.Input.Platform`), `TextInputOptions` (`TextInputContentType`, `TextInputReturnKeyType` en `Avalonia.Input.TextInput`) y `ScrollGestureRecognizer` / `SwipeGestureRecognizer` (`Avalonia.Input.GestureRecognizers`).
- **Puntero, cursores y cromo multiplataforma**: `PointerPressedEventArgs`, `PointerReleasedEventArgs`, `PointerWheelEventArgs`, `PointerPoint` / `PointerPointProperties`, `ContextRequestedEventArgs`, `Cursor` / `StandardCursorType`, `PhysicalKey` y **`WindowDecorationsElementRole`** (marca zonas de arrastre de barra de título o bordes sin hacks Win32).

---

## 2. Eventos Enrutados (`Avalonia.Interactivity`)

Avalonia soporta tres estrategias de enrutamiento (`RoutingStrategies`):
- **`Tunnel`**: viaja de la raíz (`Window`) hacia el control origen (ideal para atajos globales o interceptar teclas antes de que un hijo las consuma).
- **`Bubble`**: viaja del control origen hacia la raíz (comportamiento por defecto de `Click`, `KeyDown`, `PointerPressed`).
- **`Direct`**: solo se dispara en el control origen.

```csharp
using Avalonia.Input;
using Avalonia.Interactivity;

// Interceptar teclas en fase Tunnel (incluso si ya fueron marcadas como Handled)
control.AddHandler(
    InputElement.KeyDownEvent,
    AlPresionarTecla,
    RoutingStrategies.Tunnel,
    handledEventsToo: false);
```

- **Registrar un evento enrutado personalizado** (usar `CancelRoutedEventArgs` si el evento es cancelable; `EventRoute` y `RoutedEventRegistry` gestionan la propagación y el registro):

```csharp
public static readonly RoutedEvent<CancelRoutedEventArgs> ConfirmandoEvent =
    RoutedEvent.Register<MiControl, CancelRoutedEventArgs>(
        nameof(Confirmando),
        RoutingStrategies.Bubble);
```

---

## 3. Accesibilidad de Ventanilla (`Avalonia.Automation`, `.Peers`, `.Provider`)

### Propiedades declarativas (`Avalonia.Automation`)
- **`AutomationProperties.Name`**: obligatorio en botones solo-icono, `TextBox` sin etiqueta asociada y tablas `DataGrid`.
- **`AutomationProperties.LabeledBy`**: vincular etiquetas con campos (`AutomationProperties.LabeledBy="{Binding #EtiquetaCedula}"` o `Label.Target="{Binding #CajaCedula}"`).
- **`AutomationProperties.HelpText`**: instrucciones breves de formato o validación.
- **`AutomationProperties.AutomationId`**: identificador estable para lectores de pantalla (UIA en Windows) y pruebas.
- **`AutomationProperties.LiveSetting`** (`AutomationLiveSetting`: `Off`, `Polite`, `Assertive`): anunciar cambios dinámicos de estado (ej. resultado de búsqueda o error de caja).
- **`AutomationProperties.AccessibilityView`** (`AccessibilityView`: `Default`, `Raw`, `Control`, `Content`): excluir elementos puramente decorativos del árbol de accesibilidad.
- **`AutomationProperties.LandmarkType`** (`AutomationLandmarkType`) e **`IsOffscreenBehavior`**: estructurar regiones navegables y comportamiento fuera de pantalla.

### Peers y Proveedores UIA personalizados (controles propios)
- Sobrescribir `OnCreateAutomationPeer()` en controles personalizados devolviendo una subclase de `ControlAutomationPeer` (`Avalonia.Automation.Peers`) o `NoneAutomationPeer` si es decorativo.
- Controles complejos pueden implementar proveedores de `Avalonia.Automation.Provider`: `IInvokeProvider` (acción única), `IValueProvider` (valor texto), `IToggleProvider` (`ToggleState`), `ISelectionProvider` / `ISelectionItemProvider`, `IExpandCollapseProvider` (`ExpandCollapseState`), `IRangeValueProvider`, `IScrollProvider` (`ScrollAmount`).
- Peers estándar disponibles en Avalonia 12:
  - `Avalonia.Automation.Peers`: `ButtonAutomationPeer`, `TextBoxAutomationPeer`, `ComboBoxAutomationPeer`, `ListBoxAutomationPeer`, `TreeViewAutomationPeer`, `NumericUpDownAutomationPeer`, `DatePickerAutomationPeer`, `CalendarDatePickerAutomationPeer`, `SplitButtonAutomationPeer`, `ScrollViewerAutomationPeer`, `WindowAutomationPeer`, `NavigationPageAutomationPeer`, `DrawerPageAutomationPeer`, `TabbedPageAutomationPeer`, `PipsPagerAutomationPeer`, `TableViewRowAutomationPeer`, `UnrealizedElementAutomationPeer`.
  - `Avalonia.Controls.Automation.Peers`: `UserControlAutomationPeer`, `ExpanderAutomationPeer`, `ImageAutomationPeer`, `LabelAutomationPeer`, `ProgressBarAutomationPeer`, `RadioButtonAutomationPeer`, `SliderAutomationPeer`, `ThumbAutomationPeer`, `EmbeddableControlRootAutomationPeer`.

---

## 4. Hilo de UI (`Avalonia.Threading`)

Toda lectura/escritura de propiedades de controles o colecciones enlazadas debe ocurrir en el hilo de UI (`Dispatcher.UIThread`, implementa `IDispatcher`):

```csharp
using Avalonia.Threading;

if (Dispatcher.UIThread.CheckAccess())
    AplicarEstado(nuevoEstado);
else
    Dispatcher.UIThread.Post(() => AplicarEstado(nuevoEstado), DispatcherPriority.Normal);
```

- **`Post(...)`**: *fire-and-forget* seguro desde hilos de fondo (gRPC, timers, tareas en segundo plano). Verificar estado de liberación (`Volatile.Read(ref _liberado) == 0`) antes de mutar.
- **`InvokeAsync(...)`**: devuelve `DispatcherOperation` / `DispatcherOperation<T>` (`DispatcherOperationStatus`: `Pending`, `Executing`, `Completed`, `Aborted`) que se puede esperar con `await` o abortar si queda obsoleto.
- **Prioridades (`DispatcherPriority`) y `DispatcherPriorityAwaitable`**: usar `DispatcherPriority.Background` / `Loaded` / `ContextIdle` para trabajo no urgente (evita congelar entrada de teclado o renderizado).
- **Excepciones no controladas en hilo UI**: suscribir `Dispatcher.UIThread.UnhandledException` (`DispatcherUnhandledExceptionEventArgs`) y `UnhandledExceptionFilter` (`DispatcherUnhandledExceptionFilterEventArgs`) al iniciar la app para registrar fallos con trazabilidad antes de decidir recuperación o cierre limpio.
- **`AvaloniaSynchronizationContext`**: mantiene la afinidad al hilo UI después de `await` en ViewModels y vistas; en `SICAFIN.Escritorio` **no usar `ConfigureAwait(false)`** en comandos/métodos que actualizan propiedades observables o controles después del `await`.
- **`DispatcherTimer`**: temporizador integrado a la cola del `Dispatcher` (con `DispatcherPriority`); detener siempre en `Dispose()` o `OnDetachedFromVisualTree`.
- **Configuración en `AppBuilder`**: `DispatcherOptions` permite ajustar el comportamiento del `Dispatcher` en arranque.
- **Prohibido**: `.Result`, `.Wait()` o `Invoke(...)` síncrono desde callbacks que puedan reentrar al hilo UI (provoca *deadlock*).

---

## 5. Animaciones, Transiciones, Medios y Composición

### Transiciones, Animaciones y Easings (`Avalonia.Animation` / `Avalonia.Animation.Easings`)
Preferir `Transitions` ligeras para retroalimentación sutil sin bloquear la operación rápida de ventanilla:

```xml
<Border.Transitions>
  <Transitions>
    <DoubleTransition Property="Opacity" Duration="0:0:0.15" Easing="CubicEaseOut" />
    <BrushTransition Property="Background" Duration="0:0:0.12" />
  </Transitions>
</Border.Transitions>
```

- **Catálogo de transiciones integradas (`Avalonia.Animation`)**: `DoubleTransition`, `FloatTransition`, `IntegerTransition`, `BoolTransition`, `BrushTransition`, `ColorTransition`, `CornerRadiusTransition`, `ThicknessTransition`, `BoxShadowsTransition`, `EffectTransition`, `PointTransition`, `RelativePointTransition`, `SizeTransition`, `VectorTransition`, `TransformOperationsTransition`, `FontVariationSettingsTransition` (ejes de fuentes variables) y `InterpolatingTransitionBase<T>` para tipos propios.
- **Animaciones por fotogramas clave (`Animation` + `KeyFrames` + `Cue`)**: controlables mediante `IterationCount`, `PlaybackDirection`, `FillMode`, `PlayState`, `KeySpline` y **`PlaybackBehavior`** (en Avalonia 12 permite pausar automáticamente animaciones cuando `Visual.IsEffectivelyVisible` es `false` para ahorrar CPU/GPU).
- **Transiciones de página (`IPageTransition`, `IProgressPageTransition`)**: `CrossFade`, `PageSlide` (`SlideAxis`), `Rotate3DTransition`, `CompositePageTransition`.
- **Curvas de aceleración (`Avalonia.Animation.Easings`)**: `LinearEasing`, `CubicEase{In,Out,InOut}`, `QuadraticEase*`, `QuarticEase*`, `QuinticEase*`, `SineEase*`, `CircularEase*`, `ExponentialEase*`, `BackEase*`, `BounceEase*`, `ElasticEase*`, `SplineEasing` (curva Bézier cúbica personalizada) y **`SpringEasing`** (física de resorte en Avalonia 12).

### Dibujo eficiente, Tipografía y Renderizado (`Avalonia.Media` / `Avalonia.Media.Immutable`)
- **Tipografía financiera y legibilidad (`Avalonia.Media`)**:
  - Usar `FontFeature` / `FontFeatureCollection` (ej. cifras tabulares `tnum` en columnas de montos para alinear decimales verticalmente).
  - Ajustar nitidez en monitores Windows 100% DPI con `TextOptions` (`TextRenderingMode`, `TextHintingMode`, `BaselinePixelAlignment`) y `RenderOptions` (`EdgeMode`, `BitmapInterpolationMode`).
  - Para truncado de texto largo: `TextTrimming`, `TextTrailingTrimming`, `TextLeadingPrefixTrimming` y **`TextPathSegmentTrimming`** (`TextPathSegmentEllipsis`, nuevo en Avalonia 12: recorta rutas largas en el medio como `C:\...\reporte.pdf`).
  - Fuentes variables: `FontVariationSettings` / `FontVariation` (compatible con `FontVariationSettingsTransition`).
- **Pinceles, efectos y rendimiento**:
  - En controles con `Render(DrawingContext context)` personalizado, reutilizar instancias estáticas de `ImmutableSolidColorBrush` (`IImmutableSolidColorBrush`, seguro entre hilos), `ImmutablePen` y `StreamGeometry` para evitar asignaciones por cuadro (GC pressure).
  - Pinceles disponibles: `SolidColorBrush`, `LinearGradientBrush`, `RadialGradientBrush`, `ConicGradientBrush`, `ImageBrush`, `DrawingBrush`, `VisualBrush`; efectos: `BoxShadows`, `DropShadowEffect`, `BlurEffect`, y `BitmapCache` (`CacheMode`) para cachear subárboles complejos.
  - Para iconos vectoriales, usar `PathIcon` / `StreamGeometry` / `DrawingImage` o `Material.Icons.Avalonia` (ya instalado en SICAFIN) en lugar de mapas de bits pesados.
  - **Imágenes y captura (`Avalonia.Media.Imaging`)**: `Bitmap` (con `PngBitmapEncoderOptions` / `JpegBitmapEncoderOptions` de Avalonia 12 al guardar con `Bitmap.Save(stream, options)`), `RenderTargetBitmap` (renderizar un `Visual` a imagen), `WriteableBitmap`, `CroppedBitmap` y `BitmapBlendingMode`. Liberar (`Dispose()`) bitmaps creados dinámicamente.

### Composición GPU (`Avalonia.Rendering.Composition`)
- Cuando una animación requiere fluidez constante en el hilo de renderizado (independiente del hilo UI), usar `ElementComposition.GetElementVisual(control)` y `Compositor.CreateVector3KeyFrameAnimation()` / `CreateScalarKeyFrameAnimation()`.
- Mantener animaciones discretas y funcionales en software financiero/operativo; nunca introducir demoras artificiales en flujos de captura.
