---
name: sicafin-mvvm
description: "Trigger: CommunityToolkit.Mvvm, ObservableObject, ObservableValidator, ObservableRecipient, [ObservableProperty], [RelayCommand], [NotifyCanExecuteChangedFor], [NotifyPropertyChangedFor], WeakReferenceMessenger, IAsyncRelayCommand. Enseña cuándo, dónde y cómo usar CommunityToolkit.Mvvm 8.4.2 en C# 14/.NET 10."
license: Apache-2.0
metadata:
  author: "PabloC2A"
  version: "1.0"
---

## Activation Contract

Diseña, implementa y revisa ViewModels desacoplados en C# 14 / .NET 10 con **`CommunityToolkit.Mvvm` 8.4.2** (generadores de código en compilación, compatible con AOT y cero reflexión en ejecución). Fuentes: XML docs compilados de `CommunityToolkit.Mvvm 8.4.2` (583 miembros, 85 tipos, 0 obsoletos).

## Hard Rules

- **Declarar ViewModels como `public partial class`** heredando de `ObservableObject` (o `ObservableValidator` cuando necesités validación `INotifyDataErrorInfo`, o `ObservableRecipient` si suscribís mensajes).
- **Preferir propiedades parciales en C# 14 con `[ObservableProperty]`** (`[ObservableProperty] public partial string Nombre { get; set; } = string.Empty;`) en lugar de campos privados `_nombre` cuando el compilador/analizador lo habilite, o usar `[NotifyPropertyChangedFor(nameof(PropDerivada))]` y `[NotifyCanExecuteChangedFor(nameof(GuardarCommand))]` para propagar cambios sin código repetitivo.
- **Usar `[RelayCommand]` sobre métodos `private` (síncronos o `Task`)**:
  - Para comandos asíncronos usar `Task` + `CancellationToken` (`IncludeCancelCommand = true` genera automáticamente `GuardarCancelCommand`).
  - Por defecto `AllowConcurrentExecutions = false`: **no** ponerlo en `true` en escrituras para impedir doble clic / doble envío.
  - Declarar `CanExecute = nameof(PuedeGuardar)` para deshabilitar botones de forma declarativa.
- **Elegir el mensajero correcto**: `WeakReferenceMessenger.Default` por defecto (evita fugas si un receptor no se desregistra); usar `StrongReferenceMessenger` solo en rutas críticas de muy alta frecuencia y **siempre** desregistrando en `Dispose`/`IsActive = false`.
- **No depender de tipos de UI dentro del ViewModel**: cero `Window`, `Control`, `Dispatcher` directo (inyectar abstracciones o servicios) para que el ViewModel sea 100 % testeable con xUnit puro en milisegundos.
- **Cuándo SÍ vs cuándo NO usar `CommunityToolkit.Mvvm`**: usar en toda capa de presentación MVVM (Avalonia, WPF, WinUI, MAUI); **no usar** en entidades de dominio, DTOs inmutables de aplicación ni servicios backend (para eso usar `record` / clases puras).

## Decision Gates

| Necesidad | Leer |
|---|---|
| Catálogo completo de atributos (`[ObservableProperty]`, `[RelayCommand]`, `[Notify*]`), `ObservableValidator`, `IAsyncRelayCommand`, `WeakReferenceMessenger` y antipatrones en C# 14 | `references/api-y-patrones.md` |
| Vistas AXAML y pruebas headless en Avalonia 12.2.0 | `.agents/skills/sicafin-avalonia/SKILL.md` |

## Execution Steps

1. Crear el ViewModel `partial` heredando de `ObservableObject` (o `ObservableValidator` si requiere validación de campos por atributo).
2. Declarar estado reactivo con `[ObservableProperty]`, propiedades calculadas enlazadas con `[NotifyPropertyChangedFor]` y comandos con `[RelayCommand(CanExecute = ..., IncludeCancelCommand = ...)]`.
3. Manejar cancelación (`OperationCanceledException`) y errores funcionales retornando estado visible en propiedades del ViewModel (nunca `async void`).
4. Probar el ViewModel directamente con xUnit v3 ejecutando `await vm.MiCommand.ExecuteAsync(null)` sin levantar UI.

## Output Contract

ViewModel `partial` en C# 14 usando source generators de `CommunityToolkit.Mvvm 8.4.2`, sin `async void`, sin fugas de mensajería y verificable con pruebas unitarias puras.

## References

- `references/api-y-patrones.md`
- `.agents/skills/sicafin-avalonia/SKILL.md`
