# Controles, Layout, Virtualización, DataGrid y Servicios TopLevel (Avalonia 12)

Namespaces principales: `Avalonia.Controls`, `Avalonia.Controls.Primitives`, `Avalonia.Controls.Selection`, `Avalonia.Controls.Notifications`, `Avalonia.Layout`, `Avalonia.Platform.Storage`, `Avalonia.VisualTree`.

---

## 1. Elección de Layout (`Avalonia.Controls` / `Avalonia.Layout`)

| Panel / Contenedor | Cuándo usarlo | Trampa a evitar |
|---|---|---|
| `Grid` | Formularios estructurados, paneles redimensionables (`RowDefinitions="Auto,*,Auto"`, `ColumnDefinitions="2*,*"`, `RowSpacing`/`ColumnSpacing`) + `GridSplitter` (`GridResizeBehavior`/`GridResizeDirection`). | No usar `Height="Auto"` en una fila que aloja un `DataGrid`/`ListBox` grande: le da altura infinita y rompe la virtualización. Usar `*`. |
| `DockPanel` | Carcasas de pantalla: barra superior (`Dock="Top"`), pie de estado (`Dock="Bottom"`), contenido principal con `LastChildFill="True"`. | El último hijo ocupa todo el espacio restante; no ponerlo antes de los elementos acoplados. |
| `StackPanel` / `ReversibleStackPanel` | Filas o columnas cortas de botones, etiquetas o campos (`Orientation`, `Spacing`). | Nunca alojar listas grandes dentro de un `StackPanel` (mide todos los hijos sin virtualizar). |
| `FlexPanel` *(Avalonia 12)* | Layouts tipo CSS FlexBox con `Flex` attached properties (`FlexDirection`, `FlexWrap`, `FlexJustifyContent`, `FlexAlignItems`, `FlexAlignContent`, `FlexBasis`). | No sustituye a `Grid` para formularios alineados por columnas rígidas. |
| `WrapPanel` / `UniformGrid` | Chips o tarjetas que saltan de línea (`WrapPanel`, `WrapPanelItemsAlignment`) o grillas de celdas idénticas (`UniformGrid` en `Avalonia.Controls.Primitives`, ideal para tarjetas KPI). | Sin virtualización por defecto; limitar a decenas de elementos. |
| `RelativePanel` / `Canvas` | Posicionamiento relativo entre hermanos (`RelativePanel`) o coordenadas absolutas (`Canvas`). | Evitar `Canvas` para UI responsiva de formularios. |
| `Border` / `Viewbox` / `LayoutTransformControl` / `ThemeVariantScope` | Decorador único (`Border`), escalado proporcional (`Viewbox`), transformación en layout (`LayoutTransformControl`) o aislamiento local de `ThemeVariant` claro/oscuro (`ThemeVariantScope`). | Solo aceptan un hijo (`Child`). |

- **Infraestructura `Avalonia.Layout`**: `Layoutable` (`EffectiveViewportChanged` / `EffectiveViewportChangedEventArgs` para reaccionar a visibilidad real dentro de un `ScrollViewer`), `HorizontalAlignment`, `VerticalAlignment`, `Orientation`, `ILayoutManager`, `LayoutHelper`, `LayoutInformation` y `LayoutExtensions`.

---

## 2. Catálogo de Controles MIT Clave (`Avalonia.Controls`) y Colecciones (`Avalonia.Collections`)

