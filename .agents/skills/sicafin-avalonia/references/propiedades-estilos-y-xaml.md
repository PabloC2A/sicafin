# Sistema de Propiedades, Compiled Bindings, Estilos y XAML (Avalonia 12)

Namespaces principales: `Avalonia`, `Avalonia.Data`, `Avalonia.Data.Converters`, `Avalonia.Styling`, `Avalonia.Markup.Xaml`, `Avalonia.Platform`.

---

## 1. Sistema de Propiedades (`AvaloniaProperty` y Source Generators de Avalonia 12)

Elegir el tipo de propiedad correcto evita fugas, reduce memoria y mantiene compatibilidad con estilos y animaciones:

| Tipo | Cuándo usarlo | Soporta estilos/animaciones | Registro clásico / Avalonia 12 Source Generator |
|---|---|---|---|
| `StyledProperty<T>` | Propiedades estilables, heredables o animables en controles personalizados (ej. `Titulo`, `EsCritico`, `CornerRadius`). | Sí (`Style`, `ControlTheme`, `Transitions`) | `AvaloniaProperty.Register<TOwner, TValue>(...)` o `[GeneratedStyledProperty]` |
| `DirectProperty<TOwner, TValue>` | Propiedades de solo lectura o respaldadas por campo CLR con alto rendimiento y bajo overhead (ej. `ItemsCount`, `IsSelected`). | No (sí soporta `{Binding}`) | `AvaloniaProperty.RegisterDirect<TOwner, TValue>(...)` o `[GeneratedDirectProperty]` |
| `AttachedProperty<T>` | Propiedades que un padre o comportamiento adjunta a hijos (ej. `Grid.Row`, `DockPanel.Dock`, `AutomationProperties.Name`). | Sí | `AvaloniaProperty.RegisterAttached<THost, TTarget, TValue>(...)` o `[GeneratedAttachedProperty]` |

### Source Generators de propiedades en Avalonia 12 + C# 14 (`partial`)

Avalonia 12 incluye `[GeneratedStyledPropertyAttribute]`, `[GeneratedDirectPropertyAttribute]` y `[GeneratedAttachedPropertyAttribute]` (namespace `Avalonia`), que eliminan el *boilerplate* de `Register(...)` / `GetValue` / `SetValue` usando propiedades `partial` de C# 14:

```csharp
using Avalonia;
using Avalonia.Controls.Primitives;
using Avalonia.Data;

public sealed partial class IndicadorSaldo : TemplatedControl
{
    [GeneratedStyledProperty(DefaultValue = 0L, DefaultBindingMode = BindingMode.OneWay)]
    public partial long MontoCentavos { get; set; }

    [GeneratedDirectProperty]
    public partial bool EsNegativo { get; private set; }

    static IndicadorSaldo()
    {
        // Reaccionar a cambios de propiedad a nivel de clase (sin fugas por instancia)
        MontoCentavosProperty.Changed.AddClassHandler<IndicadorSaldo>((control, _) =>
        {
            control.EsNegativo = control.MontoCentavos < 0;
            control.PseudoClasses.Set(":negativo", control.EsNegativo);
        });
    }
}
```

- Para propiedades adjuntas: anotar un método `static partial T GetX(AvaloniaObject target)` con `[GeneratedAttachedProperty]` para emitir el `AttachedProperty<T>`, `GetX` y `SetX`.
- Tipos de soporte del sistema de propiedades (`Avalonia`): `AvaloniaPropertyRegistry`, `AvaloniaPropertyChangedEventArgs<T>`, `AvaloniaPropertyChangedExtensions`, `AvaloniaObjectExtensions`, `StyledElement`, `StyledElementExtensions`, `AvaloniaProperty.UnsetValue` (`UnsetValueType`), `IDataContextProvider`, `INamed`.
- Tipos geométricos del núcleo (`Avalonia`): `Point`, `Points`, `Size`, `Rect`, `RoundedRect`, `Thickness`, `CornerRadius`, `Vector`, `Vector3D`, `Matrix` (`Matrix.Decomposed`), unidades relativas (`RelativePoint`, `RelativeRect`, `RelativeScalar`, `RelativeUnit`) y píxeles físicos de dispositivo (`PixelPoint`, `PixelSize`, `PixelRect`, `PixelVector`).

### Precedencia de valores (`BindingPriority`) y `SetCurrentValue`
De mayor a menor prioridad: `Animation` > `LocalValue` > `StyleTrigger` > `Template` > `Style` > `Inherited` > `Unset`.
- **Regla crítica**: dentro de un control, si modificás una propiedad internamente sin querer destruir un `{Binding}` o un `Style` externo del consumidor, usá `SetCurrentValue(PropiedadProperty, valor)` en vez de `SetValue(...)`.

---

## 2. Sistema de Bindings y Compiled Bindings en Avalonia 12 (`Avalonia.Data`)

En `.csproj` mantener `<AvaloniaUseCompiledBindingsByDefault>true</AvaloniaUseCompiledBindingsByDefault>`.

