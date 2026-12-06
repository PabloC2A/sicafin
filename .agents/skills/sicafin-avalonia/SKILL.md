---
name: sicafin-avalonia
description: "Trigger: Avalonia, Avalonia 12, axaml, x:DataType, CompiledBindings, DataGrid, StorageProvider, Dispatcher.UIThread, Avalonia.Headless, HeadlessUnitTestSession. Enseña cuándo, dónde y cómo usar Avalonia 12.2.0, DataGrid 12.1.2 y Avalonia.Headless 12.2.0 en C# 14/.NET 10."
license: Apache-2.0
metadata:
  author: "PabloC2A"
  version: "1.0"
---

## Activation Contract

Diseña, implementa y prueba interfaces de escritorio multiplataforma en C# 14 / .NET 10 con **`Avalonia` 12.2.0**, **`Avalonia.Desktop` 12.2.0**, **`Avalonia.Controls.DataGrid` 12.1.2** y **`Avalonia.Headless` 12.2.0**. Fuentes: XML docs compilados de `Avalonia.Base` (7187 miembros), `Avalonia.Controls` (4776 miembros), `Avalonia.Controls.DataGrid` (776 miembros) y `Avalonia.Headless` (46 miembros) en `net10.0`.

## Hard Rules

- **Usar siempre `x:DataType` y *Compiled Bindings*** (`AvaloniaUseCompiledBindingsByDefault=true`): detecta errores de binding en compilación, elimina reflexión y acelera el enlace en ejecución.
- **Usar `TopLevel.GetTopLevel(control)?.StorageProvider`** para diálogos de abrir/guardar archivos (`OpenFilePickerAsync`, `SaveFilePickerAsync`): nunca usar los antiguos `OpenFileDialog`/`SaveFileDialog` eliminados desde Avalonia 11+.
- **Respetar el hilo de UI (`Dispatcher.UIThread`)**: toda mutación de controles o colecciones enlazadas desde hilos de fondo debe ejecutarse vía `Dispatcher.UIThread.InvokeAsync(...)` / `Post(...)`; nunca bloquear el hilo UI con `.Result` o `.Wait()`.
- **Virtualizar listas grandes**: usar `ItemsControl` con `VirtualizingStackPanel`, `ListBox` o `DataGrid` (con `AutoGenerateColumns="False"` y columnas explícitas); nunca meter un `ItemsControl` o `DataGrid` dentro de un `ScrollViewer` sin altura acotada (rompe la virtualización y congela la UI).
- **Usar `StyledProperty<T>` o `DirectProperty<TOwner, TValue>` en controles personalizados** y limpiar suscripciones en `OnDetachedFromVisualTree` para evitar fugas de memoria.
- **Probar vistas sin pantalla con `Avalonia.Headless` 12.2.0**: usar `HeadlessUnitTestSession.StartNew(...)` (o `AvaloniaTestApplicationAttribute` + `AvaloniaTestIsolationAttribute`) ejecutando siempre la interacción UI dentro de `session.Dispatch(...)` para mantener afinidad al hilo UI.
- **Cuándo SÍ vs cuándo NO usar Avalonia**: ideal para aplicaciones de escritorio nativas rápidas (Windows/Linux/macOS) con MVVM, teclado completo, tablas densas y operación *offline/LAN*; **no usar** si el requisito principal es acceso web público sin instalación en navegadores móviles.

## Decision Gates

| Necesidad | Leer |
|---|---|
| Patrones AXAML/C# 14, `StorageProvider`, `DataGrid 12.1.2`, `Dispatcher.UIThread`, `Avalonia.Headless 12.2.0` y antipatrones | `references/api-y-patrones.md` |
| Controles Fluent modernos (`FANavigationView`, `FAContentDialog`, `FAInfoBar`) | `.agents/skills/sicafin-fluentavalonia/SKILL.md` |
| ViewModels con `CommunityToolkit.Mvvm 8.4.2` | `.agents/skills/sicafin-mvvm/SKILL.md` |

## Execution Steps

1. Definir la vista `.axaml` con `x:DataType` (bindings compilados), layout adaptable (`Grid`/`DockPanel`) y `DataGrid` con columnas explícitas.
2. Mantener el *code-behind* mínimo (solo `InitializeComponent()` y adaptadores de vista como `StorageProvider`).
3. Probar la vista y sus comandos con `Avalonia.Headless` 12.2.0 (`HeadlessUnitTestSession`) verificando visibilidad, bindings y eventos de teclado/puntero.

## Output Contract

Vista `.axaml` con bindings compilados (`x:DataType`), *code-behind* limpio en C# 14 y prueba headless determinista en verde.

## References

- `references/api-y-patrones.md`
- `.agents/skills/sicafin-fluentavalonia/SKILL.md`
- `.agents/skills/sicafin-mvvm/SKILL.md`