- **Entrada y selección**: `TextBox` (`TextChanging`, `TextChanged`, `PastingFromClipboard`), `MaskedTextBox`, `SelectableTextBlock`, `TextBlock`, `Label` (`Target` + tecla de acceso `Alt`), `AutoCompleteBox` (`AutoCompleteFilterMode`, `AutoCompleteFilterPredicate<T>`, `AutoCompleteSelector<T>`, `Populating`/`Populated`), `NumericUpDown` (`ButtonSpinner`), `ComboBox`, `CheckBox`, `RadioButton`, `ToggleSwitch`, `Slider` (`TickBar`), `Calendar`, `CalendarDatePicker`, `DatePicker`, `TimePicker`.
- **Acciones y menús**: `Button` (`ClickMode`, `IsDefault`, `IsCancel`), `RepeatButton`, `DropDownButton`, `SplitButton`, `ToggleSplitButton`, `HyperlinkButton`, `Menu`, `MenuItem` (`MenuItemToggleType`), `ContextMenu`, `MenuFlyout`, `Flyout` (`FlyoutShowMode`, `PlacementMode`), `ToolTip`, `HotKeyManager`, `CommandBar` *(en SICAFIN preferir `FACommandBar` de `FluentAvaloniaUI` para consistencia WinUI 3)*.
- **Navegación, estructura y progreso**: `TabControl`/`TabItem`, `SplitView` (`SplitViewDisplayMode`, `SplitViewPanePlacement`), `Expander`, `GroupBox`, `TransitioningContentControl`, `Carousel` (`ViewportFraction`, `VirtualizingCarouselPanel`), `PipsPager`, `ProgressBar`, `PathIcon`, `Image`, `Separator`, `DataValidationErrors`. En Avalonia 12 existen también `NavigationPage` (`INavigation`, `PageNavigationHost`), `ContentPage`, `DrawerPage`, `TabbedPage` y `CarouselPage` *(en SICAFIN la carcasa principal usa `FANavigationView` de `FluentAvaloniaUI`)*.
- **Tablas MIT**:
  - `DataGrid` (`Avalonia.Controls.DataGrid` 12.1.0): grilla completa con ordenamiento, reordenamiento, redimensionado y edición opcional.
  - `TableView` *(nuevo en Avalonia 12 core MIT: `TableView`, `TableViewColumn`, `TableViewRow`, `TableViewCell`)*: alternativa tabular ligera de solo lectura.
- **Ventanas y Win32**: `Window` (`WindowCloseReason`, `WindowClosingBehavior`, `WindowClosingEventArgs`, `WindowDecorations`, `WindowStartupLocation`, `WindowState`, `WindowTransparencyLevel`, `SizeToContent`, `Screens`, `WindowIcon`), `TrayIcon`, `Win32Properties` (`WindowCornerPreference`, `Win32HitTestValue`, `CustomWindowStylesCallback`, `CustomWndProcHookCallback`), `Design` (`Design.DataContext`, `Design.Width`, `Design.Height`).
- **Primitivas clave (`Avalonia.Controls.Primitives`)**: `TemplatedControl` (`TemplateAppliedEventArgs`), `HeaderedContentControl` / `HeaderedItemsControl` / `HeaderedSelectingItemsControl`, `SelectingItemsControl`, `RangeBase`, `ToggleButton`, `TabStrip`/`TabStripItem`, `AccessText` (subrayado `_A` para teclas `Alt` de ventanilla), `TextSearch` (propiedad adjunta para búsqueda por teclado en `ComboBox`/`ListBox`), `Popup`/`PopupRoot`/`FlyoutBase`/`PopupFlyoutBase` (posicionamiento avanzado con `PopupAnchor`, `PopupGravity`, `PopupPositionerConstraintAdjustment` y `CustomPopupPlacement`/`CustomPopupPlacementCallback` de `Avalonia.Controls.Primitives.PopupPositioning`), `AdornerLayer`/`OverlayLayer`/`VisualLayerManager`, `ScrollBar`/`ScrollBarVisibility`/`ILogicalScrollable`/`IScrollable`, `Thumb`/`Track`.
- **Colecciones notificables (`Avalonia.Collections`)**: `AvaloniaList<T>` (con `ResetBehavior.Reset` vs `ResetBehavior.Remove` al llamar `Clear()`), `AvaloniaDictionary<TKey, TValue>`, `IAvaloniaList<T>`, `IAvaloniaReadOnlyList<T>`, `NotifyCollectionChangedExtensions`.

---

## 3. Virtualización de Listas y `SelectionModel<T>`

- `ListBox` virtualiza por defecto usando `VirtualizingStackPanel`.
- `ItemsControl` expone eventos de ciclo de vida de contenedores virtualizados: `ContainerPrepared`, `ContainerIndexChanged` y `ContainerClearing` (útiles para suscribir/limpiar estado de ítems reciclados).
- `ItemsControl` **no** virtualiza por defecto: si supera ~50 elementos, configurar explícitamente:

```xml
<ItemsControl ItemsSource="{Binding Movimientos}">
  <ItemsControl.ItemsPanel>
    <ItemsPanelTemplate>
      <VirtualizingStackPanel />
    </ItemsPanelTemplate>
  </ItemsControl.ItemsPanel>
  <ItemsControl.ItemTemplate>
    <DataTemplate x:DataType="vm:MovimientoItem">
      <TextBlock Text="{Binding Detalle}" />
    </DataTemplate>
  </ItemsControl.ItemTemplate>
</ItemsControl>
```

- Para selección múltiple o avanzada desacoplada de la vista, usar `SelectionModel<T>` (`Avalonia.Controls.Selection`, `ISelectionModel`, `SelectionModelExtensions`) en el ViewModel enlazado a `ListBox.Selection`; al seleccionar/deseleccionar muchos elementos en lote, envolver en `using (Seleccion.BatchUpdate())` (`BatchUpdateOperation`) para emitir un solo evento `SelectionModelSelectionChangedEventArgs<T>`.

---

## 4. `DataGrid` 12.1.0 a Fondo (`Avalonia.Controls.DataGrid`)

Paquete MIT incluido transitivamente vía `FluentAvaloniaUI 3.1.0` en SICAFIN (`12.1.0`). Incluir sus estilos de tema en `App.axaml` (si no los provee ya el tema activo).

```xml
<DataGrid ItemsSource="{Binding Filas}"
          SelectedItem="{Binding FilaSeleccionada, Mode=TwoWay}"
          AutoGenerateColumns="False"
          IsReadOnly="True"
          SelectionMode="Single"
          CanUserReorderColumns="True"
          CanUserResizeColumns="True"
          CanUserSortColumns="True"
          GridLinesVisibility="Horizontal"
          HeadersVisibility="Column"
          AutomationProperties.Name="Movimientos de caja">
  <DataGrid.Columns>
    <DataGridTextColumn Header="Fecha"
                        Binding="{Binding Fecha, StringFormat='{}{0:yyyy-MM-dd}'}"
                        Width="110" />
    <DataGridTextColumn Header="Concepto"
                        Binding="{Binding Concepto}"
                        Width="*" />
    <DataGridTemplateColumn Header="Estado" Width="130" SortMemberPath="Estado">
      <DataGridTemplateColumn.CellTemplate>
        <DataTemplate x:DataType="vm:FilaMovimiento">
          <Border Padding="6,2" CornerRadius="4" VerticalAlignment="Center">
            <TextBlock Text="{Binding Estado}" />
          </Border>
        </DataTemplate>
      </DataGridTemplateColumn.CellTemplate>
    </DataGridTemplateColumn>
    <DataGridTextColumn Header="Monto"
                        Binding="{Binding MontoFormateado}"
                        Width="120" />
  </DataGrid.Columns>
</DataGrid>
```

### Reglas de rendimiento y UX en `DataGrid`
- Siempre `AutoGenerateColumns="False"` y columnas explícitas con `Width` definido (`*` en la columna elástica).
- Nunca colocar `DataGrid` dentro de `<ScrollViewer>` ni en una fila `Auto` de `Grid`.
- En `DataGridTemplateColumn`, declarar `x:DataType` en el `DataTemplate` y `SortMemberPath` si la columna debe ordenarse.
- Evitar lógica pesada o llamadas síncronas en `LoadingRow`; preferir propiedades precalculadas en el DTO/Item del ViewModel.

---

## 5. Controles Personalizados (`TemplatedControl` vs `UserControl`)

- **`UserControl`**: composición rápida de una pantalla o sub-vista ligada a un ViewModel específico (`x:DataType`).
- **`TemplatedControl`** (`Avalonia.Controls.Primitives`): control reutilizable sin aspecto fijo, estilizable vía `ControlTheme`.
- **Plantillas programáticas y ViewLocators (`Avalonia.Controls.Templates`)**: `IDataTemplate` (base para *ViewLocators* que mapean `IPantalla`/ViewModels a vistas sin reflexión usando `switch` por tipo), `IRecyclingDataTemplate` (reciclaje de controles en listas), `DataTemplates` (`IDataTemplateHost`), `FuncDataTemplate<T>`, `FuncTreeDataTemplate<T>`, `IControlTemplate`, `FuncControlTemplate<T>` y `TemplateExtensions.GetTemplateChildren()`.