### Cambio clave en Avalonia 12 (`Avalonia.Data`)
- En Avalonia 12, `BindingBase` es la clase base común y la jerarquía separa explícitamente **`CompiledBinding`** (sin reflexión, preferido) de **`ReflectionBinding`** (con reflexión) y **`TemplateBinding`** (dentro de `ControlTemplate`).
- La clase **`Binding`** solo existe por compatibilidad limitada con Avalonia 11.x: en código C# nuevo no usar `new Binding(...)`; usar **`CompiledBinding`** (con `CompiledBindingPath` / `CompiledBindingPathBuilder`) o, solo cuando sea inevitable, `ReflectionBinding`.
- **Tipos clave de `Avalonia.Data`**: `BindingMode` (`OneWay`, `TwoWay`, `OneTime`, `OneWayToSource`), `UpdateSourceTrigger` (`PropertyChanged`, `LostFocus`, `Explicit`), `RelativeSource` / `RelativeSourceMode`, `MultiBinding`, `BindingOperations` (`BindingOperations.DoNothing` / `DoNothingType`, `GetBindingExpressionBase`), `BindingExpressionBase`, `BindingNotification` / `BindingErrorType` / `BindingChainException`, `BindingValue<T>` / `BindingValueType`, `Optional<T>`, `AssignBindingAttribute`, `TreeType`.

### Reglas clave en AXAML
- Declarar `x:DataType="vm:MiViewModel"` en la raíz (`Window` / `UserControl`) **y en cada `DataTemplate` / `ItemsControl.ItemTemplate`**.
- **Gramática soportada en rutas de binding (`Avalonia.Data.Core.Parsers`)**:
  - Negación booleana inline: `IsEnabled="{Binding !EstaCargando}"` (`NotNode`) — evita crear conversores `InverseBool` innecesarios.
  - Propio control: `$self` (`SelfNode`), por nombre: `#Buscador.Text` (`NameNode`), indexador: `Items[0]` (`IndexerNode`), propiedad adjunta: `(Grid.Row)` (`AttachedPropertyNameNode`).
  - Por ancestro tipado: `Command="{Binding $parent[UserControl].((vm:MovimientosViewModel)DataContext).EliminarCommand}"` (`AncestorNode` + `TypeCastNode` mantiene el binding compilado sin caer a reflexión).
  - Por `Observable` / `Task`: sufijo `^` (`StreamNode`, ej. `{Binding EstadoAsync^}`) solo cuando aplique; preferir propiedades `[ObservableProperty]` actualizadas en el ViewModel.
- **Valores por defecto y nulos**: `FallbackValue='—'` y `TargetNullValue='Sin dato'`.
- **Disparador de actualización**: `UpdateSourceTrigger="PropertyChanged"` (por defecto en `TextBox.Text`) o `LostFocus` / `Explicit` para evitar validaciones por cada tecla en campos numéricos/fechas.
- **Retornar sin modificar en conversores**: devolver `BindingOperations.DoNothing` (`DoNothingType`) o `AvaloniaProperty.UnsetValue` en vez de lanzar excepciones.

### Conversores tipados (`Avalonia.Data.Converters` y `Avalonia.Controls.Converters`)
Preferir conversores integrados antes de escribir clases `IValueConverter` repetitivas:
- **`Avalonia.Data.Converters`**: `BoolConverters` (`And`, `Or`, `Not`), `ObjectConverters` (`IsNull`, `IsNotNull`, `Equal`), `StringConverters` (`IsNullOrEmpty`, `IsNotNullOrEmpty`), `DefaultValueConverter`, `StringFormatValueConverter`, `StringFormatMultiValueConverter`, `FuncValueConverter<TIn, TOut>`, `FuncValueConverter<TIn, TParam, TOut>` (con parámetro tipado) y `FuncMultiValueConverter<TIn, TOut>`.
- **`Avalonia.Controls.Converters`** *(integrados en controles)*:
  - `EnumToBoolConverter`: compara un `enum` con el parámetro del mismo tipo (ideal para `RadioButton` enlazados a un `enum`).
  - `DoNothingForNullConverter`: ignora valores `null` para enlazar propiedades *nullable* con destinos no *nullable*.
  - `PlatformKeyGestureConverter`: formatea un `KeyGesture` según las convenciones del SO (útil en tooltips/menús de atajos).
  - `StringFormatConverter`: aplica `string.Format` en un `MultiBinding` (primer elemento = formato, siguientes = argumentos).
  - `CornerRadiusFilterConverter` (con `Corners`) y `CornerRadiusToDoubleConverter`: filtran esquinas específicas de `CornerRadius` en plantillas.
  - `ToBrushConverter`, `ToColorConverter`, `ColorToHexConverter`, `ColorToDisplayNameConverter`.
  - `IndentConverter`, `TreeViewItemIndentConverter`, `MarginMultiplierConverter`, `BorderGapMaskConverter`, `MenuScrollingVisibilityConverter`.
- **`Avalonia.Controls.Primitives.Converters`**: `ContrastBrushConverter` (devuelve pincel negro o blanco según la luminancia del fondo — ideal para garantizar contraste en etiquetas/badges) y `AccentColorConverter`.

```csharp
using Avalonia.Data.Converters;

public static class ConversoresUi
{
    public static readonly IValueConverter EsPositivo =
        new FuncValueConverter<long, bool>(centavos => centavos > 0);

    public static readonly IMultiValueConverter HayFiltroYResultados =
        new FuncMultiValueConverter<bool, bool>(valores => valores.All(v => v));
}
```

```xml
<TextBlock IsVisible="{Binding SaldoCentavos, Converter={x:Static local:ConversoresUi.EsPositivo}}" />
```

### Validación de datos (`Avalonia.Data` / `Avalonia.Data.Core.Plugins`)
- Avalonia soporta `INotifyDataErrorInfo` (integrado con `ObservableValidator` de `CommunityToolkit.Mvvm`), `DataValidationException` y `DataAnnotationsValidationPlugin` (`Avalonia.Data.Core.Plugins`).
- Para bindings compilados en C#, `Avalonia.Data.Core` expone `ClrPropertyInfo<TSource, TValue>` e `IPropertyInfo<TSource, TValue>` (sin reflexión, frente a `ReflectionClrPropertyInfo`).

---

## 3. Estilos (`Style`), `ControlTheme`, `ContainerQuery`, Selectores y `ThemeVariant` (`Avalonia.Styling`)

### Cuándo usar `Style` vs `ControlTheme`
- **`ControlTheme`** (hereda de `StyleBase`): define la apariencia y `ControlTemplate` completa de un control (reemplaza el tema por defecto, ideal para controles reutilizables; se aplica con `Theme="{StaticResource MiBotonTema}"`).
- **`Style`** (hereda de `StyleBase`, agrupable en `Styles` / `IGlobalStyles`): aplica variaciones sobre controles existentes mediante `Selector` (`Selectors`) y `Setter` (`Button.primario:pointerover`, `TextBox:focus /template/ Border#PART_BorderElement`).

### Container Queries responsivos en Avalonia 12 (`Container` / `ContainerQuery`)
Avalonia 12 incluye *Container Queries* nativos (`Container`, `ContainerQuery`, `ContainerSizing`, `StyleQuery`, `StyleQueries`, `StyleQueryComparisonOperator`) para adaptar pantallas a monitores compactos de ventanilla o pantallas anchas gerenciales **en XAML puro sin `SizeChanged` en code-behind**:

```xml
<Border Container.Name="PanelPrincipal" Container.Sizing="Width">
  <Border.Styles>
    <ContainerQuery Name="PanelPrincipal" Query="max-width:720">
      <Style Selector="StackPanel.barra-acciones">
        <Setter Property="Orientation" Value="Vertical" />
      </Style>
    </ContainerQuery>
  </Border.Styles>
  <!-- Contenido adaptable -->
</Border>
```

### Selectores más útiles
- Clase de estilo: `Button.peligro` (`Classes="peligro"` en AXAML; en C# `Classes.Set("peligro", condicion)`).
- Pseudo-clases: `:pointerover`, `:pressed`, `:focus`, `:focus-within`, `:disabled`, `:selected`, `:checked`, `:error`, `:empty`.
- Descendiente directo vs cualquiera: `StackPanel > Button` (hijo directo) vs `StackPanel Button` (cualquier descendiente).
- Parte de plantilla: `TextBox:focus /template/ Border#PART_BorderElement`.

### `ThemeVariant` (`Light` / `Dark`) y `StaticResource` vs `DynamicResource`
- `IThemeVariantHost` y `ThemeVariantScope` permiten leer o aislar `ThemeVariant` (`Light`, `Dark`, `Default`) en cualquier subárbol.
- Usar **`{DynamicResource ...}`** para pinceles y colores dependientes del tema (`SystemControlForegroundBaseHighBrush`, `CardBackgroundFillColorDefaultBrush`) para que reaccionen al cambio entre tema claro y oscuro.
- Usar **`{StaticResource ...}`** para recursos inmutables (márgenes, conversores, geometrías, `DataTemplate`, `ControlTheme`) por mejor rendimiento.
- Definir paletas sensibles al tema dentro de `<ResourceDictionary.ThemeDictionaries>` con claves `x:Key="Light"` y `x:Key="Dark"`.

---

## 4. Recursos Embebidos (`avares://` y `AssetLoader`)

Declarar recursos en `.csproj`:

```xml
<ItemGroup>
  <AvaloniaResource Include="Assets\**" />
</ItemGroup>
```

Cargar en AXAML o C# (`Avalonia.Platform.AssetLoader`):

```csharp
using Avalonia.Media.Imaging;
using Avalonia.Platform;

using var stream = AssetLoader.Open(new Uri("avares://SICAFIN.Escritorio/Assets/logo.png"));
var bitmap = new Bitmap(stream);
```