```csharp
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;

[TemplatePart("PART_BotonLimpiar", typeof(Button))]
[PseudoClasses(":vacio")]
public sealed class CajaBusqueda : TemplatedControl
{
    private Button? _botonLimpiar;

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);

        if (_botonLimpiar is not null)
            _botonLimpiar.Click -= AlLimpiar;

        _botonLimpiar = e.NameScope.Find<Button>("PART_BotonLimpiar");

        if (_botonLimpiar is not null)
            _botonLimpiar.Click += AlLimpiar;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        if (_botonLimpiar is not null)
            _botonLimpiar.Click -= AlLimpiar;
    }

    private void AlLimpiar(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        // Limpiar valor usando SetCurrentValue para respetar bindings externos
    }
}
```

---

## 6. Servicios de `TopLevel` (`StorageProvider`, `Clipboard`, `Launcher`, `Screens`)

Todos los servicios de plataforma modernos se obtienen desde `TopLevel.GetTopLevel(visual)`:

```csharp
using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform.Storage;

public static class ServiciosVentana
{
    public static async Task<IStorageFile?> GuardarPdfAsync(Visual origen, string nombreSugerido)
    {
        var topLevel = TopLevel.GetTopLevel(origen);
        if (topLevel is null) return null;

        return await topLevel.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Guardar comprobante PDF",
            SuggestedFileName = nombreSugerido,
            DefaultExtension = "pdf",
            FileTypeChoices = [FilePickerFileTypes.Pdf],
        });
    }

    public static async Task<IReadOnlyList<IStorageFile>> AbrirExcelAsync(Visual origen)
    {
        var topLevel = TopLevel.GetTopLevel(origen);
        if (topLevel is null) return [];

        return await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Seleccionar archivo Excel",
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType("Excel") { Patterns = ["*.xlsx"] },
            ],
        });
    }

    public static async Task CopiarPortapapelesAsync(Visual origen, string texto)
    {
        var clipboard = TopLevel.GetTopLevel(origen)?.Clipboard;
        if (clipboard is not null)
            await clipboard.SetTextAsync(texto);
    }

    public static async Task<bool> AbrirArchivoExternoAsync(Visual origen, IStorageFile archivo)
    {
        var launcher = TopLevel.GetTopLevel(origen)?.Launcher;
        return launcher is not null && await launcher.LaunchFileAsync(archivo);
    }
}
```

- **Capacidades clave de `Avalonia.Platform.Storage` en Avalonia 12**:
  - `SaveFilePickerWithResultAsync(...)` (`SaveFilePickerResult`) y `OpenFilePickerWithResultAsync(...)` (`OpenFilePickerResult`): devuelven el archivo **y** el `FilePickerFileType` elegido (ideal para un mismo diálogo «Exportar PDF / Excel»).
  - `WellKnownFolder` + `TryGetWellKnownFolderAsync(...)`: obtener carpetas del SO (`Documents`, `Downloads`, `Desktop`) para `SuggestedStartLocation`.
  - `StorageProviderExtensions` (`TryGetLocalPath()`, `TryGetFileFromPathAsync(...)`, `TryGetFolderFromPathAsync(...)`), `LauncherExtensions`, `StorageItemProperties` y marcadores persistentes (`IStorageBookmarkFile`, `IStorageBookmarkFolder`).
- **Notificaciones no bloqueantes**: usar `FAInfoBar` (de `FluentAvaloniaUI`) para avisos fijos en formularios, o `Avalonia.Controls.Notifications` (`WindowNotificationManager` / `INotificationManager` / `IManagedNotificationManager`, `Notification` / `INotification`, `NotificationCard`, `NotificationPosition`, `NotificationType`) para *toasts* transitorios anclados al `TopLevel`/`Window`.
- **Árbol visual/lógico**: usar `Avalonia.VisualTree` (`FindAncestorOfType<T>()`, `FindDescendantOfType<T>()`) solo en adaptadores de vista, nunca desde ViewModels.
